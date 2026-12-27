using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private AcademyProspect[] academy;
        private int prospectIndex;
        private bool confirmPromotion;
        private string academyError;
        private GUIStyle academyText;

        private void OpenAcademy()
        {
            academy = CareerAcademySystem.Intake(save);
            prospectIndex = 0;
            confirmPromotion = false;
            academyError = null;
        }

        private void DrawAcademy()
        {
            var panel = HubTheme.CenteredPanel(940f, 550f, 10f);
            var view = new AcademyLayout(panel);
            GUI.Box(panel, GUIContent.none, panelStyle);
            int font = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(view.List.width * .056f,
                view.Row(0).height * .26f)), 10, 17);
            int count = CareerTransferSystem.GetSquad(save, save.managedClubId).Length;
            int room = CareerTransferSystem.WageBudget(CareerLeagueSystem.GetManagedClub(save))
                - CareerTransferSystem.WageBill(save);
            var header = view.Header;
            AcademyLabel(new Rect(header.x, header.y, view.List.width, header.height),
                "YOUTH ACADEMY", font * 1.45f, HubTheme.TextColor);
            AcademyLabel(new Rect(view.Details.x, header.y, view.Details.width, header.height),
                $"S{save.season}   •   SQUAD {count}/{CareerTransferSystem.MaxSquadSize}   •   WAGE ROOM {room:N0}/WK",
                font, room < 0 ? HubTheme.DangerTextColor : HubTheme.AccentTextColor, TextAnchor.MiddleRight);

            if (GUI.Button(view.Back, confirmPromotion ? "CANCEL" : "BACK TO SQUAD", buttonStyle))
            {
                if (confirmPromotion) confirmPromotion = false;
                else academy = null;
                return;
            }
            if (academy.Length == 0)
            {
                AcademyLabel(new Rect(header.x, view.List.y, header.width, view.List.height),
                    "All four players have graduated. A new intake arrives next season.",
                    font, HubTheme.TextColor, TextAnchor.MiddleCenter);
                return;
            }

            for (int i = 0; i < academy.Length; i++)
            {
                var row = view.Row(i);
                var prospect = academy[i];
                bool selected = i == prospectIndex;
                GUI.Box(row, GUIContent.none, selected ? selectedRowStyle : rowStyle);
                float badge = row.width * .2f;
                AcademyLabel(new Rect(row.x, row.y, badge, row.height), PositionLabel(prospect.Player.Position),
                    font, selected ? HubTheme.GoldTextColor : HubTheme.AccentTextColor, TextAnchor.MiddleCenter);
                var line = new Rect(row.x + badge, row.y, row.width - badge - view.Gap, row.height * .5f);
                AcademyLabel(line, prospect.Player.Name, font * 1.06f, HubTheme.TextColor);
                line.y += line.height * .9f;
                AcademyLabel(line, $"AGE {prospect.Player.Age}   OVR {prospect.Player.Overall}   POT {prospect.Potential}",
                    font - 1, selected ? HubTheme.AccentTextColor : HubTheme.SecondaryTextColor);
                if (GUI.Button(row, GUIContent.none, hitboxStyle) && !selected)
                {
                    prospectIndex = i;
                    confirmPromotion = false;
                    academyError = null;
                }
            }

            var choice = academy[prospectIndex];
            var player = choice.Player;
            DrawProspect(view, choice, font);
            string block = CareerAcademySystem.PromotionBlock(save, player);
            string hint = academyError ?? block ?? (confirmPromotion
                ? "Use one squad place for this player?" : "Unpromoted players leave at season end.");
            AcademyLabel(view.Hint, hint, font, block != null || academyError != null
                ? HubTheme.WarningColor : HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && block == null;
            bool promote = GUI.Button(view.Promote, confirmPromotion ? "CONFIRM PROMOTION" : "PROMOTE TO FIRST TEAM",
                primaryButtonStyle);
            GUI.enabled = enabled;
            if (!promote) return;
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
            marketCache = scoutCache = null;
            selectedPlayer = FindSquadPlayer(CareerTransferSystem.GetSquad(save, save.managedClubId), player.Id);
            showSquadManagement = false;
            showPlayerDetails = true;
            trainingFocusPlayerId = string.Empty;
            notice = message;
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
            AcademyLabel(line, player.Name, font * 1.27f, HubTheme.TextColor);
            line.y += line.height;
            line.height = head.height * .29f;
            AcademyLabel(line, $"{player.HeightCm} CM   •   {(player.LeftFooted ? "LEFT" : "RIGHT")} FOOT",
                font - 1, HubTheme.SecondaryTextColor);
            line.y += line.height;
            AcademyLabel(line, $"OVERALL {player.Overall}    POTENTIAL {prospect.Potential}", font, HubTheme.GoldTextColor);

            DrawAcademyStat(view.Attribute(0), "PACE", player.Pace, font);
            DrawAcademyStat(view.Attribute(1), "SHOOTING", player.Shooting, font);
            DrawAcademyStat(view.Attribute(2), "PASSING", player.Passing, font);
            DrawAcademyStat(view.Attribute(3), "DEFENDING", player.Defending, font);
            DrawAcademyStat(view.Attribute(4), "PHYSICAL", player.Physical, font);
            DrawAcademyStat(view.Attribute(5), "DRIBBLING", player.Dribbling, font);
            AcademyLabel(view.Terms,
                $"{CareerTransferSystem.Wage(player):N0}/WEEK   •   {CareerTransferSystem.ContractYears} YEARS   •   NO FEE",
                font, HubTheme.PositiveColor, TextAnchor.MiddleCenter);
        }

        private void DrawAcademyStat(Rect area, string label, int rating, int font)
        {
            float bar = Mathf.Clamp(area.height * .14f, 3f, 6f);
            var text = new Rect(area.x, area.y, area.width, area.height - bar);
            AcademyLabel(text, label, font - 1, HubTheme.SecondaryTextColor);
            AcademyLabel(text, rating.ToString(), font, HubTheme.TextColor, TextAnchor.MiddleRight);
            HubTheme.Bar(new Rect(area.x, area.yMax - bar, area.width, bar), rating / 99f, HubTheme.AccentColor);
        }

        private void AcademyLabel(Rect rect, string text, float size, Color32 color,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (academyText == null)
            {
                academyText = HubTheme.Label(14, color, anchor, true);
                academyText.padding = new RectOffset();
                academyText.clipping = TextClipping.Ellipsis;
            }
            academyText.fontSize = Mathf.RoundToInt(size);
            academyText.normal.textColor = color;
            academyText.alignment = anchor;
            GUI.Label(rect, text, academyText);
        }
    }
}
