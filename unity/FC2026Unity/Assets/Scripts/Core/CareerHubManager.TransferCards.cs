using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawTransferGrid(Rect area, TransferTarget[] offers, WorldPlayer[] squad, TransferBudget budget)
        {
            // A null offer list selects the contract view. An empty offer list is a valid market
            // search with no results.
            int count = offers?.Length ?? squad.Length;
            var grid = new TransferGridLayout(area, count);
            transferScroll = GUI.BeginScrollView(area, transferScroll, grid.Content);

            // A full market can have hundreds of players. Only build the text
            // and portraits for cards intersecting the viewport.
            Color32 kit = default;
            if (offers == null)
                kit = CareerKitSystem.GetPrimary(save.managedClubId,
                    CareerKitSystem.GetActiveMatchSlot(save.managedClubId), Color.white);
            int first = grid.FirstVisible(transferScroll.y);
            int end = Mathf.Min(count, grid.EndVisible(transferScroll.y + area.height));
            for (int i = first; i < end; i++)
            {
                if (offers == null)
                    DrawContractCard(grid.Item(i), grid.Compact, squad[i], kit);
                else
                    DrawOfferCard(grid.Item(i), grid.Compact, offers[i], budget.Allows(offers[i]));
            }
            GUI.EndScrollView();
        }

        private void DrawContractCard(Rect rect, bool compact, WorldPlayer player, Color32 kit)
        {
            string contract = player.Age == CareerAgeSystem.RetirementAge - 1
                ? "FINAL SEASON" : $"CONTRACT S{CareerTransferSystem.ContractExpiry(save, player.Id)}";
            string value = CareerTransferSystem.FormatMoney(CareerTransferSystem.MarketValue(player));
            if (DrawTransferCard(rect, compact, player, kit, contract, value, player.Id == selectedTransferPlayerId))
            {
                selectedTransferPlayerId = player.Id;
                transferNotice = $"{player.Name}   •   {CareerTransferSystem.Wage(player):N0}/wk";
            }
        }

        private void DrawOfferCard(Rect rect, bool compact, TransferTarget target, bool available)
        {
            var club = WorldDatabase.GetClub(target.ClubId);
            Color32 kit = club == null ? new Color32(0x3F, 0x57, 0x6B, 0xFF) : ToColor32(club.PrimaryColor);
            int premium = CareerTransferSystem.ClubPremium(save, club);
            string source = club?.ShortName ?? "FREE";
            string detail = $"{source}  •  {CareerTransferSystem.FormatMoney(target.Wage)}/wk";
            string price = target.Price == 0 ? "FREE AGENT" : CareerTransferSystem.FormatMoney(target.Price);
            if (premium > 0)
                price += $" (+{premium}%)";

            // A dim card still accepts taps. ReviewTransfer runs the signing rules and can explain
            // which budget or squad limit blocked the deal.
            var previous = GUI.color;
            if (!available)
                GUI.color = new Color(1f, 1f, 1f, DisabledRowAlpha);
            bool clicked = DrawTransferCard(rect, compact, target.Player, kit, detail, price, false);
            GUI.color = previous;
            if (clicked)
                ReviewTransfer(TransferAction.Sign, target.Player);
        }

        private bool DrawTransferCard(Rect rect, bool compact, WorldPlayer player, Color32 kit,
            string detail, string price, bool selected)
        {
            var card = new TransferCardLayout(rect, compact);
            GUI.Box(rect, GUIContent.none, selected ? heroCardStyle : cardStyle);
            var previous = GUI.color;
            GUI.color = new Color(kit.r / 255f, kit.g / 255f, kit.b / 255f, previous.a);
            GUI.DrawTexture(card.Portrait, HubTheme.RoundedShape(10));
            GUI.color = previous;
            var face = card.Portrait;
            DrawPortrait(new Rect(face.x + 2f, face.y + 2f, face.width - 4f, face.height - 4f), player);
            FittedLabel(card.Rating, player.Overall.ToString(), transferOvrStyle);
            FittedLabel(card.Position, $"{PositionLabel(player.Position)}  •  {player.Age}", cardCaptionStyle);
            FittedLabel(card.Name, player.Name, transferNameStyle);
            FittedLabel(card.Detail, detail, cardCaptionStyle);
            FittedLabel(card.Price, price, statValueStyle);
            return GUI.Button(rect, GUIContent.none, hitboxStyle);
        }
    }
}
