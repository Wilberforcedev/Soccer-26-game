using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    // The squad preview and the match must pick the same starting eleven.
    public static class CareerLineup
    {
        internal static bool SetNextStarter(CareerSaveData save, string playerId,
            Func<CareerSaveData, bool> persist, out string message)
        {
            var player = string.IsNullOrEmpty(playerId) || save == null ? null :
                Array.Find(CareerTransferSystem.GetSquad(save, save.managedClubId), p => p.Id == playerId);
            if (save == null || (player == null && !string.IsNullOrEmpty(playerId)))
            {
                message = "Choose a player in your squad.";
                return false;
            }

            var previous = save.nextStarterId;
            save.nextStarterId = player?.Id ?? string.Empty;
            if (!persist(save))
            {
                save.nextStarterId = previous;
                message = "Lineup could not be saved. Please try again.";
                return false;
            }
            message = player == null ? "Automatic selection restored." : player.Name + " will start the next match.";
            return true;
        }

        public static WorldPlayer[] Select(WorldPlayer[] squad, string formation, string nextStarterId = null)
        {
            var lineup = new WorldPlayer[11];
            if (squad == null || squad.Length == 0)
                return lineup;

            // Stable sorting keeps the existing squad order for equal ratings.
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var ranked = squad.Where(p => p != null).OrderByDescending(p => p.Overall)
                .Where(p => string.IsNullOrEmpty(p.Id) || ids.Add(p.Id)).ToArray();
            // A nomination is resolved against the current squad. A missing ID falls back to normal
            // selection even if the save still contains the old pick.
            var nominee = string.IsNullOrEmpty(nextStarterId) ? null : Array.Find(ranked, p => p.Id == nextStarterId);
            int replacement = -1;
            for (int i = 0; i < lineup.Length; i++)
            {
                var role = RoleForIndex(i, formation);
                lineup[i] = Array.Find(ranked, p => p.Position == role && !lineup.Contains(p));
                if (nominee?.Position == role)
                    replacement = i;
            }

            // The final slot for that role holds its lowest rated starter.
            if (replacement >= 0 && !lineup.Contains(nominee))
                lineup[replacement] = nominee;

            // Give every specialist a place before covering shortages. The
            // displaced starter can still fill a vacancy elsewhere in the XI.
            for (int i = 1; i < lineup.Length; i++)
                if (lineup[i] == null)
                    lineup[i] = Array.Find(ranked, p => p.Position != PlayerPosition.Goalkeeper && !lineup.Contains(p));

            // A twelve-player squad can have three keepers and only nine
            // outfielders. The best unused reserve covers an empty slot.
            if (ranked.Length >= lineup.Length)
                for (int i = 0; i < lineup.Length; i++)
                    if (lineup[i] == null)
                        lineup[i] = Array.Find(ranked, p => !lineup.Contains(p));
            return lineup;
        }

        internal static int[] MatchNumbers(WorldPlayer[] lineup)
        {
            var numbers = new int[lineup.Length];
            var used = new HashSet<int>();
            for (var i = 0; i < lineup.Length; i++)
            {
                var number = lineup[i]?.ShirtNumber ?? 0;
                if (number >= 1 && number <= 99 && used.Add(number))
                    numbers[i] = number;
            }

            // Keep generated replacements from taking another starter's career number.
            var next = 1;
            for (var i = 0; i < numbers.Length; i++)
            {
                if (numbers[i] != 0)
                    continue;
                while (used.Contains(next))
                    next++;
                numbers[i] = next++;
            }
            return numbers;
        }

        // The pitch preview and match simulation both use this slot mapping. Compare it with
        // CareerFormationSystem if a player appears on the wrong line.
        public static PlayerPosition RoleForIndex(int index, string formation)
        {
            if (index == 0)
                return PlayerPosition.Goalkeeper;

            return formation switch
            {
                "4-2-3-1" => index <= 4 ? PlayerPosition.Defender : index <= 9 ? PlayerPosition.Midfielder : PlayerPosition.Forward,
                "4-4-2" => index <= 4 ? PlayerPosition.Defender : index <= 8 ? PlayerPosition.Midfielder : PlayerPosition.Forward,
                "3-5-2" => index <= 3 ? PlayerPosition.Defender : index <= 8 ? PlayerPosition.Midfielder : PlayerPosition.Forward,
                _ => index <= 4 ? PlayerPosition.Defender : index <= 7 ? PlayerPosition.Midfielder : PlayerPosition.Forward
            };
        }
    }
}
