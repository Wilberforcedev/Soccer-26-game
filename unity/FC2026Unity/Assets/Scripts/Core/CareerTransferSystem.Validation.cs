using System;
using System.Collections.Generic;

namespace FC2026.Core
{
    public static partial class CareerTransferSystem
    {
        public static void Normalize(CareerSaveData save)
        {
            if (save == null)
                return;

            save.playerMoves = CompactMoves(save.playerMoves);
            save.contracts ??= Array.Empty<CareerContract>();
            save.lastTransferSummary ??= string.Empty;
            if (save.lastTransferSummary.Length > MaxTransferSummaryLength)
                save.lastTransferSummary = save.lastTransferSummary.Substring(0, MaxTransferSummaryLength);
            // EnsureContracts reads the squad through the cache. Drop the old roster first or a
            // released player can get another contract during load.
            Invalidate();
            EnsureContracts(save);
        }

        public static bool DataIsValid(CareerSaveData save)
        {
            if (save == null || save.playerMoves == null || save.contracts == null)
                return false;
            if (save.playerMoves.Length > MaxStoredMoves || save.contracts.Length > MaxSquadSize)
                return false;
            if (!string.IsNullOrEmpty(save.lastTransferSummary) &&
                save.lastTransferSummary.Length > MaxTransferSummaryLength)
            {
                return false;
            }

            var movedPlayers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var move in save.playerMoves)
            {
                if (move == null || string.IsNullOrEmpty(move.playerId) || !movedPlayers.Add(move.playerId))
                    return false;
                if (move.season < 0 || move.fee < 0)
                    return false;
                // A move must resolve to the current occupant of the roster slot. At retirement, check
                // RefreshRegistrations for a stale generation suffix.
                if (ResolveMove(save, move) == null)
                    return false;
                if (!string.IsNullOrEmpty(move.clubId) && !Available(save, move.clubId))
                    return false;
            }

            var contractedPlayers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var contract in save.contracts)
            {
                if (contract == null || string.IsNullOrEmpty(contract.playerId) ||
                    !contractedPlayers.Add(contract.playerId))
                {
                    return false;
                }
                if (contract.expirySeason < save.season)
                    return false;
                if (ClubOf(save, contract.playerId) != save.managedClubId)
                    return false;
            }

            return true;
        }
    }
}
