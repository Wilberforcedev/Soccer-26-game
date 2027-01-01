using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    /// <summary>
    /// A club's world league is its starting division. All subsequent moves
    /// live in this career's two tables, never in the shared world database.
    /// </summary>
    public static class CareerDivisions
    {
        public const int Places = 2;

        public static bool IsSecond(WorldLeague league) =>
            league != null && league.Id == WorldDatabase.GetSecondLeagueForCountry(league.CountryId)?.Id;

        public static WorldLeague OtherLeague(CareerSaveData save)
        {
            if (save == null || !save.twoDivisions)
                return null;
            var league = CareerLeagueSystem.GetManagedLeague(save);
            if (league == null)
                return null;
            return IsSecond(league) ? WorldDatabase.GetLeagueForCountry(league.CountryId)
                : WorldDatabase.GetSecondLeagueForCountry(league.CountryId);
        }

        internal static void Initialize(CareerSaveData save)
        {
            // Only seed a new career. Rebuilding a damaged mid-season table
            // would silently undo promotions, so let save recovery handle it.
            if (save.season != 1 || save.matchweek != 1 || save.cupPending ||
                (save.standings?.Length ?? 0) != 0 || (save.otherStandings?.Length ?? 0) != 0)
                return;
            var other = OtherLeague(save);
            if (other == null)
                return;
            save.standings = InitialTable(save.leagueId);
            save.otherStandings = InitialTable(other.Id);
            if (string.IsNullOrEmpty(save.managedClubId))
                save.managedClubId = save.standings[0].clubId;
        }

        private static CareerClubStanding[] InitialTable(string leagueId) =>
            WorldDatabase.GetLeagueClubs(leagueId)
                .Select(club => new CareerClubStanding { clubId = club.Id }).ToArray();

        internal static bool Valid(CareerSaveData save)
        {
            var league = CareerLeagueSystem.GetManagedLeague(save);
            if (league == null)
                return false;
            if (!save.twoDivisions)
                return !IsSecond(league) && (save.otherStandings?.Length ?? 0) == 0;

            if (save.cupPending && (save.cupRound < 1 ||
                CareerCupSystem.RoundForWeek(save.matchweek) != save.cupRound))
                return false;
            // A pending cup tie holds the calendar on a week whose league results are already in both
            // tables.
            var rounds = save.matchweek - 1 + (save.cupPending ? 1 : 0);
            return TablesValid(save.standings, save.otherStandings, league.CountryId, rounds)
                && CareerLeagueSystem.IsClubInLeague(save, save.managedClubId);
        }

        private static bool TablesValid(CareerClubStanding[] first, CareerClubStanding[] second,
            string countryId, int rounds)
        {
            if (first?.Length != WorldDatabase.ClubsPerLeague ||
                second?.Length != WorldDatabase.ClubsPerLeague || countryId == null)
                return false;

            // One ID set spans both divisions. A club appearing once in each table is still a
            // duplicate.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            return TableValid(first) && TableValid(second);

            bool TableValid(CareerClubStanding[] table)
            {
                long goals = 0;
                int wins = 0;
                foreach (var row in table)
                {
                    if (row == null || row.played != rounds || row.wins < 0 || row.draws < 0 ||
                        row.losses < 0 || row.goalsFor < 0 || row.goalsAgainst < 0 ||
                        (long)row.wins + row.draws + row.losses != rounds ||
                        WorldDatabase.GetClub(row.clubId)?.CountryId != countryId ||
                        !seen.Add(row.clubId))
                        return false;
                    goals += (long)row.goalsFor - row.goalsAgainst;
                    wins += row.wins - row.losses;
                }
                return goals == 0 && wins == 0;
            }
        }

        internal static void NormalizeHistory(CareerSaveData save)
        {
            // Optional history must never prevent recovery of a valid season.
            if (save.twoDivisions && save.season > 1 &&
                TablesValid(save.lastDivision1, save.lastDivision2,
                    CareerLeagueSystem.GetManagedLeague(save)?.CountryId, WorldDatabase.MatchweeksPerSeason))
                return;
            save.lastDivision1 = Array.Empty<CareerClubStanding>();
            save.lastDivision2 = Array.Empty<CareerClubStanding>();
        }

        public static bool HasHistory(CareerSaveData save) =>
            save?.twoDivisions == true && save.lastDivision1?.Length == WorldDatabase.ClubsPerLeague &&
            save.lastDivision2?.Length == WorldDatabase.ClubsPerLeague;

        // When switching seasons keep the manager's club in view, even if it moved.
        public static WorldLeague TableLeague(CareerSaveData save, bool previous, bool other)
        {
            var current = CareerLeagueSystem.GetManagedLeague(save);
            if (previous && HasHistory(save))
            {
                bool wasSecond = save.lastDivision2.Any(row => row.clubId == save.managedClubId);
                if (wasSecond != IsSecond(current))
                    other = !other;
            }
            return other ? OtherLeague(save) : current;
        }

        public static CareerClubStanding[] Table(CareerSaveData save, bool previous, bool other)
        {
            if (!previous || !HasHistory(save))
                return CareerLeagueSystem.GetRankedStandings(save, other);
            return CareerLeagueSystem.Rank(IsSecond(TableLeague(save, true, other))
                ? save.lastDivision2 : save.lastDivision1);
        }

        internal static void ExchangeClubs(CareerSaveData save)
        {
            if (!save.twoDivisions || save.standings?.Length != WorldDatabase.ClubsPerLeague ||
                save.otherStandings?.Length != WorldDatabase.ClubsPerLeague ||
                !save.standings.All(Finished) || !save.otherStandings.All(Finished))
                return;

            bool lower = IsSecond(CareerLeagueSystem.GetManagedLeague(save));
            var top = lower ? save.otherStandings : save.standings;
            var second = lower ? save.standings : save.otherStandings;
            save.lastDivision1 = CareerLeagueSystem.Rank(top);
            save.lastDivision2 = CareerLeagueSystem.Rank(second);
            var destination = OtherLeague(save);
            for (var i = 0; i < Places; i++)
            {
                // Swap rows in their original fixture slots, not the sorted copies.
                var down = Array.IndexOf(top, save.lastDivision1[top.Length - 1 - i]);
                var up = Array.IndexOf(second, save.lastDivision2[i]);
                (top[down], second[up]) = (second[up], top[down]);
            }

            // The active table follows the managed club. Check both the array swap and leagueId if the
            // hub shows the old division after a move.
            if (save.otherStandings.Any(row => row.clubId == save.managedClubId))
            {
                (save.standings, save.otherStandings) = (save.otherStandings, save.standings);
                save.leagueId = destination.Id;
                var movement = lower ? "Promoted to " : "Relegated to ";
                save.lastSeasonSummary = movement + destination.Name + ". " + save.lastSeasonSummary;
            }

            // Archive rows still hold the final scores. Start with fresh rows
            // in the swapped slots so the season reset leaves the archive intact.
            save.standings = Fresh(save.standings);
            save.otherStandings = Fresh(save.otherStandings);

            static CareerClubStanding[] Fresh(CareerClubStanding[] table) =>
                table.Select(row => new CareerClubStanding { clubId = row.clubId }).ToArray();

            static bool Finished(CareerClubStanding row) => row?.played == WorldDatabase.MatchweeksPerSeason;
        }
    }
}
