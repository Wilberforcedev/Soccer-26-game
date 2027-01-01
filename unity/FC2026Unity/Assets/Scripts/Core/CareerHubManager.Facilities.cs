using System.Collections.Generic;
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
        private CareerTrainingLoad squadLoad;
        private readonly HashSet<string> restingPlayers = new();

        private void OpenFacilities()
        {
            showFacilities = true;
            pendingFacility = null;
            squadTraining = null;
            clubNotice = null;
            clubError = false;
        }

        private void BackFromFacilities()
        {
            if (squadTraining != null)
                squadTraining = null;
            else if (pendingFacility.HasValue)
                pendingFacility = null;
            else
                showFacilities = false;
        }

        private void DrawFacilities(Rect panel)
        {
            var view = new FacilityLayout(panel);
            if (squadTraining != null)
            {
                DrawSquadTraining(panel, view);
                return;
            }

            DrawHeader(panel, "FACILITIES", $"Transfer budget   {save.transferBudget:N0}", true, BackFromFacilities);
            if (!showFacilities)
                return;
            DrawFacilityCard(view, 0, ClubFacility.TrainingGround);
            DrawFacilityCard(view, 1, ClubFacility.YouthAcademy);

            if (pendingFacility.HasValue)
            {
                var facility = pendingFacility.Value;
                int cost = Facilities.NextCost(facility, quotedLevel);
                string name = facility == ClubFacility.TrainingGround ? "Training ground" : "Youth academy";
                HubLabel(view.Status, $"{name} LV {quotedLevel + 1}   •   Balance {save.transferBudget - cost:N0}",
                    view.Font, HubTheme.GoldTextColor, TextAnchor.MiddleCenter);
                if (FittedButton(view.Action(0, 2), "CANCEL", buttonStyle))
                    pendingFacility = null;
                if (FittedButton(view.Action(1, 2), $"CONFIRM   {cost:N0}", primaryButtonStyle))
                {
                    clubError = !Facilities.UpgradeAndSave(save, facility, quotedLevel, CareerSaveSystem.Save, out clubNotice);
                    pendingFacility = null;
                }
                return;
            }

            ClubStatus(view, "Upgrades use the same budget as transfers.");
            if (FittedButton(view.Action(0, 2), "CLUB HONOURS", buttonStyle))
            {
                honoursScroll = Vector2.zero;
                showHonours = true;
            }
            if (FittedButton(view.Action(1, 2), "SQUAD TRAINING", primaryButtonStyle))
            {
                trainingPage = 0;
                restingPlayers.Clear();
                squadLoad = CareerTrainingLoad.Normal;
                RefreshTraining();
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
            string title = training ? "TRAINING GROUND" : "YOUTH ACADEMY";
            string metric = training ? $"{Facilities.TrainingPoints(save)} POINTS" : $"+{level} OVR    +{2 * level} POT";
            var accent = training ? HubTheme.AccentTextColor : HubTheme.GoldTextColor;
            float gap = view.Gap;
            float top = card.y + gap;
            float height = button.y - top - gap;
            Rect Line(float start, float size) => new Rect(button.x, top + height * start, button.width, height * size);
            bool compact = height < 92f;
            var heading = Line(0, compact ? .48f : .22f);
            float badge = Mathf.Min(heading.width * .28f, 80f);
            HubLabel(new Rect(heading.x, heading.y, heading.width - badge, heading.height),
                title, view.Font * 1.09f, accent);
            HubLabel(new Rect(heading.xMax - badge, heading.y, badge, heading.height),
                $"LV {level}/{Facilities.MaxLevel}", view.Font, HubTheme.TextColor, TextAnchor.MiddleRight);
            if (compact)
            {
                string detail = training ? " / SESSION" : $"  •  S{save.season + 1}";
                HubLabel(Line(.48f, .52f), metric + detail, view.Font, HubTheme.TextColor, TextAnchor.MiddleCenter);
            }
            else
            {
                var track = Line(.24f, .05f);
                float segment = (track.width - gap * (Facilities.MaxLevel - 1)) / Facilities.MaxLevel;
                for (int i = 0; i < Facilities.MaxLevel; i++)
                    HubTheme.Divider(new Rect(track.x + (segment + gap) * i, track.y, segment, track.height),
                        i < level ? accent : HubTheme.TableHeaderColor);

                string when = training ? "PER NORMAL SESSION" : $"SEASON {save.season + 1} INTAKE";
                HubLabel(Line(.32f, .3f), metric, view.Font * 1.6f, HubTheme.TextColor, TextAnchor.MiddleCenter);
                HubLabel(Line(.62f, .15f), when, view.Font - 1, HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);
                string effect = training
                    ? (complete ? "Surplus points carry over." : $"Next level earns {Facilities.TrainingPoints(save) + Facilities.PointsPerLevel} points.")
                    : (complete ? "Potential is capped at 99." : "Next level adds 1 OVR and up to 2 POT.");
                HubLabel(Line(.79f, .21f), effect, view.Font, accent, TextAnchor.MiddleCenter);
            }

            string action = complete ? "MAX LEVEL" : !affordable ? $"NEED {cost - save.transferBudget:N0} MORE"
                : selected ? $"LEVEL {level + 1} SELECTED" : $"UPGRADE   {cost:N0}";
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !complete && affordable && !pendingFacility.HasValue;
            if (FittedButton(button, action, buttonStyle))
            {
                // Remember the level behind the displayed price. UpgradeAndSave checks it again before
                // charging the shared transfer budget.
                quotedLevel = level;
                pendingFacility = facility;
                clubNotice = null;
                clubError = false;
            }
            GUI.enabled = enabled;
        }

        private static CareerTrainingLoad NextLoad(CareerTrainingLoad load) => load switch
        {
            CareerTrainingLoad.Light => CareerTrainingLoad.Normal,
            CareerTrainingLoad.Normal => CareerTrainingLoad.Intense,
            _ => CareerTrainingLoad.Light
        };

        private void RefreshTraining()
        {
            clubNotice = null;
            clubError = false;
            squadTraining = CareerDevelopmentSystem.TrainingPlan(save, squadLoad, restingPlayers);
        }

        private void DrawSquadTraining(Rect panel, FacilityLayout view)
        {
            string load = squadLoad.ToString().ToUpperInvariant();
            int points = CareerFitnessSystem.TrainingPoints(save, squadLoad);
            int cost = CareerFitnessSystem.TrainingCost(squadLoad);
            string title = panel.width < 370f ? "TRAINING" : "SQUAD TRAINING";
            string summary = $"WEEK {save.matchweek}  •  +{points} PTS  •  -{cost} FIT";
            DrawHeader(panel, title, summary, true, BackFromFacilities, view.LoadReserve);
            if (squadTraining == null)
                return;
            if (FittedButton(view.Load, load + "  ›", buttonStyle))
            {
                squadLoad = NextLoad(squadLoad);
                RefreshTraining();
            }
            int pages = Mathf.Max(1, (squadTraining.Length + view.Rows - 1) / view.Rows);
            // A resize changes the number of players per page. Clamp before deriving the first row so
            // the last page cannot become empty.
            trainingPage = Mathf.Clamp(trainingPage, 0, pages - 1);
            DrawSessionRow(view.Columns, null, view.Font);
            int first = trainingPage * view.Rows;
            for (int row = 0; row < view.Rows && first + row < squadTraining.Length; row++)
                DrawSessionRow(view.Row(row), squadTraining[first + row], view.Font);

            // Only the visible rows are drawn above. This count and the final training action cover
            // eligible players on every page.
            int available = squadTraining.Count(session => session.Eligible);
            ClubStatus(view, available > 0 || restingPlayers.Count > 0
                ? "Tap to rest a player. Train covers all pages."
                : "Try a lighter load or wait until next week.");
            if (trainingPage > 0 && FittedButton(view.Action(0, 4), "PREV", buttonStyle))
                trainingPage--;
            HubLabel(view.Action(1, 4), $"{trainingPage + 1} / {pages}", view.Font, HubTheme.TextColor,
                TextAnchor.MiddleCenter);
            if (trainingPage + 1 < pages && FittedButton(view.Action(2, 4), "NEXT", buttonStyle))
                trainingPage++;
            if (available == 0)
                HubLabel(view.Action(3, 4), "0 READY", view.Font, HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);
            else if (FittedButton(view.Action(3, 4), $"TRAIN {available}", primaryButtonStyle))
            {
                clubError = !CareerDevelopmentSystem.TrainSquadAndSave(save, CareerSaveSystem.Save, out clubNotice,
                    squadLoad, restingPlayers);
                if (!clubError)
                    squadTraining = CareerDevelopmentSystem.TrainingPlan(save, squadLoad, restingPlayers);
            }
        }

        private void DrawSessionRow(Rect row, CareerTrainingSession session, int font)
        {
            Rect Cell(float start, float width) => new Rect(row.x + row.width * start,
                row.y, row.width * width, row.height);
            if (row.width < 420f && session != null)
            {
                DrawCompactSession(row, session, font);
                return;
            }
            var name = Cell(.012f, .28f);
            var focus = Cell(.30f, .15f);
            var points = Cell(.46f, .13f);
            var fitness = Cell(.60f, .16f);
            var status = Cell(.77f, .225f);
            if (session == null)
            {
                if (row.width < 420f)
                {
                    HubLabel(Cell(0f, .5f), "PLAYER  /  FOCUS", font, HubTheme.SecondaryTextColor);
                    HubLabel(Cell(.5f, .5f), "POINTS  /  FITNESS", font,
                        HubTheme.SecondaryTextColor, TextAnchor.MiddleRight);
                    return;
                }
                HubLabel(name, "PLAYER", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(focus, "FOCUS", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(points, "POINTS", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(fitness, "FITNESS %", font - 1, HubTheme.SecondaryTextColor);
                HubLabel(status, "SESSION", font - 1, HubTheme.SecondaryTextColor);
                return;
            }
            var player = session.Player;
            GUI.Box(row, GUIContent.none, session.Resting ? heroCardStyle : rowStyle);
            float portrait = Mathf.Min(row.height - 6f, name.width * .2f);
            DrawPortrait(new Rect(name.x, name.center.y - portrait / 2f, portrait, portrait), player);
            name.xMin += portrait + 5f;
            HubLabel(name, player.Name, font, HubTheme.TextColor);
            HubLabel(focus, session.Focus.ToString(), font, HubTheme.TextColor);
            string progress = session.Eligible ? $"{session.Points} → {session.ResultPoints}" : session.Points.ToString();
            HubLabel(points, progress, font, HubTheme.TextColor);
            string stamina = session.Eligible ? $"{session.Fitness} → {session.ResultFitness}" : session.Fitness.ToString();
            HubLabel(fitness, stamina, font, session.ResultFitness < 85 ? HubTheme.WarningColor : HubTheme.TextColor);
            string result = session.Block ?? (session.OverallGain ? "+1 skill, +1 OVR" : session.AttributeGain ? "+1 skill" : "Ready");
            HubLabel(status, result, font, session.Resting ? HubTheme.GoldTextColor :
                !session.Eligible ? HubTheme.SecondaryTextColor :
                session.AttributeGain ? HubTheme.PositiveColor : HubTheme.AccentTextColor);

            ToggleRest(row, session);
        }

        private void DrawCompactSession(Rect row, CareerTrainingSession session, int font)
        {
            GUI.Box(row, GUIContent.none, session.Resting ? heroCardStyle : rowStyle);
            float half = row.height * .5f;
            float width = row.width * .56f;
            var player = new Rect(row.x + 4f, row.y, width - 4f, half);
            var preview = new Rect(player.xMax, row.y, row.width - width - 4f, half);
            HubLabel(player, session.Player.Name, font, HubTheme.TextColor);
            player.y += half;
            HubLabel(player, session.Focus.ToString(), font, HubTheme.SecondaryTextColor);
            string points = session.Eligible ? $"{session.Points} → {session.ResultPoints}" : session.Points.ToString();
            HubLabel(preview, points + " PTS", font, HubTheme.AccentTextColor, TextAnchor.MiddleRight);
            preview.y += half;
            string status = session.Block ?? $"{session.Fitness} → {session.ResultFitness}%";
            HubLabel(preview, status, font, session.Resting ? HubTheme.GoldTextColor : HubTheme.TextColor,
                TextAnchor.MiddleRight);
            ToggleRest(row, session);
        }

        private void ToggleRest(Rect row, CareerTrainingSession session)
        {
            if ((session.Eligible || session.Resting) && GUI.Button(row, GUIContent.none, hitboxStyle))
            {
                if (session.Resting)
                    restingPlayers.Remove(session.Player.Id);
                else
                    restingPlayers.Add(session.Player.Id);
                RefreshTraining();
            }
        }
    }
}
