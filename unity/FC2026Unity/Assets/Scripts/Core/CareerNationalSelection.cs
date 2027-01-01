using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    internal static class CareerNationalSelection
    {
        internal const string Formation = "4-3-3";
        private const int TeamSize = 11;

        internal static WorldPlayer[] Pool(CareerSaveData save, string countryId)
        {
            var league = WorldDatabase.GetLeagueForCountry(countryId);
            if (save == null || league == null)
                return Array.Empty<WorldPlayer>();

            // Eligibility follows the original roster slot through transfers and
            // retirement. Project private copies before assigning current clubs.
            int count = WorldDatabase.ClubsPerLeague * WorldDatabase.PlayersPerClub;
            var players = new Dictionary<string, WorldPlayer>(save.twoDivisions ? 2 * count : count,
                StringComparer.Ordinal);
            void AddDivision(WorldLeague division)
            {
                foreach (var club in WorldDatabase.GetLeagueClubs(division.Id))
                    foreach (var source in WorldDatabase.GetSquad(club.Id))
                        players[source.Id] = CareerAgeSystem.Current(save, source);
            }
            AddDivision(league);
            if (save.twoDivisions)
                AddDivision(WorldDatabase.GetSecondLeagueForCountry(countryId));

            bool homeAcademy = CareerLeagueSystem.GetManagedClub(save)?.CountryId == countryId;
            foreach (var move in save.playerMoves ?? Array.Empty<CareerPlayerMove>())
            {
                if (string.IsNullOrEmpty(move?.playerId))
                    continue;
                // Moves can refer to a retired player’s successor. Match the original slot before
                // assigning the current club or looking up an academy graduate.
                string sourceId = CareerAgeSystem.SourceId(move.playerId);
                if (!players.TryGetValue(sourceId, out var player))
                {
                    if (!homeAcademy)
                        continue;
                    player = AcademyProspect.FromRegistration(save, move)?.Player;
                    if (player == null)
                        continue;
                    players[sourceId] = player;
                }
                player.ClubId = move.clubId ?? string.Empty;
            }

            foreach (var player in players.Values)
                if (player.ClubId == save.managedClubId)
                    CareerDevelopmentSystem.Apply(save, player);

            return players.Values.OrderByDescending(p => p.Overall)
                .ThenBy(p => p.Name, StringComparer.Ordinal)
                .ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
        }

        internal static bool Valid(CareerSaveData save, string countryId, string[] ids)
        {
            if (save == null || WorldDatabase.GetCountry(countryId) == null || ids?.Length != TeamSize)
                return false;

            // Save validation needs only eleven original clubs, not a full pool.
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < TeamSize; i++)
            {
                if (string.IsNullOrEmpty(ids[i]) || !used.Add(ids[i]))
                    return false;
                var player = CareerTransferSystem.ResolvePlayer(save, ids[i]);
                if (player == null || player.Position != CareerLineup.RoleForIndex(i, Formation) ||
                    WorldDatabase.GetClub(player.ClubId)?.CountryId != countryId)
                    return false;
            }
            return true;
        }

        internal static WorldPlayer[] Lineup(WorldPlayer[] pool, string[] ids = null)
        {
            if (pool == null || pool.Length < TeamSize)
                return Array.Empty<WorldPlayer>();
            bool automatic = ids == null || ids.Length == 0;
            if (!automatic && ids.Length != TeamSize)
                return Array.Empty<WorldPlayer>();

            var best = automatic ? CareerLineup.Select(pool, Formation) : null;
            var lineup = new WorldPlayer[TeamSize];
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < TeamSize; i++)
            {
                // Manual selections are ordered by formation slot. The right eleven IDs in the wrong
                // order can fail the position check.
                var player = automatic ? best[i] : Array.Find(pool, p => p?.Id == ids[i]);
                if (string.IsNullOrEmpty(player?.Id) || !used.Add(player.Id) ||
                    player.Position != CareerLineup.RoleForIndex(i, Formation))
                    return Array.Empty<WorldPlayer>();

                lineup[i] = CareerTransferSystem.Clone(player);
                lineup[i].ShirtNumber = i + 1;
            }
            return lineup;
        }
    }
}
