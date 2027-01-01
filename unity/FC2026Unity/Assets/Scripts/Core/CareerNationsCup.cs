using System;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    [Serializable]
    public sealed class NationalCampaign
    {
        // An empty selection uses the best available XI. These are player ids,
        // never additional club registrations or contracts.
        public string[] starters = Array.Empty<string>();
        public NationalResult[] results = Array.Empty<NationalResult>();
        public int titles;
        public int lastTitleSeason;
    }

    [Serializable]
    public sealed class NationalResult
    {
        public string opponentId;
        public int week;
        public int goalsFor, goalsAgainst, pensFor, pensAgainst;
        public bool simulated;

        internal bool Won => goalsFor == goalsAgainst ? pensFor > pensAgainst : goalsFor > goalsAgainst;
        internal string Score => goalsFor == goalsAgainst
            ? $"{goalsFor}–{goalsAgainst} ({pensFor}–{pensAgainst} pens)" : $"{goalsFor}–{goalsAgainst}";
    }

    internal sealed class NationalTie
    {
        internal WorldCountry Home, Away;
        internal NationalResult Result;
        internal WorldCountry Winner => Result == null ? null : Result.Won ? Home : Away;
    }

    // Only the managed country's scores need to be saved. Other ties use
    // season and country seeds so that transfers cannot redraw past rounds.
    internal static class CareerNationsCup
    {
        internal const int Rounds = 3;
        internal static int Opens(int round) => 1 + (round - 1) * 10;
        internal static string Name(int round) => round == 1 ? "QUARTER-FINAL" : round == 2 ? "SEMI-FINAL" : "FINAL";
        internal static string CountryId(CareerSaveData save) => WorldDatabase.GetLeague(save?.leagueId)?.CountryId;

        internal static void NewSeason(CareerSaveData save)
        {
            save.nations = new NationalCampaign
            {
                titles = save.nations?.titles ?? 0,
                lastTitleSeason = save.nations?.lastTitleSeason ?? 0
            };
        }

        internal static bool Eliminated(NationalCampaign cup) =>
            cup.results.Length > 0 && !cup.results[cup.results.Length - 1].Won;

        internal static bool Ready(CareerSaveData save) => save?.nations != null &&
            save.nations.results.Length < Rounds && !Eliminated(save.nations) &&
            save.matchweek >= Opens(save.nations.results.Length + 1);

        private static uint Seed(CareerSaveData save) =>
            unchecked((uint)save.worldSeed * 2654435761u ^ (uint)save.season * 2246822519u ^ 0xA9E7113Fu);

        private static WorldCountry[] Entrants(CareerSaveData save)
        {
            string id = CountryId(save);
            var countries = WorldDatabase.GetCountries().Where(c => c.Id != id).ToArray();
            var random = new DeterministicRandom(WorldHash.Combine(id, Seed(save)));
            var teams = new WorldCountry[8];
            // Draw and result validation follow the managed country through tie zero. Only the seven
            // opponents are sampled.
            teams[0] = WorldDatabase.GetCountry(id);
            for (int i = 1; i < teams.Length; i++)
            {
                int picked = random.Range(i - 1, countries.Length);
                teams[i] = countries[picked];
                countries[picked] = countries[i - 1];
            }
            return teams;
        }

        internal static NationalTie[][] Draw(CareerSaveData save)
        {
            var teams = Entrants(save);
            var bracket = new NationalTie[Rounds][];
            for (int round = 1; round <= Rounds; round++)
            {
                int count = teams.Length / 2;
                var ties = bracket[round - 1] = new NationalTie[count];
                var winners = new WorldCountry[count];
                for (int i = 0; i < count; i++)
                {
                    var tie = ties[i] = new NationalTie { Home = teams[i * 2], Away = teams[i * 2 + 1] };
                    // An unresolved earlier tie leaves a gap in the next round. Keep that gap so the draw
                    // can display a pending opponent.
                    if (tie.Home == null || tie.Away == null)
                        continue;
                    if (tie.Home.Id == CountryId(save))
                    {
                        if (round <= save.nations.results.Length)
                            tie.Result = save.nations.results[round - 1];
                    }
                    else if (save.matchweek >= Opens(round))
                    {
                        var score = Simulate(save, round, tie.Home.Id, tie.Away.Id,
                            Rating(tie.Home), Rating(tie.Away));
                        tie.Result = Result(save, round, tie.Home, tie.Away, score.HomeGoals, score.AwayGoals, true);
                        tie.Result.week = Opens(round);
                    }
                    winners[i] = tie.Winner;
                }
                teams = winners;
            }
            return bracket;
        }

        private static int Rating(WorldCountry country) => 64 + country.Strength * 5;

        private static uint TieSeed(CareerSaveData save, int round, string home, string away) =>
            WorldHash.Combine(home + "|" + away, Seed(save) ^ (uint)round);

        internal static WorldScoreline Simulate(CareerSaveData save, int round, string home,
            string away, int homeRating, int awayRating) =>
            WorldSimulation.Neutral(homeRating, awayRating, TieSeed(save, round, home, away));

        internal static CareerShootout Shootout(CareerSaveData save, int round, WorldCountry home, WorldCountry away)
        {
            var random = new DeterministicRandom(TieSeed(save, round, home.Id, away.Id) ^ 0x5F3759DFu);
            return CareerCupSystem.ResolveShootout(random, new WorldClub { Strength = Rating(home) },
                new WorldClub { Strength = Rating(away) });
        }

        internal static NationalResult Result(CareerSaveData save, int round, WorldCountry home, WorldCountry away,
            int goalsFor, int goalsAgainst, bool simulated)
        {
            var penalties = goalsFor == goalsAgainst ? Shootout(save, round, home, away) : default;
            return new NationalResult
            {
                week = save.matchweek,
                opponentId = away.Id,
                simulated = simulated,
                goalsFor = goalsFor,
                goalsAgainst = goalsAgainst,
                pensFor = penalties.UserScore,
                pensAgainst = penalties.OpponentScore
            };
        }

        internal static bool Valid(CareerSaveData save)
        {
            var cup = save?.nations;
            if (cup?.starters == null || cup.results == null || cup.results.Length > Rounds ||
                CountryId(save) == null || save.season < 1 || save.matchweek < 1 ||
                save.matchweek > WorldDatabase.MatchweeksPerSeason ||
                cup.titles < 0 || cup.lastTitleSeason < cup.titles || cup.lastTitleSeason > save.season ||
                (cup.lastTitleSeason == 0) != (cup.titles == 0))
                return false;
            if (cup.starters.Length > 0 &&
                !CareerNationalSelection.Valid(save, CountryId(save), cup.starters))
                return false;
            if (cup.results.Length == 0)
                return cup.lastTitleSeason != save.season;
            if (cup.results.Any(result => result == null))
                return false;

            // Rebuild the draw from the saved seed and season. A result can have a valid score but
            // still belong to a different opponent or an unopened round.
            var bracket = Draw(save);
            int previous = 0;
            for (int i = 0; i < cup.results.Length; i++)
            {
                var result = cup.results[i];
                var tie = bracket[i][0];
                if (tie.Home?.Id != CountryId(save) || tie.Away == null || tie.Away.Id != result.opponentId ||
                    result.week < Math.Max(previous, Opens(i + 1)) || result.week > save.matchweek ||
                    result.goalsFor < 0 || result.goalsAgainst < 0)
                    return false;
                var penalties = result.goalsFor == result.goalsAgainst
                    ? Shootout(save, i + 1, tie.Home, tie.Away) : default;
                if (result.pensFor != penalties.UserScore || result.pensAgainst != penalties.OpponentScore)
                    return false;
                previous = result.week;
            }
            bool champion = cup.results.Length == Rounds && !Eliminated(cup);
            return champion == (cup.lastTitleSeason == save.season);
        }

        internal static bool SaveStarters(CareerSaveData save, string[] ids, Func<CareerSaveData, bool> persist)
        {
            if (save?.nations == null || ids == null || Eliminated(save.nations) ||
                save.nations.results.Length == Rounds ||
                (ids.Length > 0 && !CareerNationalSelection.Valid(save, CountryId(save), ids)))
                return false;
            var previous = save.nations.starters;
            save.nations.starters = (string[])ids.Clone();
            if (persist(save))
                return true;
            save.nations.starters = previous;
            return false;
        }
    }
}
