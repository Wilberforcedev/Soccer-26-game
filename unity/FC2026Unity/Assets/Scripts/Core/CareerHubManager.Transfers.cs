using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void ClearTransferLists()
        {
            visibleTargets = null;
            marketCache = null;
            scoutCache = null;
            scoutCacheClubId = string.Empty;
        }

        private void ResetTransferFilters()
        {
            transferPosition = null;
            affordableOnly = false;
            visibleTargets = null;
            transferScroll = Vector2.zero;
            transferNotice = null;
        }

        private void SelectTransferTab(TransferTab tab)
        {
            // A pending contract and the Scout path belong to the previous tab. Reset both before the
            // next list processes a tap.
            transferTab = tab;
            selectedTransferPlayerId = string.Empty;
            scoutCountryId = scoutClubId = string.Empty;
            scoutSecondDivision = false;
            scoutScroll = Vector2.zero;
            CancelTransfer();
            ResetTransferFilters();
        }

        private void ResetTransferBrowser()
        {
            SelectTransferTab(TransferTab.Market);
            ClearTransferLists();
        }

        private void CancelTransfer()
        {
            transferReview = null;
            reviewedPlayer = null;
            transferSaveFailed = false;
        }

        private void CloseTransfers()
        {
            showTransfers = false;
            CancelTransfer();
        }

        private void OpenTransfers()
        {
            ResetTransferBrowser();
            showTransfers = true;
        }

        private void DrawTransfers(Rect panel)
        {
            if (transferReview != null)
            {
                DrawTransferReview(panel);
                return;
            }

            var budget = new TransferBudget(save);
            bool scouting = transferTab == TransferTab.Scout;
            var club = scouting ? WorldDatabase.GetClub(scoutClubId) : null;
            var country = scouting ? WorldDatabase.GetCountry(scoutCountryId) : null;
            string title = scouting ? club?.Name ?? country?.Name ?? "SCOUT" : "TRANSFERS";
            string balance = CareerTransferSystem.FormatMoney(budget.Balance);
            string wages = CareerTransferSystem.FormatMoney(budget.WageBill) + "/" +
                CareerTransferSystem.FormatMoney(budget.WageLimit);
            string size = $"{budget.SquadSize}/{CareerTransferSystem.MaxSquadSize}";
            string caption = panel.width < 380f ? $"{balance}  •  {wages}/wk  •  {size}"
                : $"Budget {balance}  •  Wages {wages}/wk  •  Squad {size}";
            float top = DrawHeader(panel, title, caption, true, BackFromTransfers);
            if (!showTransfers)
                return;

            var view = new TransferLayout(panel, top, scouting && country == null);
            if (DrawTransferTab(view, TransferTab.Market, "MARKET") ||
                DrawTransferTab(view, TransferTab.Scout, "SCOUT") ||
                DrawTransferTab(view, TransferTab.Squad, "MY SQUAD"))
                return;

            if (scouting)
                DrawScoutContent(view, country, club, budget);
            else if (transferTab == TransferTab.Squad)
                DrawContractList(view);
            else
            {
                marketCache ??= CareerTransferSystem.GetMarket(save);
                DrawOffers(view, marketCache, budget);
            }
        }

        private bool DrawTransferTab(TransferLayout view, TransferTab tab, string label)
        {
            if (!PageTab(view.Tab((int)tab), label, transferTab == tab))
                return false;
            SelectTransferTab(tab);
            return true;
        }

        private void DrawOffers(TransferLayout view, TransferTarget[] targets, TransferBudget budget)
        {
            var position = transferPosition.HasValue ? PositionLabel(transferPosition.Value) : "ALL";
            if (FittedButton(view.Option(0, 2), "POSITION  •  " + position, buttonStyle))
            {
                transferPosition = transferPosition switch
                {
                    null => PlayerPosition.Goalkeeper,
                    PlayerPosition.Goalkeeper => PlayerPosition.Defender,
                    PlayerPosition.Defender => PlayerPosition.Midfielder,
                    PlayerPosition.Midfielder => PlayerPosition.Forward,
                    _ => null
                };
                visibleTargets = null;
                transferNotice = null;
            }
            if (PageTab(view.Option(1, 2), affordableOnly ? "AFFORDABLE" : "ANY PRICE", affordableOnly))
            {
                affordableOnly = !affordableOnly;
                visibleTargets = null;
                transferNotice = null;
            }
            // Null requests a fresh filter pass. Keep a genuine empty result cached until the player
            // changes a filter or the underlying offers change.
            if (visibleTargets == null)
            {
                visibleTargets = budget.Filter(targets, transferPosition, affordableOnly);
                transferScroll = Vector2.zero;
            }

            if (visibleTargets.Length == 0)
            {
                string reason = affordableOnly && budget.SquadSize >= CareerTransferSystem.MaxSquadSize
                    ? "Squad full. Sell or release a player first."
                    : "No matches. Change the position or price filter.";
                FittedLabel(view.List, reason, noticeStyle);
            }
            else
                DrawTransferGrid(view.List, visibleTargets, null, budget);

            string hint = $"{visibleTargets.Length} players  •  Tap a player to review the deal.";
            FittedLabel(view.Notice, transferNotice ?? hint, noticeStyle);
        }

        private void DrawContractList(TransferLayout view)
        {
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var player = FindSquadPlayer(squad, selectedTransferPlayerId);
            if (player == null)
                FittedLabel(view.Toolbar, "Select a player to manage their contract.", noticeStyle);
            else
            {
                int end = CareerAgeSystem.FinalSeason(save, player);
                var renew = view.Option(0, 3);
                if (CareerTransferSystem.ContractExpiry(save, player.Id) >= end)
                    FittedLabel(renew, $"RETIRES S{end}", noticeStyle);
                else if (FittedButton(renew, "RENEW", buttonStyle))
                    ReviewTransfer(TransferAction.Renew, player);
                if (FittedButton(view.Option(1, 3), "SELL", buttonStyle))
                    ReviewTransfer(TransferAction.Sell, player);
                if (FittedButton(view.Option(2, 3), "RELEASE", dangerButtonStyle))
                    ReviewTransfer(TransferAction.Release, player);
            }

            DrawTransferGrid(view.List, null, squad, default);
            FittedLabel(view.Notice, transferNotice ?? player?.Name ?? "MY SQUAD", noticeStyle);
        }

        private static WorldPlayer FindSquadPlayer(WorldPlayer[] squad, string playerId)
        {
            if (squad == null || string.IsNullOrEmpty(playerId))
                return null;
            foreach (var player in squad)
            {
                if (player != null && player.Id == playerId)
                    return player;
            }
            return null;
        }
    }
}
