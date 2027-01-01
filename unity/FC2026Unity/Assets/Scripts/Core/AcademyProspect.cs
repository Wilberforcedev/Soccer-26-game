using System;
using System.Collections.Generic;
using System.Globalization;
using FC2026.World;

namespace FC2026.Core
{
    public sealed class AcademyProspect
    {
        public WorldPlayer Player { get; }
        public int Potential { get; }

        private AcademyProspect(WorldPlayer player, int potential)
        {
            Player = player;
            Potential = potential;
        }

        private const string Marker = "-YA-";

        internal static string IdFor(WorldClub club, int season, int slot) =>
            FormattableString.Invariant($"{club.Id}{Marker}{season}-{slot}");

        // Academy ids are part of the save format. Accept only the canonical
        // form for this club, with an intake no later than the recorded move.
        internal static AcademyProspect FromRegistration(CareerSaveData save, CareerPlayerMove move)
        {
            if (save == null || string.IsNullOrEmpty(move?.playerId) ||
                move.season < 1 || move.season > save.season)
                return null;

            // A registration can belong to a successor. Strip the retirement suffix before decoding
            // the intake season and position slot.
            var root = CareerAgeSystem.SourceId(move.playerId);
            var prefix = save.managedClubId + Marker;
            if (!root.StartsWith(prefix, StringComparison.Ordinal))
                return null;
            var parts = root.Substring(prefix.Length).Split('-');
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int season) ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int slot) ||
                season < 1 || season > move.season || slot >= CareerAcademySystem.IntakeSize)
                return null;

            var club = CareerLeagueSystem.GetManagedClub(save);
            if (club == null || root != IdFor(club, season, slot))
                return null;

            var intake = Generate(save, club, season, slot);
            var current = CareerAgeSystem.Current(save, intake.Player, season);
            int potential = current.Id == root ? intake.Potential :
                CareerDevelopmentSystem.InitialPotential(current);
            return new AcademyProspect(current, potential);
        }

        // A graduate is rebuilt from this key even after a transfer. Only the
        // original generated squad supplies regional appearance and role profiles.
        internal static AcademyProspect Generate(CareerSaveData save, WorldClub club, int season, int slot)
        {
            int worldSeed = save.worldSeed;
            var id = IdFor(club, season, slot);
            var random = new DeterministicRandom(WorldHash.Combine(id, unchecked((uint)worldSeed)));
            var age = random.Range(16, 19);
            var yearsToEighteen = 18 - age;
            var overall = Math.Clamp(club.Strength - random.Range(2, 12) - 2 * yearsToEighteen, 40, 90);
            // Preserve the original random sequence, including names and faces.
            // Rebuilding a graduate must use the facilities available at intake. A later upgrade must
            // leave that player’s starting ratings unchanged.
            int level = CareerFacilitySystem.AcademyLevelFor(save, season);
            var potential = Math.Min(99, overall + random.Range(6, 14) + 2 * yearsToEighteen + 2 * level);
            overall += level;

            var squad = WorldDatabase.GetSquad(club.Id);
            var position = (PlayerPosition)slot;
            var profile = random.Pick(Array.FindAll(squad, player => player.Position == position));
            int Rating(int attribute, int floor) =>
                Math.Clamp(overall + attribute - profile.Overall + random.Range(-4, 5), floor, 96);

            var intake = IdFor(club, season, 0);
            var player = new WorldPlayer
            {
                Id = id,
                ClubId = club.Id,
                Name = IntakeName(club, squad, season, slot, worldSeed),
                Position = position,
                ShirtNumber = 0,
                Age = age,
                Overall = overall,
                Pace = Rating(profile.Pace, 40),
                Shooting = Rating(profile.Shooting, 28),
                Passing = Rating(profile.Passing, 34),
                Defending = Rating(profile.Defending, 28),
                Physical = Rating(profile.Physical, 40),
                Balance = Rating(profile.Balance, 40),
                Agility = Rating(profile.Agility, 40),
                Dribbling = Rating(profile.Dribbling, 40),
                HeightCm = profile.HeightCm - yearsToEighteen,
                LeftFooted = random.Range(0, 4) == 0,
                SkinTone = profile.SkinTone,
                HairColor = profile.HairColor,
                HairStyle = random.Range(0, 6),
                FaceVariant = squad[(WorldHash.Index(intake, squad.Length) + slot) % squad.Length].FaceVariant
            };
            return new AcademyProspect(player, potential);
        }

        // Draw without replacement over 16 intakes. Replaying a bounded
        // sequence keeps each name independent of promotions and transfers,
        // without walking an entire career to rebuild an older player.
        private static string IntakeName(WorldClub club, WorldPlayer[] squad, int season, int slot, int worldSeed)
        {
            const int seasonsPerGroup = 16;
            int offset = (season - 1) % seasonsPerGroup;
            int index = offset * CareerAcademySystem.IntakeSize + slot;
            var group = IdFor(club, season - offset, 0);
            var style = WorldDatabase.GetCountry(club.CountryId).NameStyle;
            var names = new DeterministicRandom(WorldHash.Combine(group + "|names", unchecked((uint)worldSeed)));
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in squad)
                used.Add(member.Name);
            var name = string.Empty;
            for (var i = 0; i <= index; i++)
            {
                name = WorldNames.PersonName(style, names);
                for (var attempt = 0; used.Contains(name) && attempt < 30; attempt++)
                    name = WorldNames.PersonName(style, names);
                if (!used.Add(name))
                    name += " " + (i + 1).ToString(CultureInfo.InvariantCulture);
            }
            return name;
        }
    }
}
