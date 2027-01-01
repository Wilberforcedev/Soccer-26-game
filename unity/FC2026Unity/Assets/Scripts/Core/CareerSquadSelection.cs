using System;
using System.Collections.Generic;
using FC2026.World;

namespace FC2026.Core
{
    internal sealed class CareerSquadSelection
    {
        private readonly WorldPlayer[] squad;
        private readonly string formation;
        internal readonly string PreferredId;
        internal readonly WorldPlayer[] Lineup;
        internal readonly IReadOnlyList<WorldPlayer> Players;
        internal readonly int StarterCount, Overall;
        internal readonly int PreferredIndex = -1;
        internal int BenchCount => Players.Count - StarterCount;

        internal CareerSquadSelection(WorldPlayer[] squad, string formation, string preferredId)
        {
            this.squad = squad;
            this.formation = formation;
            PreferredId = preferredId;
            squad ??= Array.Empty<WorldPlayer>();
            Lineup = CareerLineup.Select(squad, formation, preferredId);
            var players = new List<WorldPlayer>(squad.Length);

            // Keep empty slots on the pitch but skip them in the list and the average.
            var ids = new HashSet<string>(StringComparer.Ordinal);
            int total = 0;
            foreach (var player in Lineup)
            {
                if (player == null)
                    continue;
                if (!string.IsNullOrEmpty(preferredId) && player.Id == preferredId)
                    PreferredIndex = players.Count;
                players.Add(player);
                ids.Add(player.Id);
                total += player.Overall;
            }
            StarterCount = players.Count;
            Overall = StarterCount == 0 ? 0 : (int)Math.Round((double)total / StarterCount);

            // The transfer system owns the squad array and uses its order for shirt numbers.
            foreach (var player in squad)
            {
                if (player == null)
                    continue;
                // Match CareerLineup's handling of temporary players without a saved ID.
                if (string.IsNullOrEmpty(player.Id) ? !players.Contains(player) : ids.Add(player.Id))
                    players.Add(player);
            }
            Players = players;
        }

        // Training and transfers replace the cached roster. A mentality change only moves the cards.
        internal bool Matches(WorldPlayer[] roster, string shape, string preferredId) =>
            squad == roster && formation == shape && PreferredId == preferredId;
    }
}
