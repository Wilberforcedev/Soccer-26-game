using System;
using FC2026.World;
using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawPlayerDetails(Rect panel)
        {
            var x = panel.x + 24f;
            var width = panel.width - 48f;
            if (selectedPlayer == null)
            {
                showPlayerDetails = false;
                showSquadManagement = true;
                return;
            }
            var selectedPlayerId = selectedPlayer.Id;
            var development = CareerDevelopmentSystem.Find(save, selectedPlayerId);
            if (trainingFocusPlayerId != selectedPlayer.Id)
            {
                selectedTrainingLoad = CareerTrainingLoad.Normal;
                selectedTrainingFocus = development == null ? CareerTrainingFocus.Passing
                    : (CareerTrainingFocus)development.focus;
                trainingFocusPlayerId = selectedPlayer.Id;
                playerStatsScroll = Vector2.zero;
                trainingNotice = string.Empty;
            }

            var nominated = !string.IsNullOrEmpty(save.nextStarterId)
                ? FindSquadPlayer(CareerTransferSystem.GetSquad(save, save.managedClubId), save.nextStarterId)
                : null;
            bool picked = nominated?.Id == selectedPlayerId;
            float pickWidth = Mathf.Clamp(width * .31f, 148f, 210f);
            var contentTop = DrawHeader(panel, "PLAYER PROFILE",
                nominated == null ? null : $"Next start  •  #{nominated.ShirtNumber}  {nominated.Name}", true, () =>
            {
                showPlayerDetails = false;
                showSquadManagement = true;
            }, pickWidth + 6f);
            string pickLabel = picked ? "UNDO START" : nominated != null ? "REPLACE PICK" : "START NEXT";
            var pick = new Rect(panel.xMax - 16f - pickWidth, panel.y + 12f, pickWidth,
                Mathf.Clamp(panel.height * .075f, 34f, 46f));
            if (GUI.Button(pick, pickLabel, picked ? accentButtonStyle : buttonStyle))
            {
                CareerLineup.SetNextStarter(save, picked ? string.Empty : selectedPlayerId,
                    CareerSaveSystem.Save, out trainingNotice);
                notice = trainingNotice;
            }
            var playStyles = PlayerPlayStyles.FromRatings(
                selectedPlayer.HeightCm / 180f,
                Mathf.Clamp01(selectedPlayer.Shooting / 100f),
                Mathf.Clamp01(selectedPlayer.Passing / 100f),
                Mathf.Clamp01(selectedPlayer.Defending / 100f),
                Mathf.Clamp01(selectedPlayer.Physical / 100f),
                Mathf.Clamp01(selectedPlayer.Agility / 100f),
                Mathf.Clamp01(selectedPlayer.Dribbling / 100f),
                Mathf.Clamp01(selectedPlayer.Pace / 100f));
            var footerY = panel.yMax - 58f;
            var trainingY = footerY - 54f;
            if (panel.height >= 440f)
                contentTop += DrawPlayStyleBadges(x, contentTop, width, playStyles) + 8f;
            else
            {
                var names = playStyles.ToDisplayNames();
                GUI.Label(new Rect(x, contentTop, width, 20f),
                    names.Length > 0 ? names : "No signature style earned yet", cardCaptionStyle);
                contentTop += 24f;
            }
            // Keep the progress and actions fixed while the entire profile scrolls.
            // This prevents the portrait and metadata from obscuring the buttons.
            var viewport = new Rect(x, contentTop, width, Mathf.Max(1f, trainingY - contentTop - 5f));
            float rowHeight = Mathf.Clamp(panel.height * .075f, 36f, 50f);
            float profileHeight = Mathf.Max(viewport.height, 72f + 6f * rowHeight);
            float profileWidth = width - 18f;
            playerStatsScroll = GUI.BeginScrollView(viewport, playerStatsScroll,
                new Rect(0f, 0f, profileWidth, profileHeight));
            float leftWidth = Mathf.Clamp(profileWidth * .36f, 210f, 300f);
            DrawPlayerProfileCard(new Rect(0f, 0f, leftWidth, profileHeight));

            float rightX = leftWidth + 12f;
            float rightWidth = profileWidth - rightX;
            GUI.Label(new Rect(rightX, 2f, rightWidth, 32f),
                selectedPlayer.Name.ToUpperInvariant(), cardValueStyle);
            GUI.Label(new Rect(rightX, 34f, rightWidth, 22f),
                $"{PositionLabel(selectedPlayer.Position)}   •   #{selectedPlayer.ShirtNumber}   •   AGE {selectedPlayer.Age}   •   {selectedPlayer.HeightCm} CM   •   {(selectedPlayer.LeftFooted ? "LEFT" : "RIGHT")} FOOT",
                cardCaptionStyle);
            HubTheme.Divider(new Rect(rightX, 62f, rightWidth, 1f), HubTheme.TableHeaderColor);

            var stats = new[]
            {
                ("PACE", selectedPlayer.Pace),
                ("SHOOTING", selectedPlayer.Shooting),
                ("PASSING", selectedPlayer.Passing),
                ("DEFENDING", selectedPlayer.Defending),
                ("PHYSICAL", selectedPlayer.Physical),
                ("DRIBBLING", selectedPlayer.Dribbling)
            };
            for (var i = 0; i < stats.Length; i++)
            {
                var rect = new Rect(rightX, 72f + i * rowHeight, rightWidth, rowHeight - 6f);
                GUI.Box(rect, GUIContent.none, i == (int)selectedTrainingFocus ? heroCardStyle : cardStyle);
                GUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width * 0.6f, 20f), stats[i].Item1, cardTitleStyle);
                GUI.Label(new Rect(rect.xMax - 70f, rect.y + 2f, 58f, 24f), stats[i].Item2.ToString(), statValueStyle);
                var bar = new Rect(rect.x + 12f, rect.yMax - 16f, rect.width - 24f, 6f);
                HubTheme.Bar(bar, stats[i].Item2 / 99f, HubTheme.AccentColor);
            }
            GUI.EndScrollView();

            var session = CareerDevelopmentSystem.Preview(save, selectedPlayer, development,
                selectedTrainingFocus, selectedTrainingLoad);
            int points = session.Points;
            bool changingFocus = points > 0 && development.focus != (int)selectedTrainingFocus;
            var progressFocus = points > 0 ? (CareerTrainingFocus)development.focus : selectedTrainingFocus;
            int target = CareerDevelopmentSystem.PointsPerAttributeGain;
            int reward = CareerFitnessSystem.TrainingPoints(save, selectedTrainingLoad);
            string fitness = session.Eligible ? $"{session.Fitness}% → {session.ResultFitness}%" : $"{session.Fitness}%";
            string hint = session.Block;
            if (selectedPlayer.Age == CareerAgeSystem.RetirementAge - 1)
                hint = "Final season. A 19-year-old in this position will replace this player.";
            else if (selectedPlayer.Age > 29)
                hint = $"Training ends at 29. Pace and agility decline after age {CareerAgeSystem.DeclineAfter(selectedPlayer.Position)}.";
            else if (session.Eligible)
            {
                string gain = session.OverallGain ? "  •  +1 skill and +1 OVR" : session.AttributeGain ? "  •  +1 skill" : "";
                hint = changingFocus ? $"+{reward} in {selectedTrainingFocus} replaces {points} points in {progressFocus}."
                    : $"+{reward} points{gain}  •  Tap Load to change intensity.";
            }
            GUI.Label(new Rect(x, trainingY, width, 20f),
                $"POT {session.Result.potential}   •   {progressFocus.ToString().ToUpperInvariant()} {points}/{target}   •   FIT {fitness}", cardTitleStyle);
            HubTheme.Bar(new Rect(x, trainingY + 21f, width, 5f), (float)points / target,
                changingFocus ? HubTheme.WarningColor : HubTheme.AccentColor);
            GUI.Label(new Rect(x, trainingY + 28f, width, 23f), string.IsNullOrEmpty(trainingNotice)
                ? hint : trainingNotice, cardCaptionStyle);

            var buttonGap = 6f;
            var loadWidth = width * 0.29f;
            var focusWidth = width * 0.34f;
            var trainWidth = width - loadWidth - focusWidth - buttonGap * 2f;
            if (GUI.Button(new Rect(x, footerY, loadWidth, 46f),
                "LOAD  " + selectedTrainingLoad.ToString().ToUpperInvariant(), buttonStyle))
            {
                selectedTrainingLoad = NextLoad(selectedTrainingLoad);
                trainingNotice = string.Empty;
            }

            if (GUI.Button(new Rect(x + loadWidth + buttonGap, footerY, focusWidth, 46f),
                "FOCUS  " + selectedTrainingFocus.ToString().ToUpperInvariant(), buttonStyle))
            {
                selectedTrainingFocus = (CareerTrainingFocus)(((int)selectedTrainingFocus + 1) % stats.Length);
                trainingNotice = string.Empty;
            }

            var enabledBefore = GUI.enabled;
            GUI.enabled = enabledBefore && session.Eligible;
            bool trained = development != null && development.lastTrainedSeason == save.season &&
                development.lastTrainedMatchweek == save.matchweek;
            string action = trained ? "TRAINED" : !session.Eligible ? "UNAVAILABLE"
                : changingFocus ? "SWITCH & TRAIN" : "TRAIN PLAYER";
            bool train = GUI.Button(new Rect(x + loadWidth + focusWidth + buttonGap * 2f, footerY, trainWidth, 46f),
                action, primaryButtonStyle);
            GUI.enabled = enabledBefore;
            if (train)
            {
                if (CareerDevelopmentSystem.TrainAndSave(save, selectedPlayerId, selectedTrainingFocus,
                    CareerSaveSystem.Save, out trainingNotice, selectedTrainingLoad))
                    selectedPlayer = FindSquadPlayer(CareerTransferSystem.GetSquad(save, save.managedClubId), selectedPlayerId);
                notice = trainingNotice;
            }
        }

        private float DrawPlayStyleBadges(float x, float y, float width, PlayerPlayStyle styles)
        {
            var names = styles.ToDisplayNames().Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
            var badgeWidths = new float[names.Length];
            var availableWidth = Mathf.Max(72f, width - 20f);
            var rowCount = names.Length == 0 ? 1 : 0;
            var usedWidth = 0f;

            for (var i = 0; i < names.Length; i++)
            {
                badgeWidths[i] = Mathf.Clamp(cardCaptionStyle.CalcSize(new GUIContent(names[i])).x + 18f, 48f, 120f);
                if (usedWidth > 0f && usedWidth + badgeWidths[i] > availableWidth)
                {
                    rowCount++;
                    usedWidth = 0f;
                }
                usedWidth += badgeWidths[i] + 6f;
                if (i == 0 && rowCount == 0)
                    rowCount = 1;
            }

            const float titleHeight = 18f;
            const float badgeHeight = 22f;
            const float rowGap = 4f;
            var panelHeight = titleHeight + rowCount * (badgeHeight + rowGap) + 8f;
            var panelRect = new Rect(x, y, width, panelHeight);
            GUI.Box(panelRect, GUIContent.none, cardStyle);
            GUI.Label(new Rect(x + 10f, y + 3f, width - 20f, titleHeight),
                "SIGNATURE PLAYSTYLES", cardTitleStyle);

            if (names.Length == 0)
            {
                GUI.Label(new Rect(x + 10f, y + titleHeight + 4f, width - 20f, badgeHeight),
                    "No signature style earned yet", cardCaptionStyle);
                return panelHeight;
            }

            var badgeX = x + 10f;
            var badgeY = y + titleHeight + 4f;
            var rowStartX = badgeX;
            var rowEndX = x + width - 10f;
            for (var i = 0; i < names.Length; i++)
            {
                if (badgeX > rowStartX && badgeX + badgeWidths[i] > rowEndX)
                {
                    badgeX = rowStartX;
                    badgeY += badgeHeight + rowGap;
                }

                var badge = new Rect(badgeX, badgeY, badgeWidths[i], badgeHeight);
                GUI.Box(badge, GUIContent.none, pitchCardStyle);
                GUI.Label(badge, names[i], cardCaptionStyle);
                badgeX += badgeWidths[i] + 6f;
            }

            return panelHeight;
        }

        private void DrawPlayerProfileCard(Rect card)
        {
            GUI.Box(card, GUIContent.none, heroCardStyle);
            var pad = 16f;
            var club = WorldDatabase.GetClub(selectedPlayer.ClubId);
            if (club == null && save != null)
                club = CareerLeagueSystem.GetManagedClub(save);

            GUI.Label(new Rect(card.x + pad, card.y + pad, card.width * 0.5f, 44f),
                selectedPlayer.Overall.ToString(), HubTheme.Label(
                    HubTheme.ResponsiveFontSize(22f, 30, 52), HubTheme.TextColor, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(card.x + pad, card.y + pad + 42f, card.width * 0.5f, 18f), "OVR", cardTitleStyle);

            if (club != null)
            {
                var crestSize = Mathf.Clamp(card.width * 0.26f, 36f, 64f);
                HubTheme.Crest(new Rect(card.xMax - pad - crestSize, card.y + pad, crestSize, crestSize),
                    ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor), club.ShortName,
                    HubTheme.ResponsiveFontSize(66f, 8, 13));
            }

            float portraitSize = Mathf.Min(62f, card.width - 2f * pad - 132f);
            DrawPortrait(new Rect(card.center.x - portraitSize * .5f, card.y + pad,
                portraitSize, portraitSize), selectedPlayer);

            var nameY = card.y + pad + 70f;
            GUI.Label(new Rect(card.x + pad, nameY, card.width - pad * 2f, 30f),
                selectedPlayer.Name, cardValueStyle);
            GUI.Label(new Rect(card.x + pad, nameY + 30f, card.width - pad * 2f, 20f),
                $"{PositionLabel(selectedPlayer.Position)}  •  {club?.Name ?? "Free agent"}", cardCaptionStyle);

            var dividerY = nameY + 58f;
            HubTheme.Divider(new Rect(card.x + pad, dividerY, card.width - pad * 2f, 1f),
                new Color32(0x2A, 0x6C, 0x94, 0xFF));

            var rows = new[]
            {
                ("AGE", selectedPlayer.Age.ToString()),
                ("HEIGHT", selectedPlayer.HeightCm + " CM"),
                ("FOOT", selectedPlayer.LeftFooted ? "LEFT" : "RIGHT"),
                ("SHIRT", "#" + selectedPlayer.ShirtNumber)
            };
            var rowY = dividerY + 10f;
            var rowHeight = Mathf.Clamp(card.height * 0.085f, 24f, 38f);
            for (var i = 0; i < rows.Length && rowY + rowHeight <= card.yMax - 6f; i++)
            {
                GUI.Label(new Rect(card.x + pad, rowY, card.width * 0.5f, rowHeight), rows[i].Item1, cardTitleStyle);
                GUI.Label(new Rect(card.xMax - pad - card.width * 0.42f, rowY, card.width * 0.42f, rowHeight),
                    rows[i].Item2, statValueStyle);
                rowY += rowHeight;
            }
        }
    }
}
