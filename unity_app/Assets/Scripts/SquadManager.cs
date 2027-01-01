using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FC2026
{
    public enum SigningResult { Signed, SquadUnavailable, AlreadyInSquad, InsufficientFunds }

    public sealed class SquadManager : MonoBehaviour
    {
        private const int StartingSlots = 11;
        public TeamData CurrentTeam { get; private set; }
        public IReadOnlyList<PlayerData> StartingEleven => startingEleven;
        public int TeamChemistry => Mathf.Clamp(88 + startingEleven.Count(p => p != null) / 2, 0, 100);
        public event Action SquadChanged;

        [SerializeField] private List<PlayerData> startingEleven = new();

        public void Initialize(TeamData team)
        {
            CurrentTeam = team;
            startingEleven = team.players.Take(StartingSlots).ToList();
            SquadChanged?.Invoke();
        }

        // Store and market cards may describe the same player with different objects.
        // Check the stable ID before spending any of the career budget.
        public SigningResult SignPlayer(PlayerData player, int fee, CareerManager career)
        {
            var players = CurrentTeam?.players;
            if (players == null || player == null)
                return SigningResult.SquadUnavailable;
            if (players.Any(member => member != null && member.id == player.id))
                return SigningResult.AlreadyInSquad;
            if (fee < 0 || (career != null && !career.SpendTransferBudget(fee)))
                return SigningResult.InsufficientFunds;
            // Signing places the player in the full roster. The starting eleven has
            // its own slots and stays unchanged until a lineup edit.
            players.Add(player);
            return SigningResult.Signed;
        }

        public void SetPlayer(int slot, PlayerData player)
        {
            if (slot < 0 || slot >= StartingSlots)
                return;
            while (startingEleven.Count < StartingSlots)
                startingEleven.Add(null);
            startingEleven[slot] = player;
            SquadChanged?.Invoke();
        }

        public void SwapPlayers(int firstSlot, int secondSlot)
        {
            if (firstSlot < 0 || secondSlot < 0 || firstSlot >= startingEleven.Count || secondSlot >= startingEleven.Count)
                return;
            (startingEleven[firstSlot], startingEleven[secondSlot]) = (startingEleven[secondSlot], startingEleven[firstSlot]);
            SquadChanged?.Invoke();
        }

        public PlayerData FindBest(PlayerPosition position) => CurrentTeam?.players
            .Where(p => p.position == position)
            .OrderByDescending(p => p.overall)
            .FirstOrDefault();
    }
}
