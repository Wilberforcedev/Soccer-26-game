using System;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    internal enum TransferAction { Sign, Sell, Release, Renew }

    // The transfer rules edit contracts and existing registrations in place.
    // Keep both snapshots private so a failed write can be retried unchanged.
    internal sealed class TransferReview
    {
        private readonly string original;
        private readonly string proposal;
        private bool committed;

        internal readonly TransferAction Action;
        internal readonly string PlayerId, Message, OtherClub;
        internal readonly int BudgetAfter, WageBillAfter, SquadSizeAfter, Expiry, Fee;
        internal bool Stale { get; private set; }

        private TransferReview(CareerSaveData before, CareerSaveData after, string original,
            TransferAction action, string playerId, string message)
        {
            this.original = original;
            proposal = JsonUtility.ToJson(after);
            Action = action;
            PlayerId = playerId;
            Message = message;
            BudgetAfter = after.transferBudget;
            Fee = Math.Abs(BudgetAfter - before.transferBudget);
            WageBillAfter = CareerTransferSystem.WageBill(after);
            SquadSizeAfter = CareerTransferSystem.GetSquad(after, after.managedClubId).Length;
            Expiry = CareerTransferSystem.ContractExpiry(after, playerId);
            string club = CareerTransferSystem.ClubOf(action == TransferAction.Sign ? before : after, playerId);
            OtherClub = WorldDatabase.GetClub(club)?.Name;
        }

        internal static TransferReview Prepare(CareerSaveData save, TransferAction action, string playerId,
            out string message)
        {
            message = "Select a player first.";
            if (save == null || string.IsNullOrEmpty(playerId))
                return null;

            string original = JsonUtility.ToJson(save);
            // Run the same transaction used by the game on a copy. The balance and squad count shown
            // during review already include the proposed move.
            var candidate = JsonUtility.FromJson<CareerSaveData>(original);
            bool accepted = action switch
            {
                TransferAction.Sign => CareerTransferSystem.SignPlayer(candidate, playerId, out message),
                TransferAction.Sell => CareerTransferSystem.SellPlayer(candidate, playerId, out message),
                TransferAction.Release => CareerTransferSystem.ReleasePlayer(candidate, playerId, out message),
                TransferAction.Renew => CareerTransferSystem.RenewContract(candidate, playerId, out message),
                _ => false
            };
            return accepted ? new TransferReview(save, candidate, original, action, playerId, message) : null;
        }

        internal bool TryCommit(CareerSaveData current, Func<CareerSaveData, bool> persist,
            out CareerSaveData updated)
        {
            updated = null;
            if (committed || Stale || persist == null)
                return false;

            // A match, a training session or another transfer could have changed
            // the saved squad or its budget while the offer was on screen.
            if (current == null || JsonUtility.ToJson(current) != original)
            {
                Stale = true;
                return false;
            }

            // Save normalization can mutate its argument before the write fails. Deserialize a fresh
            // proposal for each retry.
            var candidate = JsonUtility.FromJson<CareerSaveData>(proposal);
            if (!persist(candidate))
                return false;

            committed = true;
            updated = candidate;
            return true;
        }
    }
}
