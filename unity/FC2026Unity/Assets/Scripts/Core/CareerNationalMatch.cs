using System;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    // A single kickoff snapshot is used by the preview, the 3D game and the
    // simulator. The snapshot never becomes a club fixture or changes ownership.
    internal sealed class CareerNationalMatch
    {
        internal readonly WorldClub Home, Away;
        internal readonly WorldPlayer[] HomeXI, AwayXI;
        internal readonly CareerShootout Penalties;
        internal readonly int Round;
        private readonly string managedClub;
        private readonly int season, week, seed;
        private readonly bool cupPending;
        private readonly WorldScoreline simulation;

        private CareerNationalMatch(CareerSaveData save, NationalTie tie, WorldPlayer[] home, WorldPlayer[] away)
        {
            managedClub = save.managedClubId;
            season = save.season;
            seed = save.worldSeed;
            week = save.matchweek;
            cupPending = save.cupPending;
            Round = save.nations.results.Length + 1;
            HomeXI = home;
            AwayXI = away;
            Home = Team(tie.Home, home);
            Away = Team(tie.Away, away);
            Penalties = CareerNationsCup.Shootout(save, Round, tie.Home, tie.Away);
            simulation = CareerNationsCup.Simulate(save, Round, tie.Home.Id, tie.Away.Id, Home.Strength, Away.Strength);
        }

        internal static CareerNationalMatch Prepare(CareerSaveData save)
        {
            if (save == null || !CareerNationsCup.Valid(save) || !CareerNationsCup.Ready(save))
                return null;
            // The user starts in the first bracket slot. Each saved win moves that slot to the next
            // round, so the result count is the next array index.
            var tie = CareerNationsCup.Draw(save)[save.nations.results.Length][0];
            if (tie.Home == null || tie.Away == null)
                return null;
            var home = CareerNationalSelection.Lineup(CareerNationalSelection.Pool(save, tie.Home.Id), save.nations.starters);
            var away = CareerNationalSelection.Lineup(CareerNationalSelection.Pool(save, tie.Away.Id));
            return home.Length == 11 && away.Length == 11 ? new CareerNationalMatch(save, tie, home, away) : null;
        }

        internal WorldScoreline Simulate() => simulation;

        internal bool SaveResult(CareerSaveData save, int goalsFor, int goalsAgainst, bool simulated,
            Func<CareerSaveData, bool> persist)
        {
            if (goalsFor < 0 || goalsAgainst < 0 || save == null || managedClub != save.managedClubId ||
                save.season != season || save.matchweek != week || save.worldSeed != seed ||
                save.cupPending != cupPending || save.nations?.results?.Length != Round - 1 ||
                (simulated && (simulation.HomeGoals != goalsFor || simulation.AwayGoals != goalsAgainst)))
                return false;

            // Applying a stale result after a reload must not overwrite a new
            // selection, attach it to another tie, or count a title twice.
            var current = Prepare(save);
            if (current == null || current.Home.Id != Home.Id || current.Away.Id != Away.Id ||
                !SamePlayers(HomeXI, current.HomeXI) || !SamePlayers(AwayXI, current.AwayXI))
                return false;
            // Only the national campaign changes here. Keep the prior object intact so a failed write
            // also rolls back a title awarded in the final.
            var before = save.nations;
            var result = CareerNationsCup.Result(save, Round, WorldDatabase.GetCountry(Home.CountryId),
                WorldDatabase.GetCountry(Away.CountryId), goalsFor, goalsAgainst, simulated);
            bool trophy = Round == CareerNationsCup.Rounds && result.Won;
            save.nations = new NationalCampaign
            {
                starters = before.starters,
                results = before.results.Append(result).ToArray(),
                titles = before.titles + (trophy ? 1 : 0),
                lastTitleSeason = trophy ? season : before.lastTitleSeason
            };
            if (persist(save))
                return true;
            save.nations = before;
            return false;
        }

        private static bool SamePlayers(WorldPlayer[] first, WorldPlayer[] second)
        {
            for (int i = 0; i < first.Length; i++)
                if (first[i].Id != second[i].Id || first[i].Overall != second[i].Overall)
                    return false;
            return true;
        }

        // Lightweight team identities for the match renderer only. No national
        // side is inserted into the club database, market or kit preferences.
        private static WorldClub Team(WorldCountry country, WorldPlayer[] lineup)
        {
            int index = WorldHash.Index(country.Id, Colours.Length);
            return new WorldClub
            {
                Id = "national-" + country.Id,
                CountryId = country.Id,
                Name = country.Name,
                ShortName = country.Id.ToUpperInvariant(),
                PrimaryColor = Colours[index],
                SecondaryColor = Colours[(index + 3) % Colours.Length],
                GoalkeeperColor = WorldColor.FromBytes(232, 178, 30),
                Strength = (lineup.Sum(player => player.Overall) + 5) / 11
            };
        }

        private static readonly WorldColor[] Colours =
        {
            WorldColor.FromBytes(190, 33, 49), WorldColor.FromBytes(21, 86, 184),
            WorldColor.FromBytes(19, 123, 83), WorldColor.FromBytes(251, 204, 46),
            WorldColor.FromBytes(248, 248, 245), WorldColor.FromBytes(28, 39, 63),
            WorldColor.FromBytes(225, 92, 19), WorldColor.FromBytes(96, 179, 219)
        };
    }
}
