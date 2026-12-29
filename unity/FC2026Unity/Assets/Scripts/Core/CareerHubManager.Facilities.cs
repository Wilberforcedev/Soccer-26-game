using System.Linq;
using UnityEngine;
using Facilities = FC2026.Core.CareerFacilitySystem;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private bool showFacilities;
        private ClubFacility? pendingFacility;
        private int quotedLevel;
        private string clubNotice;
        private bool clubError;
        private CareerTrainingSession[] squadTraining;
        private int trainingPage;
        private GUIStyle clubButton, clubPrimary;

        private void OpenFacilities()
        {
            showFacilities = true;
            pendingFacility = null;
            squadTraining = null;
            clubNotice = null;
            clubError = false;
        }

        private void DrawFacilities()
        {
            var panel = HubTheme.CenteredPanel(940f, 550f, 10f);
            var view = new FacilityLayout(panel);
            if (clubButton == null || clubButton.fontSize != view.Font)
            {
                clubButton = HubTheme.SecondaryButton(view.Font);
                clubPrimary = HubTheme.PrimaryButton(view.Font);
            }
            GUI.Box(panel, GUIContent.none, panelStyle);
            if (squadTraining != null)
            {
                DrawSquadTraining(view);
                return;
            }

            HubLabel(view.Title, "CLUB FACILITIES", view.Font * 1.45f, HubTheme.TextColor);
            HubLabel(view.Balance, $"TRANSFER BUDGET   {save.transferBudget:N0}", view.Font * 1.12f,
                HubTheme.GoldTextColor, TextAnchor.MiddleRight);
            DrawFacilityCard(view, 0, ClubFacility.TrainingGround);
            DrawFacilityCard(view, 1, ClubFacility.YouthAcademy);

            if (pendingFacility.HasValue)
            {
                var facility = pendingFacility.Value;
                int cost = Facilities.NextCost(facility, quotedLevel);
                string name = facility == ClubFacility.TrainingGround ? "Training ground" : "Youth academy";
                HubLabel(view.Status, $"{name} level {quotedLevel + 1}   •   Budget after purchase {save.transferBudget - cost:N0}",
                    view.Font, HubTheme.GoldTextColor, TextAnchor.MiddleCenter);
                if (GUI.Button(view.Action(0, 2), "CANCEL", clubButton))
                    pendingFacility = null;
                if (GUI.Button(view.Action(1, 2), $"CONFIRM   {cost:N0}", clubPrimary))
                {
                    clubError = !Facilities.UpgradeAndSave(save, facility, quotedLevel, CareerSaveSystem.Save, out clubNotice);
                    pendingFacility = null;
                }
                return;
            }

            ClubStatus(view, "Upgrades use the same budget as transfers.");
            if (GUI.Button(view.Action(0, 3), "BACK TO CAREER", clubButton))
                showFacilities = false;
            if (GUI.Button(view.Action(1, 3), "CLUB HONOURS", clubButton))
            {
                honoursScroll = Vector2.zero;
                showHonours = true;
            }
            if (GUI.Button(view.Action(2, 3), "SQUAD TRAINING", clubPrimary))
            {
                clubNotice = null;
                clubError = false;
                trainingPage = 0;
                squadTraining = CareerDevelopmentSystem.TrainingPlan(save);
            }
        }

        private void ClubStatus(FacilityLayout view, string hint)
        {
            HubLabel(view.Status, clubNotice ?? hint, view.Font, clubError ? HubTheme.WarningColor :
                clubNotice == null ? HubTheme.SecondaryTextColor : HubTheme.PositiveColor, TextAnchor.MiddleCenter);
        }

        private void DrawFacilityCard(FacilityLayout view, int index, ClubFacility facility)
        {
            bool training = facility == ClubFacility.TrainingGround;
            int level = Facilities.Level(save, facility);
            int cost = Facilities.NextCost(facility, level);
            bool complete = level == Facilities.MaxLevel;
            bool affordable = cost <= save.transferBudget;
            bool selected = pendingFacility == facility;
            var card = view.Card(index);
            GUI.Box(card, GUIContent.none, selected ? heroCardStyle : cardStyle);
            var button = view.Upgrade(index);
            float gap = view.Gap;
            float top = card.y + gap;
            float height = button.y - top - gap;
            Rect Line(float start, float size) => new Rect(button.x, top + height * start, button.width, height * size);
            var accent = training ? HubTheme.AccentTextColor : HubTheme.GoldTextColor;

            HubLabel(Line(0, .22f), training ? "TRAINING GROUND" : "YOUTH ACADEMY", view.Font * 1.09f, accent);
            HubLabel(Line(0, .22f), $"LV {level}/{Facilities.MaxLevel}", view.Font, HubTheme.TextColor, TextAnchor.MiddleRight);
            var track = Line(.24f, .05f);
            float segment = (track.width - gap * (Facilities.MaxLevel - 1)) / Facilities.MaxLevel;
            for (int i = 0; i < Facilities.MaxLevel; i++)
                HubTheme.Divider(new Rect(track.x + (segment + gap) * i, track.y, segment, track.height),
                    i < level ? accent : HubTheme.TableHeaderColor);

            string metric = training ? $"{Facilities.TrainingPoints(save)} POINTS" : $"+{level} OVR    +{2 * level} POT";
            string when = training ? "PER WEEKLY SESSION" : $"SEASON {save.season + 1} INTAKE";
            HubLabel(Line(.32f, .3f), metric, view.Font * 1.6f, HubTheme.TextColor, TextAnchor.MiddleCenter);
            HubLabel(Line(.62f, .15f), when, view.Font - 1, HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);
            string effect = training
                ? (complete ? "Surplus points carry over." : $"Next level earns {Facilities.TrainingPoints(save) + Facilities.PointsPerLevel} points.")
                : (complete ? "Potential is capped at 99." : "Next level adds 1 OVR and up to 2 POT.");
            HubLabel(Line(.79f, .21f), effect, view.Font, accent, TextAnchor.MiddleCenter);

            string action = complete ? "MAX LEVEL" : !affordable ? $"NEED {cost - save.transferBudget:N0} MORE"
                : selected ? $"LEVEL {level + 1} SELECTED" : $"UPGRADE   {cost:N0}";
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !complete && affordable && !pendingFacility.HasValue;
            if (GUI.Button(button, action, clubButton))
            {
                quotedLevel = level;
                pendingFacility = facility;
                clubNotice = null;
                clubError = false;
            }
            GUI.enabled = enabled;
        }

        private void DrawSquadTraining(FacilityLayout view)
        {
            int available = squadTraining.Count(session => session.Eligible);
            HubLabel(view.Title, "SQUAD TRAINING", view.Font * 1.45f, HubTheme.TextColor);
            HubLabel(view.Balance, $"WEEK {save.matchweek}   •   {Facilities.TrainingPoints(save)} POINTS PER PLAYER",
                view.Font, HubTheme.AccentTextColor, TextAnchor.MiddleRight);
            int pages = Mathf.Max(1, (squadTraining.Length + view.Rows - 1) / view.Rows);
            trainingPage = Mathf.Clamp(trainingPage, 0, pages - 1);
            DrawSessionRow(view.Columns, null, view.Font);
            int first = trainingPage * view.Rows;
            for (int row = 0; row < view.Rows && first + row < squadTraining.Length; row++)
                DrawSessionRow(view.Row(row), squadTraining[first + row], view.Font);

            ClubStatus(view, available > 0
                ? "Train all eligible players across all pages using their saved focus."
                : "No players are available to train this week.");
            if (GUI.Button(view.Action(0, 5), "BACK", clubButton))
            {
                squadTraining = null;
                return;
            }
            if (trainingPage > 0 && GUI.Button(view.Action(1, 5), "PREV", clubButton)) trainingPage--;
            HubLabel(view.Action(2, 5), $"{trainingPage + 1} / {pages}", view.Font, HubTheme.TextColor,
                TextAnchor.MiddleCenter);
            if (trainingPage + 1 < pages && GUI.Button(view.Action(3, 5), "NEXT", clubButton)) trainingPage++;
            if (available == 0)
                HubLabel(view.Action(4, 5), "0 READY", view.Font, HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);
            else if (GUI.Button(view.Action(4, 5), $"TRAIN {available}", clubPrimary))
            {
                clubError = !CareerDevelopmentSystem.TrainSquadAndSave(save, CareerSaveSystem.Save, out clubNotice);
                if (!clubError)
                    squadTraining = CareerDevelopmentSystem.TrainingPlan(save);
            }
        }

        private void DrawSessionRow(Rect row, CareerTrainingSession session, int font)
        {
            Rect Cell(float start, float width) => new Rect(row.x + row.width * start,
                row.y, row.width * width, row.height);
            if (session == null)
            {
                HubLabel(Cell(.02f, .31f), "PLAYER", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(Cell(.35f, .18f), "FOCUS", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(Cell(.53f, .2f), "POINTS / 100", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(Cell(.73f, .25f), "SESSION", font - 1, HubTheme.SecondaryTextColor);
                return;
            }
            GUI.Box(row, GUIContent.none, rowStyle);
            var player = session.Player;
            var label = Cell(.015f, .325f);
            float portrait = Mathf.Min(row.height - 6f, label.width * .2f);
            DrawPortrait(new Rect(label.x, label.center.y - portrait / 2f, portrait, portrait), player);
            label.xMin += portrait + 5f;
            HubLabel(label, player.Name, font, HubTheme.TextColor);
            HubLabel(Cell(.35f, .18f), session.Focus.ToString(), font, HubTheme.TextColor);
            string progress = session.Eligible ? $"{session.Points} → {session.ResultPoints}" : session.Points.ToString();
            HubLabel(Cell(.53f, .2f), progress, font, HubTheme.TextColor);
            string result = session.Block ?? (session.OverallGain ? "+1 skill, +1 OVR" : session.AttributeGain ? "+1 skill" : "Ready");
            HubLabel(Cell(.73f, .25f), result, font, !session.Eligible ? HubTheme.SecondaryTextColor
                : session.AttributeGain ? HubTheme.PositiveColor : HubTheme.AccentTextColor);
        }
    }
}
