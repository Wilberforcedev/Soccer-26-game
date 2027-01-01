using System;
using System.Collections.Generic;
using System.Globalization;
using FC2026.World;

namespace FC2026.Core
{
    // Project an immutable roster slot into the current season. The same
    // computation is used for owned players, opponents and free agents.
    public static class CareerAgeSystem
    {
        public const int RetirementAge = 40;
        private const int DebutAge = 19;
        private const int CareerLength = RetirementAge - DebutAge;
        private const string Suffix = "-R";

        // Validation repeatedly resolves the same registrations. Cache immutable
        // names only, with bounded storage independent of career length.
        [ThreadStatic]
        private static Dictionary<(int seed, string id, string club, string source), string> successorNames;

        public static int DeclineAfter(PlayerPosition position) =>
            position == PlayerPosition.Goalkeeper ? 35 : 32;

        internal static int FinalSeason(CareerSaveData save, WorldPlayer player) =>
            save.season + (RetirementAge - 1 - player.Age);

        internal static string SourceId(string playerId)
        {
            if (string.IsNullOrEmpty(playerId))
                return playerId;
            // The root identifies the roster slot across retirements. Use the full ID when looking up
            // a particular player’s training or contract.
            int marker = playerId.LastIndexOf(Suffix, StringComparison.Ordinal);
            return marker > 0 ? playerId.Substring(0, marker) : playerId;
        }

        public static WorldPlayer Current(CareerSaveData save, WorldPlayer source, int intakeSeason = 1)
        {
            if (source == null)
                return null;
            var player = CareerTransferSystem.Clone(source);
            if (save == null)
                return player;

            // A graduate can join after the save was migrated. Starting at the later season prevents
            // adding years before the player entered the game.
            int baseline = Math.Max(save.ageBaselineSeason, intakeSeason);
            long elapsed = Math.Max(0L, (long)save.season - baseline);
            long age = source.Age + elapsed;
            int startingAge = source.Age;
            if (age >= RetirementAge)
            {
                // Jump directly to the occupant of this slot even in long careers.
                long years = age - RetirementAge;
                int generation = 1 + (int)(years / CareerLength);
                Replace(player, generation, save.worldSeed);
                startingAge = DebutAge;
                age = DebutAge + years % CareerLength;
            }

            player.Age = (int)age;
            // Players who were already veterans at the baseline keep their
            // original ratings until another season has actually elapsed.
            int decline = Math.Max(0, player.Age - Math.Max(startingAge, DeclineAfter(player.Position)));
            if (decline > 0)
            {
                player.Pace = Math.Max(1, player.Pace - decline);
                player.Agility = Math.Max(1, player.Agility - decline);
                player.Physical = Math.Max(1, player.Physical - decline / 2);
                player.Overall = Math.Max(1, player.Overall - decline / 2);
            }
            return player;
        }

        private static void Replace(WorldPlayer player, int generation, int worldSeed)
        {
            string root = player.Id;
            string suffix = Suffix + generation.ToString(CultureInfo.InvariantCulture);
            player.Id = root + suffix;
            successorNames ??= new();
            var key = (worldSeed, player.Id, player.ClubId, player.Name);
            if (!successorNames.TryGetValue(key, out string name))
            {
                if (successorNames.Count >= 4096)
                    successorNames.Clear();
                successorNames[key] = name = SuccessorName(player, root, suffix, generation, worldSeed);
            }
            player.Name = name;
            player.FaceVariant = (player.FaceVariant + 1 + (generation - 1) % 24) % 25;

            // Start from the original positional profile, never the retiring
            // player's trained attributes or late-career deductions.
            var random = new DeterministicRandom(WorldHash.Combine(player.Id, unchecked((uint)worldSeed)));
            int adjustment = random.Range(-5, 2);
            int Rating(int value) => Math.Clamp(value + adjustment + random.Range(-3, 4), 1, 96);
            player.Overall = Math.Clamp(player.Overall + adjustment, 40, 94);
            player.Pace = Rating(player.Pace);
            player.Shooting = Rating(player.Shooting);
            player.Passing = Rating(player.Passing);
            player.Defending = Rating(player.Defending);
            player.Physical = Rating(player.Physical);
            player.Balance = Rating(player.Balance);
            player.Agility = Rating(player.Agility);
            player.Dribbling = Rating(player.Dribbling);
            player.HeightCm += random.Range(-3, 4);
            player.LeftFooted = random.Range(0, 4) == 0;
            player.HairStyle = random.Range(0, 6);
        }

        private static string SuccessorName(WorldPlayer player, string root, string suffix, int generation, int worldSeed)
        {
            var club = WorldDatabase.GetClub(player.ClubId);
            var style = club == null ? NameStyle.English : WorldDatabase.GetCountry(club.CountryId).NameStyle;
            var squad = WorldDatabase.GetSquad(player.ClubId);
            int slot = Array.FindIndex(squad, member => member.Id == root);
            string group = slot < 0 ? root : player.ClubId;
            var names = new DeterministicRandom(WorldHash.Combine(group + suffix + "|names", unchecked((uint)worldSeed)));
            var used = new HashSet<string>(StringComparer.Ordinal) { player.Name };
            foreach (var member in squad)
                used.Add(member.Name);

            // Adjacent generations overlap. Use disjoint name pools and replay
            // at most one 25-player squad irrespective of the career length.
            string name = string.Empty;
            for (int i = 0; i <= Math.Max(0, slot); i++)
            {
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    name = WorldNames.PersonName(style, names);
                    if (WorldHash.Index(name, 2) == generation % 2 && used.Add(name))
                        break;
                    if (attempt == 31)
                        name += " " + (char)('A' + i) + ".";
                }
            }
            return name;
        }
    }
}
