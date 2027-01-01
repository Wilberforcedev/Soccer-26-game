using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private AcademyProspect[] academy;
        private int prospectIndex;
        private bool confirmPromotion;
        private string academyError;

        private void OpenAcademy()
        {
            academy = CareerAcademySystem.Intake(save);
            prospectIndex = 0;
            confirmPromotion = false;
            academyError = null;
        }

        private void BackFromAcademy()
        {
            if (confirmPromotion)
                confirmPromotion = false;
            else
                academy = null;
        }

        private void SelectProspect(int index)
        {
            // The current intake shrinks after each promotion. Wrap over the remaining prospects
            // rather than the original four slots.
            prospectIndex = (index + academy.Length) % academy.Length;
            academyError = null;
        }

        private void DrawAcademy(Rect panel)
        {
            int count = CareerTransferSystem.GetSquad(save, save.managedClubId).Length;
            int room = CareerTransferSystem.WageBudget(CareerLeagueSystem.GetManagedClub(save))
                - CareerTransferSystem.WageBill(save);
            string summary = $"S{save.season}  •  SQUAD {count}/{CareerTransferSystem.MaxSquadSize}  •  WAGES LEFT {room:N0}/wk";
            float top = DrawHeader(panel, confirmPromotion ? "PROMOTE PLAYER?" : "YOUTH ACADEMY", summary,
                true, BackFromAcademy);
            if (academy == null)
                return;
            if (academy.Length == 0)
            {
                float inset = HubLayout.Inset(panel);
                var area = new Rect(panel.x + inset, top, panel.width - inset * 2f, panel.yMax - top);
                FittedLabel(area, "All four players have graduated.\nA new intake arrives next season.", noticeStyle);
                return;
            }

            var view = new AcademyLayout(panel, confirmPromotion);
            int font = Mathf.Clamp(Mathf.FloorToInt(view.Details.width * .038f), 10, 17);
            if (confirmPromotion)
            {
                if (FittedButton(view.Cancel, "CANCEL", buttonStyle))
                {
                    BackFromAcademy();
                    return;
                }
            }
            else if (view.ShowList)
                DrawProspectList(view, font);
            else
            {
                if (GUI.Button(view.Previous, "‹", backStyle))
                    SelectProspect(prospectIndex - 1);
                FittedLabel(view.Page, $"{prospectIndex + 1}/{academy.Length}", noticeStyle);
                if (GUI.Button(view.Next, "›", backStyle))
                    SelectProspect(prospectIndex + 1);
            }

            var choice = academy[prospectIndex];
            var player = choice.Player;
            DrawProspect(view, choice, font);
            string block = CareerAcademySystem.PromotionBlock(save, player);
            string hint = academyError ?? block ?? (confirmPromotion
                ? "Use one squad place for this player?" : "Unpromoted players leave at season end.");
            HubLabel(view.Hint, hint, font, block != null || academyError != null
                ? HubTheme.WarningColor : HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && block == null;
            string action = confirmPromotion ? "CONFIRM" : view.Promote.width < 190f ? "PROMOTE" : "PROMOTE TO FIRST TEAM";
            bool promote = FittedButton(view.Promote, action, primaryButtonStyle);
            GUI.enabled = enabled;
            if (!promote)
                return;
            if (!confirmPromotion)
            {
                confirmPromotion = true;
                academyError = null;
                return;
            }

            confirmPromotion = false;
            if (!CareerAcademySystem.PromoteAndSave(save, player.Id, CareerSaveSystem.Save, out var message))
            {
                academyError = message;
                return;
            }
            academy = null;
            // Promotion changes both squad capacity and the wage bill. Discard old offers and open the
            // newly registered player using the saved ID.
            marketCache = scoutCache = null;
            selectedPlayer = FindSquadPlayer(CareerTransferSystem.GetSquad(save, save.managedClubId), player.Id);
            showSquadManagement = false;
            showPlayerDetails = true;
            trainingFocusPlayerId = string.Empty;
            notice = message;
        }

        private void DrawProspectList(AcademyLayout view, int font)
        {
            for (int i = 0; i < academy.Length; i++)
            {
                var row = view.Row(i);
                var prospect = academy[i];
                bool selected = i == prospectIndex;
                GUI.Box(row, GUIContent.none, selected ? selectedRowStyle : rowStyle);
                float badge = row.width * .2f;
                HubLabel(new Rect(row.x, row.y, badge, row.height), PositionLabel(prospect.Player.Position),
                    font, selected ? HubTheme.GoldTextColor : HubTheme.AccentTextColor, TextAnchor.MiddleCenter);
                var line = new Rect(row.x + badge, row.y, row.width - badge - view.Gap, row.height * .5f);
                HubLabel(line, prospect.Player.Name, font * 1.06f, HubTheme.TextColor);
                line.y += line.height;
                HubLabel(line, $"AGE {prospect.Player.Age}   OVR {prospect.Player.Overall}   POT {prospect.Potential}",
                    font - 1, selected ? HubTheme.AccentTextColor : HubTheme.SecondaryTextColor);
                if (GUI.Button(row, GUIContent.none, hitboxStyle) && !selected)
                    SelectProspect(i);
            }
        }

        private void DrawProspect(AcademyLayout view, AcademyProspect prospect, int font)
        {
            var player = prospect.Player;
            GUI.Box(view.Details, GUIContent.none, cardStyle);
            var head = view.Identity;
            float size = Mathf.Min(head.width * .23f, head.height - view.Gap);
            DrawPortrait(new Rect(head.x, head.center.y - size * .5f, size, size), player);
            float offset = size + view.Gap * 2f;
            var line = new Rect(head.x + offset, head.y, head.width - offset, head.height * .36f);
            HubLabel(line, player.Name, font * 1.27f, HubTheme.TextColor);
            line.y += line.height;
            line.height = head.height * .29f;
            string foot = player.LeftFooted ? "LEFT" : "RIGHT";
            HubLabel(line, $"{PositionLabel(player.Position)}  •  AGE {player.Age}  •  {player.HeightCm} CM  •  {foot} FOOT",
                font - 1, HubTheme.SecondaryTextColor);
            line.y += line.height;
            HubLabel(line, $"OVERALL {player.Overall}    POTENTIAL {prospect.Potential}", font, HubTheme.GoldTextColor);

            DrawAcademyStat(view.Attribute(0), "PACE", player.Pace, font);
            DrawAcademyStat(view.Attribute(1), "SHOOTING", player.Shooting, font);
            DrawAcademyStat(view.Attribute(2), "PASSING", player.Passing, font);
            DrawAcademyStat(view.Attribute(3), "DEFENDING", player.Defending, font);
            DrawAcademyStat(view.Attribute(4), "PHYSICAL", player.Physical, font);
            DrawAcademyStat(view.Attribute(5), "DRIBBLING", player.Dribbling, font);
            HubLabel(view.Terms,
                $"{CareerTransferSystem.Wage(player):N0}/WEEK   •   {CareerTransferSystem.ContractYears} YEARS   •   NO FEE",
                font, HubTheme.PositiveColor, TextAnchor.MiddleCenter);
        }

        private void DrawAcademyStat(Rect area, string label, int rating, int font)
        {
            float bar = Mathf.Clamp(area.height * .14f, 3f, 6f);
            float number = Mathf.Min(area.width * .24f, 28f);
            var text = new Rect(area.x, area.y, area.width - number, area.height - bar);
            HubLabel(text, label, font - 1, HubTheme.SecondaryTextColor);
            HubLabel(new Rect(text.xMax, text.y, number, text.height), rating.ToString(),
                font, HubTheme.TextColor, TextAnchor.MiddleRight);
            HubTheme.Bar(new Rect(area.x, area.yMax - bar, area.width, bar), rating / 99f, HubTheme.AccentColor);
        }
    }
}
