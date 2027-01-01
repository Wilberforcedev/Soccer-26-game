using System;
using FC2026.Gameplay;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawPlayerDetails(Rect panel)
        {
            if (selectedPlayer == null)
            {
                ClosePlayerDetails();
                return;
            }

            var development = CareerDevelopmentSystem.Find(save, selectedPlayer.Id);
            // Reset the controls on a change of player ID. A successful training session replaces the
            // player object while keeping the same selection.
            if (trainingFocusPlayerId != selectedPlayer.Id)
            {
                selectedTrainingLoad = CareerTrainingLoad.Normal;
                selectedTrainingFocus = development == null ? CareerTrainingFocus.Passing
                    : (CareerTrainingFocus)development.focus;
                trainingFocusPlayerId = selectedPlayer.Id;
                playerStatsScroll = Vector2.zero;
                trainingNotice = string.Empty;
            }

            var nominated = string.IsNullOrEmpty(save.nextStarterId) ? null :
                FindSquadPlayer(CareerTransferSystem.GetSquad(save, save.managedClubId), save.nextStarterId);
            var badges = PlayerBadges(selectedPlayer);
            var view = new PlayerProfileLayout(panel, nominated != null, badges.Length);
            string starter = null;
            if (nominated != null)
                starter = view.CompactStarter ? $"Next #{nominated.ShirtNumber} {ShortPlayerName(nominated.Name)}"
                    : $"Next  •  #{nominated.ShirtNumber}  {nominated.Name}";
            DrawHeader(panel, "PLAYER PROFILE", starter, true, ClosePlayerDetails, view.PickReserve);
            if (!showPlayerDetails)
                return;

            bool picked = nominated?.Id == selectedPlayer.Id;
            string pickLabel = picked ? "UNDO START" : nominated != null ? "REPLACE PICK" : "START NEXT";
            if (view.Pick.width < 118f)
                pickLabel = pickLabel.Replace(' ', '\n');
            if (FittedButton(view.Pick, pickLabel, picked ? accentButtonStyle : buttonStyle))
            {
                bool saved = CareerLineup.SetNextStarter(save, picked ? string.Empty : selectedPlayer.Id,
                    CareerSaveSystem.Save, out notice);
                trainingNotice = saved ? notice : "Lineup save failed. Try again.";
            }

            playerStatsScroll = GUI.BeginScrollView(view.Viewport, playerStatsScroll, view.Content);
            DrawPlayerIdentity(view);
            DrawPlayStyleBadges(view, badges);
            DrawPlayerAttributes(view);
            GUI.EndScrollView();

            DrawPlayerTraining(view, development);
        }

        private void ClosePlayerDetails()
        {
            showPlayerDetails = false;
            showSquadManagement = true;
        }

        private void DrawPlayerIdentity(PlayerProfileLayout view)
        {
            var player = selectedPlayer;
            var club = WorldDatabase.GetClub(player.ClubId) ?? CareerLeagueSystem.GetManagedClub(save);
            GUI.Box(view.Identity, GUIContent.none, heroCardStyle);
            FittedLabel(view.Rating, $"{player.Overall}\nOVR", ovrStyle);
            DrawPortrait(view.Portrait, player);
            if (club != null)
                HubTheme.Crest(view.Crest, ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor),
                    club.ShortName, HubTheme.ResponsiveFontSize(66f, 8, 13));

            FittedLabel(view.Name, player.Name, cardValueStyle);
            FittedLabel(view.Club, $"{PositionLabel(player.Position)}  •  {club?.Name ?? "Free agent"}", cardCaptionStyle);
            string foot = player.LeftFooted ? "LEFT" : "RIGHT";
            FittedLabel(view.Bio, $"#{player.ShirtNumber}  •  AGE {player.Age}  •  {player.HeightCm} CM  •  {foot} FOOT",
                cardCaptionStyle);
        }

        private static string[] PlayerBadges(WorldPlayer player)
        {
            var styles = PlayerPlayStyles.FromRatings(
                player.HeightCm / 180f,
                Mathf.Clamp01(player.Shooting / 100f),
                Mathf.Clamp01(player.Passing / 100f),
                Mathf.Clamp01(player.Defending / 100f),
                Mathf.Clamp01(player.Physical / 100f),
                Mathf.Clamp01(player.Agility / 100f),
                Mathf.Clamp01(player.Dribbling / 100f),
                Mathf.Clamp01(player.Pace / 100f));
            return styles.ToDisplayNames().Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
        }

        private void DrawPlayStyleBadges(PlayerProfileLayout view, string[] names)
        {
            FittedLabel(view.BadgeTitle, "SIGNATURE PLAYSTYLES", cardTitleStyle);
            if (names.Length == 0)
            {
                FittedLabel(view.Badge(0), "No signature style earned yet", cardCaptionStyle);
                return;
            }

            for (int i = 0; i < names.Length; i++)
            {
                var badge = view.Badge(i);
                GUI.Box(badge, GUIContent.none, pitchCardStyle);
                FittedLabel(new Rect(badge.x + 6f, badge.y, badge.width - 12f, badge.height),
                    names[i], cardCaptionStyle);
            }
        }

        private void DrawPlayerAttributes(PlayerProfileLayout view)
        {
            var stats = new[]
            {
                ("PACE", selectedPlayer.Pace),
                ("SHOOTING", selectedPlayer.Shooting),
                ("PASSING", selectedPlayer.Passing),
                ("DEFENDING", selectedPlayer.Defending),
                ("PHYSICAL", selectedPlayer.Physical),
                ("DRIBBLING", selectedPlayer.Dribbling)
            };
            for (int i = 0; i < stats.Length; i++)
            {
                var rect = view.Stat(i);
                GUI.Box(rect, GUIContent.none, i == (int)selectedTrainingFocus ? heroCardStyle : cardStyle);
                var bar = new Rect(rect.x + 6f, rect.yMax - 10f, rect.width - 12f, 5f);
                var value = new Rect(bar.xMax - 26f, rect.y, 26f, rect.height - 12f);
                FittedLabel(new Rect(bar.x, rect.y, value.x - bar.x, value.height), stats[i].Item1, cardTitleStyle);
                FittedLabel(value, stats[i].Item2.ToString(), statValueStyle);
                HubTheme.Bar(bar, stats[i].Item2 / 99f, HubTheme.AccentColor);
            }
        }

        private void DrawPlayerTraining(PlayerProfileLayout view, CareerPlayerDevelopment development)
        {
            var session = CareerDevelopmentSystem.Preview(save, selectedPlayer, development,
                selectedTrainingFocus, selectedTrainingLoad);
            int points = session.Points;
            // The progress bar belongs to the saved focus until training succeeds. A new focus in the
            // selector is still a preview.
            var progressFocus = points > 0 ? (CareerTrainingFocus)development.focus : selectedTrainingFocus;
            bool changingFocus = progressFocus != selectedTrainingFocus;
            int target = CareerDevelopmentSystem.PointsPerAttributeGain;
            string fitness = session.Eligible ? $"{session.Fitness}% → {session.ResultFitness}%" : $"{session.Fitness}%";
            string progress = $"{progressFocus.ToString().ToUpperInvariant()} {points}/{target}";
            string preview = view.Progress.height > 30f
                ? $"POT {session.Result.potential}  •  FIT {fitness}\n{progress}"
                : $"POT {session.Result.potential}  •  {progress}  •  FIT {fitness}";
            FittedLabel(view.Progress, preview, cardTitleStyle);
            HubTheme.Bar(view.ProgressBar, (float)points / target,
                changingFocus ? HubTheme.WarningColor : HubTheme.AccentColor);
            FittedLabel(view.Hint, TrainingHint(session, progressFocus, view.Hint.width), cardCaptionStyle);

            string separator = view.Action(0).width < 158f ? "\n" : "  ";
            string load = selectedTrainingLoad.ToString().ToUpperInvariant();
            if (FittedButton(view.Action(0), "LOAD" + separator + load, buttonStyle))
            {
                selectedTrainingLoad = NextLoad(selectedTrainingLoad);
                trainingNotice = string.Empty;
            }

            string focus = selectedTrainingFocus.ToString();
            if (view.Action(1).width >= 100f)
                focus = focus.ToUpperInvariant();
            if (FittedButton(view.Action(1), "FOCUS" + separator + focus, buttonStyle))
            {
                selectedTrainingFocus = selectedTrainingFocus == CareerTrainingFocus.Dribbling
                    ? CareerTrainingFocus.Pace : selectedTrainingFocus + 1;
                trainingNotice = string.Empty;
            }

            bool trained = development != null && development.lastTrainedSeason == save.season &&
                development.lastTrainedMatchweek == save.matchweek;
            string action = trained ? "TRAINED" : !session.Eligible ? "BLOCKED" :
                changingFocus ? "SWITCH" + separator + "& TRAIN" : "TRAIN" + separator + "PLAYER";
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && session.Eligible;
            bool train = FittedButton(view.Action(2), action, primaryButtonStyle);
            GUI.enabled = enabled;
            if (train)
            {
                string id = selectedPlayer.Id;
                bool saved = CareerDevelopmentSystem.TrainAndSave(save, id, selectedTrainingFocus,
                    CareerSaveSystem.Save, out notice, selectedTrainingLoad);
                trainingNotice = saved ? notice : "Training save failed. Try again.";
                // Training invalidates the squad cache. Read back the new copy so updated attributes
                // appear without reopening the profile.
                if (saved)
                    selectedPlayer = FindSquadPlayer(CareerTransferSystem.GetSquad(save, save.managedClubId), id);
            }
        }

        private string TrainingHint(CareerTrainingSession session, CareerTrainingFocus progressFocus, float width)
        {
            int reward = CareerFitnessSystem.TrainingPoints(save, selectedTrainingLoad);
            // A lineup change or failed save must not hide the cost of switching focus.
            if (session.Eligible && progressFocus != selectedTrainingFocus)
            {
                string warning = $"+{reward} {selectedTrainingFocus} replaces {session.Points} {progressFocus} points.";
                if (string.IsNullOrEmpty(trainingNotice))
                    return warning;
                return trainingNotice + (width < 400f ? "\n" : "  •  ") + warning;
            }

            string hint = trainingNotice;
            if (string.IsNullOrEmpty(hint))
            {
                if (selectedPlayer.Age == CareerAgeSystem.RetirementAge - 1)
                    hint = "Final season. A 19-year-old in this position will replace this player.";
                else if (selectedPlayer.Age > 29)
                    hint = $"Training ends at 29. Pace and agility decline after age {CareerAgeSystem.DeclineAfter(selectedPlayer.Position)}.";
                else if (!session.Eligible)
                    hint = session.Block;
                else
                {
                    string gain = session.OverallGain ? "  •  +1 skill and +1 OVR" : session.AttributeGain ? "  •  +1 skill" : "";
                    hint = $"+{reward} points{gain}  •  Tap Load to change intensity.";
                }
            }

            if (width >= 400f || hint.Length < 36)
                return hint;
            int split = hint.LastIndexOf(' ', hint.Length / 2);
            return split <= 0 ? hint : hint.Substring(0, split) + "\n" + hint.Substring(split + 1);
        }
    }
}
