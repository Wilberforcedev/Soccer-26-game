using System;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void CancelTransfer()
        {
            pendingTransferPlayerId = string.Empty;
            pendingTransferAction = TransferAction.None;
        }

        private void ClearTransferLists()
        {
            marketCache = null;
            scoutCache = null;
            scoutCacheClubId = string.Empty;
        }

        private void SelectTransferTab(TransferTab tab)
        {
            transferTab = tab;
            CancelTransfer();
            if (tab != TransferTab.Squad)
                selectedTransferPlayerId = string.Empty;
            if (tab == TransferTab.Scout)
                scoutScroll = Vector2.zero;
            else
                transferScroll = Vector2.zero;
        }

        private void ResetTransferBrowser()
        {
            SelectTransferTab(TransferTab.Market);
            ClearTransferLists();
            scoutCountryId = string.Empty;
            scoutClubId = string.Empty;
            scoutScroll = Vector2.zero;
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
            notice = save.twoDivisions ? "Use SCOUT to sign from either division at home or abroad."
                : "Tap a player to sign, then tap again to confirm. SCOUT signs from other countries.";
        }

        private void DrawTransfers(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var club = CareerLeagueSystem.GetManagedClub(save);
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);

            var y = DrawHeader(panel, "TRANSFERS",
                $"Budget {CareerTransferSystem.FormatMoney(save.transferBudget)}  •  Squad {squad.Length}/{CareerTransferSystem.MaxSquadSize}",
                true, CloseTransfers);
            var lineHeight = Mathf.Clamp(panel.height * 0.034f, 18f, 24f);
            GUI.Label(new Rect(x, y, width, lineHeight),
                $"Wages {CareerTransferSystem.FormatMoney(CareerTransferSystem.WageBill(save))}/{CareerTransferSystem.FormatMoney(CareerTransferSystem.WageBudget(club))} per week",
                smallStyle);

            var tabY = y + lineHeight + 6f;
            var tabHeight = Mathf.Clamp(panel.height * 0.07f, 34f, 44f);
            var gap = 8f;
            var tabWidth = (width - gap * 2f) / 3f;
            var tabFont = HubTheme.ResponsiveFontSize(58f, 11, 16);
            if (GUI.Button(new Rect(x, tabY, tabWidth, tabHeight), "MARKET",
                HubTheme.Tab(tabFont, transferTab == TransferTab.Market)))
                SelectTransferTab(TransferTab.Market);
            if (GUI.Button(new Rect(x + tabWidth + gap, tabY, tabWidth, tabHeight), "SCOUT",
                HubTheme.Tab(tabFont, transferTab == TransferTab.Scout)))
            {
                SelectTransferTab(TransferTab.Scout);
                notice = "Scout any country, then choose a club and a player. Foreign deals add a premium.";
            }
            if (GUI.Button(new Rect(x + (tabWidth + gap) * 2f, tabY, tabWidth, tabHeight), "MY SQUAD",
                HubTheme.Tab(tabFont, transferTab == TransferTab.Squad)))
                SelectTransferTab(TransferTab.Squad);

            bool scouting = transferTab == TransferTab.Scout;
            bool showingSquad = transferTab == TransferTab.Squad;
            var listTop = tabY + tabHeight + 8f;
            // A short screen already has the header back arrow. Leave enough
            // space to tap a whole player or club row below the scout controls.
            var footerHeight = scouting && panel.height < 380f
                ? 0f : Mathf.Clamp(panel.height * 0.09f, 40f, 58f);
            var footerY = panel.yMax - footerHeight - 12f;
            var noticeHeight = Mathf.Clamp(panel.height * 0.045f, 20f, 28f);
            var actionHeight = showingSquad ? Mathf.Clamp(panel.height * 0.085f, 36f, 50f) : 0f;
            var actionY = footerY - noticeHeight - actionHeight - (actionHeight > 0f ? 6f : 0f);
            var viewHeight = Mathf.Max(40f, actionY - listTop - 6f);

            var grid = new Rect(x, listTop, width, viewHeight);
            if (scouting)
            {
                DrawScoutContent(x, width, listTop, viewHeight);
            }
            else if (showingSquad)
            {
                DrawTransferGrid(grid, Array.Empty<TransferTarget>(), squad, true);
                DrawSquadTransferActions(x, width, actionY, actionHeight, squad);
            }
            else
            {
                marketCache ??= CareerTransferSystem.GetMarket(save);
                DrawTransferGrid(grid, marketCache, null, false);
            }

            GUI.Label(new Rect(x, footerY - noticeHeight, width, noticeHeight), notice, smallStyle);
            if (footerHeight > 0f && GUI.Button(new Rect(x, footerY, width, footerHeight), "BACK TO CAREER", buttonStyle))
                CloseTransfers();
        }

        private void DrawTransferGrid(Rect area, TransferTarget[] targets, WorldPlayer[] squad, bool squadView)
        {
            var count = squadView ? squad?.Length ?? 0 : targets?.Length ?? 0;
            var columns = area.width >= 620f ? 4 : area.width >= 440f ? 3 : area.width >= 292f ? 2 : 1;
            var gap = 8f;
            var usable = Mathf.Max(60f, area.width - 20f);
            var cardWidth = (usable - gap * (columns - 1)) / columns;
            var cardHeight = Mathf.Clamp(cardWidth * 0.82f, 110f, 150f);
            var rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)columns));

            var squadFull = CareerTransferSystem.GetSquad(save, save.managedClubId).Length >=
                            CareerTransferSystem.MaxSquadSize;
            var wageBill = CareerTransferSystem.WageBill(save);
            var wageCeiling = CareerTransferSystem.WageBudget(CareerLeagueSystem.GetManagedClub(save));
            var ownKit = (Color32)CareerKitSystem.GetPrimary(save.managedClubId,
                CareerKitSystem.GetActiveMatchSlot(save.managedClubId), Color.white);

            transferScroll = GUI.BeginScrollView(area, transferScroll,
                new Rect(0f, 0f, usable, rows * (cardHeight + gap)));
            for (var i = 0; i < count; i++)
            {
                var rect = new Rect((i % columns) * (cardWidth + gap), (i / columns) * (cardHeight + gap),
                    cardWidth, cardHeight);
                if (squadView)
                {
                    var player = squad[i];
                    var expiry = CareerTransferSystem.ContractExpiry(save, player.Id);
                    string contract = player.Age == CareerAgeSystem.RetirementAge - 1
                        ? "FINAL SEASON" : $"CONTRACT S{expiry}";
                    var clicked = DrawTransferCard(rect, player, ownKit, contract,
                        CareerTransferSystem.FormatMoney(CareerTransferSystem.MarketValue(player)),
                        false, false, player.Id == selectedTransferPlayerId);
                    if (clicked)
                    {
                        selectedTransferPlayerId = player.Id;
                        CancelTransfer();
                    }
                }
                else
                {
                    var target = targets[i];
                    var armed = target.Player.Id == pendingTransferPlayerId && pendingTransferAction == TransferAction.Sign;
                    var blocked = squadFull
                                  || target.Price > save.transferBudget
                                  || wageBill + target.Wage > wageCeiling;
                    var targetClub = string.IsNullOrEmpty(target.ClubId)
                        ? null : WorldDatabase.GetClub(target.ClubId);
                    var clubLabel = string.IsNullOrEmpty(target.ClubId)
                        ? "FREE AGENT"
                        : targetClub?.ShortName ?? "—";
                    var premium = CareerTransferSystem.ClubPremium(save, targetClub);
                    var detailLine = $"{clubLabel}  •  {CareerTransferSystem.FormatMoney(target.Wage)}/wk";
                    var priceLine = premium > 0
                        ? $"{CareerTransferSystem.FormatMoney(target.Price)} (+{premium}%)"
                        : CareerTransferSystem.FormatMoney(target.Price);
                    var clicked = DrawTransferCard(rect, target.Player,
                        targetClub == null ? new Color32(0x3F, 0x57, 0x6B, 0xFF) : ToColor32(targetClub.PrimaryColor),
                        detailLine, priceLine, armed, blocked, false);
                    if (!clicked)
                        continue;
                    if (armed || blocked)
                    {
                        ExecuteTransfer(TransferAction.Sign, target.Player.Id);
                    }
                    else
                    {
                        string prompt = target.Player.Age == CareerAgeSystem.RetirementAge - 1
                            ? $"{target.Player.Name} retires this season. Tap again to sign."
                            : "Tap again to confirm the signing of " + target.Player.Name + ".";
                        ArmTransfer(TransferAction.Sign, target.Player.Id, prompt);
                    }
                }
            }
            GUI.EndScrollView();
        }

        private bool DrawTransferCard(Rect rect, WorldPlayer player, Color32 kit, string line1, string line2,
            bool armed, bool blocked, bool selected)
        {
            var previous = GUI.color;
            var alpha = blocked ? DisabledRowAlpha : 1f;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Box(rect, GUIContent.none, armed || selected ? heroCardStyle : cardStyle);

            var pad = Mathf.Clamp(rect.width * 0.07f, 8f, 14f);
            var ovrHeight = Mathf.Clamp(rect.height * 0.2f, 20f, 32f);
            GUI.Label(new Rect(rect.x + pad, rect.y + pad - 2f, rect.width * 0.4f, ovrHeight),
                player.Overall.ToString(), transferOvrStyle);
            GUI.Label(new Rect(rect.x + pad, rect.y + pad + ovrHeight - 4f, rect.width - 2f * pad - rect.width * .3f, 16f),
                $"{PositionLabel(player.Position)}  •  {player.Age}", cardCaptionStyle);

            var jersey = Mathf.Clamp(rect.width * 0.3f, 24f, 46f);
            GUI.color = new Color(kit.r / 255f, kit.g / 255f, kit.b / 255f, alpha);
            GUI.DrawTexture(new Rect(rect.xMax - pad - jersey, rect.y + pad, jersey, jersey),
                HubTheme.RoundedShape(10));
            GUI.color = new Color(1f, 1f, 1f, alpha);

            if (rect.yMax >= transferScroll.y && rect.y <= transferScroll.y + Screen.height)
                DrawPortrait(new Rect(rect.xMax - pad - jersey + 2f, rect.y + pad + 2f,
                    jersey - 4f, jersey - 4f), player);

            var nameHeight = Mathf.Clamp(rect.height * 0.15f, 16f, 22f);
            var lineHeight = Mathf.Clamp(rect.height * 0.12f, 13f, 18f);
            var line2Y = rect.yMax - pad - lineHeight;
            var line1Y = line2Y - lineHeight;
            var nameY = line1Y - nameHeight;
            GUI.Label(new Rect(rect.x + pad, nameY, rect.width - pad * 2f, nameHeight), player.Name,
                transferNameStyle);
            GUI.Label(new Rect(rect.x + pad, line1Y, rect.width - pad * 2f, lineHeight), line1,
                cardCaptionStyle);
            GUI.Label(new Rect(rect.x + pad, line2Y, rect.width - pad * 2f, lineHeight),
                armed ? "CONFIRM SIGN" : line2, armed ? highlightStyle : statValueStyle);

            GUI.color = previous;
            return GUI.Button(rect, GUIContent.none, hitboxStyle);
        }

        private void DrawSquadTransferActions(float x, float width, float y, float height, WorldPlayer[] squad)
        {
            var player = FindSquadPlayer(squad, selectedTransferPlayerId);
            if (player == null)
            {
                GUI.Label(new Rect(x, y, width, height), "Select a player to manage his contract.", smallStyle);
                return;
            }

            var gap = 6f;
            var buttonWidth = (width - gap * 2f) / 3f;
            var sellArmed = pendingTransferPlayerId == player.Id && pendingTransferAction == TransferAction.Sell;
            var releaseArmed = pendingTransferPlayerId == player.Id && pendingTransferAction == TransferAction.Release;

            var renew = new Rect(x, y, buttonWidth, height);
            if (CareerTransferSystem.ContractExpiry(save, player.Id) >= CareerAgeSystem.FinalSeason(save, player))
                GUI.Label(renew, $"RETIRES S{CareerAgeSystem.FinalSeason(save, player)}", cardCaptionStyle);
            else if (GUI.Button(renew, "RENEW", buttonStyle))
                ExecuteTransfer(TransferAction.Renew, player.Id);
            if (GUI.Button(new Rect(x + buttonWidth + gap, y, buttonWidth, height),
                sellArmed ? "CONFIRM SELL" : "SELL", sellArmed ? dangerButtonStyle : buttonStyle))
            {
                if (sellArmed)
                    ExecuteTransfer(TransferAction.Sell, player.Id);
                else
                    ArmTransfer(TransferAction.Sell, player.Id, "Tap again to sell " + player.Name + ".");
            }
            if (GUI.Button(new Rect(x + (buttonWidth + gap) * 2f, y, buttonWidth, height),
                releaseArmed ? "CONFIRM FREE" : "RELEASE", releaseArmed ? dangerButtonStyle : buttonStyle))
            {
                if (releaseArmed)
                    ExecuteTransfer(TransferAction.Release, player.Id);
                else
                    ArmTransfer(TransferAction.Release, player.Id, "Tap again to release " + player.Name + " on a free.");
            }
        }

        private void ArmTransfer(TransferAction action, string playerId, string message)
        {
            pendingTransferPlayerId = playerId;
            pendingTransferAction = action;
            notice = message;
        }

        private void ExecuteTransfer(TransferAction action, string playerId)
        {
            string message;
            bool success;
            switch (action)
            {
                case TransferAction.Sign:
                    success = CareerTransferSystem.SignPlayer(save, playerId, out message);
                    break;
                case TransferAction.Sell:
                    success = CareerTransferSystem.SellPlayer(save, playerId, out message);
                    break;
                case TransferAction.Release:
                    success = CareerTransferSystem.ReleasePlayer(save, playerId, out message);
                    break;
                case TransferAction.Renew:
                    success = CareerTransferSystem.RenewContract(save, playerId, out message);
                    break;
                default:
                    message = "Unknown transfer action.";
                    success = false;
                    break;
            }

            CancelTransfer();
            if (success)
            {
                ClearTransferLists();
                if (!CareerSaveSystem.Save(save))
                    message += " The change could not be saved.";
                else if (action == TransferAction.Sell || action == TransferAction.Release)
                    selectedTransferPlayerId = string.Empty;
            }

            notice = message;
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
