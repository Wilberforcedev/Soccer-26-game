using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void ReviewTransfer(TransferAction action, WorldPlayer player)
        {
            transferReview = TransferReview.Prepare(save, action, player.Id, out string message);
            if (transferReview == null)
            {
                transferNotice = message;
                return;
            }
            reviewedPlayer = player;
            transferSaveFailed = false;
        }

        private void DrawTransferReview(Rect panel)
        {
            var player = reviewedPlayer;
            var deal = transferReview;
            string details = $"OVR {player.Overall}  •  {PositionLabel(player.Position)}  •  AGE {player.Age}" +
                $"  •  {CareerTransferSystem.Wage(player):N0}/wk";
            float top = DrawHeader(panel, player.Name, details, true, CancelTransfer);
            if (transferReview == null)
                return;

            var view = new TransferLayout(panel, top);
            if (FittedButton(view.Decision(0), "CANCEL", buttonStyle))
            {
                CancelTransfer();
                return;
            }

            bool leaving = deal.Action == TransferAction.Sell || deal.Action == TransferAction.Release;
            string confirm = deal.Action switch
            {
                TransferAction.Sign => "CONFIRM SIGNING",
                TransferAction.Sell => "CONFIRM SALE",
                TransferAction.Release => "RELEASE PLAYER",
                _ => "RENEW CONTRACT"
            };
            if (FittedButton(view.Decision(1), transferSaveFailed ? "RETRY" : confirm,
                leaving ? dangerButtonStyle : primaryButtonStyle))
            {
                ConfirmTransfer();
                return;
            }

            var terms = new TransferTermsLayout(view.Review);
            GUI.Box(terms.Card, GUIContent.none, cardStyle);
            if (terms.Portrait.height > 0f)
            {
                DrawPortrait(terms.Portrait, player);
                FittedLabel(terms.Attack, $"PAC {player.Pace}    SHO {player.Shooting}    PAS {player.Passing}",
                    tileLabelStyle);
                FittedLabel(terms.Defence, $"DRI {player.Dribbling}    DEF {player.Defending}    PHY {player.Physical}",
                    tileLabelStyle);
            }

            string fee = deal.Action switch
            {
                TransferAction.Sign => deal.Fee > 0 ? $"Pay {deal.Fee:N0} to {deal.OtherClub}" : "Free signing",
                TransferAction.Sell => $"Receive {deal.Fee:N0} from {deal.OtherClub}",
                TransferAction.Release => "Free release. No transfer fee.",
                _ => $"Renew from season {CareerTransferSystem.ContractExpiry(save, player.Id)} to {deal.Expiry}"
            };
            FittedLabel(terms.Line(0), fee, tileLabelStyle);
            FittedLabel(terms.Line(1), $"Transfer budget after deal   {deal.BudgetAfter:N0}", bodyStyle);
            FittedLabel(terms.Line(2), $"Weekly wage bill after deal   {deal.WageBillAfter:N0}", bodyStyle);

            string contract = $"Contract through season {deal.Expiry}";
            if (leaving)
                contract = player.Id == save.nextStarterId
                    ? "This clears your next starter pick." : "The player will leave your squad.";
            else if (player.Age == CareerAgeSystem.RetirementAge - 1)
                contract = "Retires at the end of this season.";
            FittedLabel(terms.Line(3), contract, highlightStyle);

            string status = transferSaveFailed ? "Save failed. Retry or cancel."
                : $"Squad after deal   {deal.SquadSizeAfter}/{CareerTransferSystem.MaxSquadSize}";
            FittedLabel(terms.Line(4), status, transferSaveFailed ? highlightStyle : cardCaptionStyle);
        }

        private void ConfirmTransfer()
        {
            var deal = transferReview;
            var current = CareerSaveSystem.Load();
            // A stale offer must be discarded because the saved squad has changed. A failed write
            // against the same squad leaves the offer open for retry.
            if (!deal.TryCommit(current, CareerSaveSystem.Save, out var updated))
            {
                if (deal.Stale)
                {
                    ApplyLoadedCareer(current, false);
                    showHomeScreen = current == null;
                    notice = "Career changed. The deal was cancelled.";
                }
                else
                    transferSaveFailed = true;
                return;
            }

            // Use the committed copy for later quotes. Reusing a cached list could offer the player
            // who just signed or show the previous wage balance.
            save = updated;
            CancelTransfer();
            ClearTransferLists();
            if (deal.Action == TransferAction.Sell || deal.Action == TransferAction.Release)
                selectedTransferPlayerId = string.Empty;
            transferNotice = notice = deal.Message;
        }
    }
}
