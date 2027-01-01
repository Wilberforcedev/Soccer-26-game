using System;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    /// <summary>
    /// Each active division plays once per league week. The cup can delay
    /// the calendar, but never adds a second round of league results.
    /// </summary>
    public static class CareerLeagueSystem
    {
        private const int SeasonBudgetReward = 2500000;

        public static WorldLeague GetManagedLeague(CareerSaveData save)
        {
            return save == null ? null : WorldDatabase.GetLeague(save.leagueId);
        }

        public static WorldClub GetManagedClub(CareerSaveData save)
        {
            return save == null ? null : WorldDatabase.GetClub(save.managedClubId);
        }

        public static int MatchweekCount(CareerSaveData save)
        {
            return save == null ? 0 : WorldDatabase.MatchweekCount(save.leagueId);
        }

        public static string GetLeagueName(CareerSaveData save)
        {
            var league = GetManagedLeague(save);
            return league != null ? league.Name : "League";
        }

        public static string GetCountryName(CareerSaveData save)
        {
            var league = GetManagedLeague(save);
            if (league == null)
                return string.Empty;
            var country = WorldDatabase.GetCountry(league.CountryId);
            return country != null ? country.Name : string.Empty;
        }

        public static string GetClubName(string clubId)
        {
            var club = WorldDatabase.GetClub(clubId);
            return club != null ? club.Name : "Unknown Club";
        }

        public static WorldFixture GetUserFixture(CareerSaveData save)
        {
            if (save == null || save.matchweek < 1 || save.matchweek > WorldDatabase.MatchweeksPerSeason)
                return default;
            if (!save.twoDivisions)
                return WorldDatabase.GetFixtureForClub(save.leagueId, save.managedClubId, save.matchweek);

            EnsureStandings(save);
            var table = save.standings;
            if (table?.Length != WorldDatabase.ClubsPerLeague)
                return default;
            for (int pair = 0; pair < WorldDatabase.ClubsPerLeague / 2; pair++)
            {
                var (home, away) = WorldDatabase.FixtureSlots(save.matchweek, pair);
                if (table[home]?.clubId == save.managedClubId || table[away]?.clubId == save.managedClubId)
                    return new WorldFixture(save.matchweek, table[home]?.clubId, table[away]?.clubId);
            }
            return default;
        }

        public static WorldClub[] GetClubs(CareerSaveData save, bool otherDivision = false)
        {
            if (save == null || (otherDivision && !save.twoDivisions))
                return Array.Empty<WorldClub>();
            if (!save.twoDivisions)
                return WorldDatabase.GetLeagueClubs(save.leagueId);
            EnsureStandings(save);
            var table = otherDivision ? save.otherStandings : save.standings;
            if (table?.Length != WorldDatabase.ClubsPerLeague)
                return Array.Empty<WorldClub>();
            var clubs = new WorldClub[table.Length];
            for (int i = 0; i < clubs.Length; i++)
            {
                clubs[i] = WorldDatabase.GetClub(table[i]?.clubId);
                if (clubs[i] == null)
                    return Array.Empty<WorldClub>();
            }
            return clubs;
        }

        public static bool IsClubInLeague(CareerSaveData save, string clubId)
        {
            if (save == null || string.IsNullOrEmpty(clubId))
                return false;
            return save.twoDivisions ? FindStanding(save.standings, clubId) != null
                : IsClubInLeague(save.leagueId, clubId);
        }

        public static bool IsClubInLeague(string leagueId, string clubId)
        {
            var club = WorldDatabase.GetClub(clubId);
            return club != null && club.LeagueId == leagueId;
        }

        public static void EnsureStandings(CareerSaveData save)
        {
            if (save == null)
                return;

            if (save.twoDivisions)
            {
                CareerDivisions.Initialize(save);
                return;
            }

            var league = WorldDatabase.GetLeague(save.leagueId);
            if (league == null)
            {
                save.leagueId = WorldDatabase.DefaultLeagueId;
                league = WorldDatabase.GetLeague(save.leagueId);
            }
            if (league == null)
            {
                save.standings = Array.Empty<CareerClubStanding>();
                return;
            }

            var clubs = WorldDatabase.GetLeagueClubs(league.Id);
            if (clubs.Length == 0)
            {
                save.standings = Array.Empty<CareerClubStanding>();
                return;
            }

            save.matchweek = Clamp(save.matchweek, 1, WorldDatabase.MatchweeksPerSeason);
            var existing = save.standings ?? Array.Empty<CareerClubStanding>();
            var standings = new CareerClubStanding[clubs.Length];
            for (var i = 0; i < clubs.Length; i++)
            {
                var clubId = clubs[i].Id;
                CareerClubStanding row = null;
                for (var j = 0; j < existing.Length; j++)
                {
                    if (existing[j] != null && existing[j].clubId == clubId)
                    {
                        row = existing[j];
                        break;
                    }
                }
                standings[i] = row ?? new CareerClubStanding { clubId = clubId };
            }

            save.standings = standings;
            if (!IsClubInLeague(league.Id, save.managedClubId))
                save.managedClubId = clubs[0].Id;
        }

        public static bool ApplyResult(CareerSaveData save, string homeClubId, string awayClubId,
            int homeGoals, int awayGoals)
        {
            if (save == null || homeGoals < 0 || awayGoals < 0 || homeClubId == awayClubId)
                return false;

            if (GetManagedLeague(save) == null)
                return false;
            EnsureStandings(save);
            var home = FindStanding(save.standings, homeClubId);
            var away = FindStanding(save.standings, awayClubId);
            if (home == null || away == null)
                return false;
            RecordScore(home, away, homeGoals, awayGoals);
            return true;
        }

        private static void PlayRound(CareerSaveData save, CareerClubStanding[] table,
            int seed, bool managed, int userGoals, int opponentGoals)
        {
            for (int pair = 0; pair < WorldDatabase.ClubsPerLeague / 2; pair++)
            {
                // FixtureSlots indexes the season’s original table order. Sorting this table in place
                // would change the remaining opponents.
                var (home, away) = WorldDatabase.FixtureSlots(save.matchweek, pair);
                var host = table[home];
                var visitor = table[away];
                // The match scene reports our goals first. RecordScore expects the actual home club
                // first, so an away fixture reverses the two numbers.
                if (managed && host.clubId == save.managedClubId)
                    RecordScore(host, visitor, userGoals, opponentGoals);
                else if (managed && visitor.clubId == save.managedClubId)
                    RecordScore(host, visitor, opponentGoals, userGoals);
                else
                {
                    var score = WorldSimulation.Simulate(WorldDatabase.GetClub(host.clubId),
                        WorldDatabase.GetClub(visitor.clubId), seed);
                    RecordScore(host, visitor, score.HomeGoals, score.AwayGoals);
                }
            }
        }

        /// <summary>
        /// Applies the user's result, simulates the rest of the matchweek,
        /// advances the calendar and rolls the season over when needed.
        /// The user's club is always the left/home side of the match scene.
        /// </summary>
        public static bool CompleteMatchweek(CareerSaveData save, int userGoals, int opponentGoals)
        {
            if (save == null || save.cupPending || userGoals < 0 || opponentGoals < 0 ||
                GetManagedLeague(save) == null)
                return false;

            EnsureStandings(save);
            if (!CareerDivisions.Valid(save) || !GetUserFixture(save).IsValid)
                return false;

            var seed = unchecked(save.worldSeed * 397 ^ save.season * 7919 ^ save.matchweek * 104729);
            PlayRound(save, save.standings, seed, true, userGoals, opponentGoals);
            if (save.twoDivisions)
                PlayRound(save, save.otherStandings, seed, false, 0, 0);

            CareerFitnessSystem.CompleteFixture(save);
            save.nextStarterId = string.Empty;
            save.played++;
            if (userGoals > opponentGoals)
                save.wins++;
            else if (userGoals < opponentGoals)
                save.losses++;
            else
                save.draws++;

            // A cup tie follows the league fixture of the same week, so the
            // calendar only advances once the cup round has been played.
            var cupRound = CareerCupSystem.RoundForWeek(save.matchweek);
            if (cupRound > 0 && save.cupRound == cupRound && CareerCupSystem.GetUserTie(save) != null)
            {
                save.cupPending = true;
            }
            else
            {
                AdvanceCalendar(save);
            }

            return true;
        }

        /// <summary>
        /// The fixture the hub should offer: a pending cup tie first, otherwise
        /// the league fixture for the current matchweek.
        /// </summary>
        public static CareerNextFixture GetNextFixture(CareerSaveData save)
        {
            var next = new CareerNextFixture();
            if (save == null)
                return next;

            if (save.cupPending)
            {
                var tie = CareerCupSystem.GetUserTie(save);
                if (tie != null)
                {
                    next.Kind = CareerFixtureKind.Cup;
                    next.OpponentClubId = tie.OpponentFor(save.managedClubId);
                    next.UserIsHome = tie.HomeClubId == save.managedClubId;
                    next.Round = tie.Round;
                    return next;
                }
                // Only a missing user tie reaches this fallback. Inspect cupRound and the stored
                // opponents here if a pending cup game disappears.
                save.cupPending = false;
            }

            var fixture = GetUserFixture(save);
            if (!fixture.IsValid)
                return next;

            next.Kind = CareerFixtureKind.League;
            next.UserIsHome = fixture.HomeClubId == save.managedClubId;
            next.OpponentClubId = next.UserIsHome ? fixture.AwayClubId : fixture.HomeClubId;
            next.Round = save.matchweek;
            return next;
        }

        /// <summary>
        /// Applies a played result. The user's club is always the left/home side
        /// of the match scene, so the goals are oriented to the real fixture venue.
        /// </summary>
        public static bool CompleteNextFixture(CareerSaveData save, int userGoals, int opponentGoals)
        {
            if (save == null || userGoals < 0 || opponentGoals < 0)
                return false;

            if (save.cupPending)
            {
                if (!CareerDivisions.Valid(save) ||
                    !CareerCupSystem.RecordUserResult(save, userGoals, opponentGoals))
                    return false;
                AdvanceCalendar(save);
                return true;
            }

            return CompleteMatchweek(save, userGoals, opponentGoals);
        }

        public static void AdvanceCalendar(CareerSaveData save)
        {
            if (save == null)
                return;

            save.cupPending = false;
            save.matchweek++;
            if (save.matchweek > WorldDatabase.MatchweeksPerSeason)
                StartNewSeason(save);
        }

        public static void AddHonour(CareerSaveData save, string honour)
        {
            if (save == null || string.IsNullOrEmpty(honour))
                return;

            var existing = save.honours ?? Array.Empty<string>();
            if (existing.Contains(honour))
                return;

            var honours = new string[Math.Min(existing.Length + 1, CareerCupSystem.MaxHonours)];
            honours[0] = honour;
            for (var i = 1; i < honours.Length; i++)
                honours[i] = existing[i - 1];
            save.honours = honours;
        }

        private static void StartNewSeason(CareerSaveData save)
        {
            var ranked = GetRankedStandings(save);
            var championId = ranked.Length > 0 ? ranked[0].clubId : string.Empty;
            var position = 0;
            for (var i = 0; i < ranked.Length; i++)
            {
                if (ranked[i].clubId == save.managedClubId)
                {
                    position = i + 1;
                    break;
                }
            }

            if (championId == save.managedClubId)
                AddHonour(save, $"{GetLeagueName(save)} {save.season}");

            var cupChampionId = CareerCupSystem.ResolveChampion(save);
            if (cupChampionId == save.managedClubId)
                AddHonour(save, $"{CareerCupSystem.CompetitionName(save)} {save.season}");

            var cupResult = string.IsNullOrEmpty(cupChampionId)
                ? "cup unfinished"
                : cupChampionId == save.managedClubId ? "cup winners" : "cup eliminated";
            save.lastSeasonSummary = $"Season {save.season}: league {PositionLabel(position, ranked.Length)}, {cupResult}.";

            // Expiring contracts and retirements belong to the season that just ended. After the
            // season counter changes, the same roster slots can resolve to different players.
            CareerTransferSystem.ProcessSeasonChange(save);
            int retired = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Count(player => player.Age == CareerAgeSystem.RetirementAge - 1);
            if (retired > 0)
                save.lastSeasonSummary += $" {retired} retired and replaced.";

            CareerDivisions.ExchangeClubs(save);
            save.season++;
            CareerNationsCup.NewSeason(save);
            save.matchweek = 1;
            // Rebind transferred players to their new season IDs before the AI window looks up
            // available squads.
            CareerTransferSystem.RefreshRegistrations(save);
            save.transferBudget += SeasonBudgetReward;
            CareerTransferSystem.ProcessAiTransferWindow(save);
            // Contracts that could not be released at the squad floor are
            // extended to the new season so the in-memory save stays valid.
            CareerTransferSystem.Normalize(save);
            ResetStandings(save);
            CareerCupSystem.ResetForSeason(save);
            CareerDevelopmentSystem.Normalize(save);
        }

        private static string PositionLabel(int position, int total)
        {
            if (position <= 0 || total <= 0)
                return "unranked";

            var suffix = position % 100 is 11 or 12 or 13
                ? "th"
                : (position % 10) switch
                {
                    1 => "st",
                    2 => "nd",
                    3 => "rd",
                    _ => "th"
                };
            return position + suffix;
        }

        public static CareerClubStanding[] GetRankedStandings(CareerSaveData save, bool otherDivision = false)
        {
            EnsureStandings(save);
            return Rank(otherDivision ? save?.otherStandings : save?.standings);
        }

        internal static CareerClubStanding[] Rank(CareerClubStanding[] table)
        {
            return (table ?? Array.Empty<CareerClubStanding>())
                .Where(item => item != null)
                .OrderByDescending(item => item.Points)
                .ThenByDescending(item => item.GoalDifference)
                .ThenByDescending(item => item.goalsFor)
                .ThenBy(item => GetClubName(item.clubId), StringComparer.Ordinal)
                .ThenBy(item => item.clubId, StringComparer.Ordinal)
                .ToArray();
        }

        public static void ResetStandings(CareerSaveData save)
        {
            EnsureStandings(save);
            if (save == null || save.standings == null)
                return;

            foreach (var standing in save.standings)
                standing?.Reset();
            if (save.twoDivisions)
                foreach (var standing in save.otherStandings)
                    standing?.Reset();
        }

        private static void RecordScore(CareerClubStanding home, CareerClubStanding away,
            int homeGoals, int awayGoals)
        {
            home.played++;
            away.played++;
            home.goalsFor += homeGoals;
            home.goalsAgainst += awayGoals;
            away.goalsFor += awayGoals;
            away.goalsAgainst += homeGoals;

            if (homeGoals > awayGoals)
            {
                home.wins++;
                away.losses++;
            }
            else if (homeGoals < awayGoals)
            {
                away.wins++;
                home.losses++;
            }
            else
            {
                home.draws++;
                away.draws++;
            }
        }

        private static CareerClubStanding FindStanding(CareerClubStanding[] table, string clubId)
        {
            if (table == null)
                return null;
            for (var i = 0; i < table.Length; i++)
            {
                var standing = table[i];
                if (standing != null && standing.clubId == clubId)
                    return standing;
            }
            return null;
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }
    }
}
