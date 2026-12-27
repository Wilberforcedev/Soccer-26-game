using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        private bool showGoals;
        private int goalPage;
        private GUIStyle reviewText, reviewPrimary, reviewSecondary, reviewDanger, reviewHero;

        private void ResetReview()
        {
            showGoals = Goals.Count > 0;
            goalPage = 0;
        }

        // Both the celebration and the review read the same immutable player snapshots.
        private static string ScorerName(MatchGoal goal) => goal.Scorer.Known
            ? $"#{goal.Scorer.Number}  {goal.Scorer.Name}" : "Goal";

        private static string GoalDetail(MatchGoal goal)
        {
            if (!goal.Assist.Known) return goal.Detail;
            var prefix = goal.Detail.Length > 0 ? goal.Detail + "   •   " : "";
            return $"{prefix}Assist  #{goal.Assist.Number}  {goal.Assist.Name}";
        }

        private void ReviewLabel(Rect area, string text, float size, Color32 color,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool wrap = false)
        {
            if (reviewText == null)
            {
                reviewText = HubTheme.Label(14, color, anchor, true);
                reviewText.padding = new RectOffset();
                reviewText.clipping = TextClipping.Ellipsis;
            }
            reviewText.fontSize = Mathf.RoundToInt(size);
            reviewText.normal.textColor = color;
            reviewText.alignment = anchor;
            reviewText.wordWrap = wrap;
            GUI.Label(area, text, reviewText);
        }

        private void DrawGoalCard(Rect safe, MatchGoal goal)
        {
            var card = MatchReviewLayout.GoalCard(safe);
            reviewHero ??= HubTheme.HeroCard();
            GUI.Box(card, GUIContent.none, reviewHero);
            var side = card.height * .76f;
            float x = card.x + 12f;
            if (goal.Scorer.Known)
            {
                portraitCache.Draw(new Rect(x, card.center.y - side / 2f, side, side),
                    goal.Scorer.FaceVariant, goal.Scorer.SkinTone);
                x += side + 10f;
            }
            float width = card.xMax - x - 12f;
            float line = card.height * .28f;
            var team = goal.TeamId == 1 ? homeTeamName : awayTeamName;
            var detail = GoalDetail(goal);
            ReviewLabel(new Rect(x, card.y + card.height * .07f, width, line),
                $"GOAL   {goal.Minute}'   •   {team.ToUpperInvariant()}", line * .61f,
                HubTheme.GoldTextColor, TextAnchor.MiddleLeft);
            ReviewLabel(new Rect(x, card.y + card.height * .34f, width, detail.Length > 0 ? line * 1.25f : line * 2f),
                ScorerName(goal), line * .86f, HubTheme.TextColor, TextAnchor.MiddleLeft);
            if (detail.Length > 0)
                ReviewLabel(new Rect(x, card.yMax - line * 1.18f, width, line), detail,
                    line * .62f, HubTheme.TextColor, TextAnchor.MiddleLeft);
        }

        private void DrawReview(Rect safe)
        {
            var layout = new MatchReviewLayout(safe, Goals.Count);
            int font = Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(layout.Actions.width * .054f,
                layout.Action(0).height * .34f), 10f, 16f));
            if (reviewPrimary == null || reviewPrimary.fontSize != font)
            {
                reviewPrimary = HubTheme.PrimaryButton(font);
                reviewSecondary = HubTheme.SecondaryButton(font);
                reviewDanger = HubTheme.DangerButton(font);
            }

            GUI.Box(layout.Panel, GUIContent.none, panelStyle);
            var head = layout.Header;
            var close = paused && !confirmRestart && !confirmAbandon;
            var title = paused ? "MATCH PAUSED" : halfTimePending ? "HALF TIME" : "FULL TIME";
            ReviewLabel(new Rect(head.x, head.y, head.width * .5f, head.height), title,
                font * 1.36f, HubTheme.TextColor, TextAnchor.MiddleLeft);
            float right = close ? head.xMax - head.height - layout.Gap : head.xMax;
            ReviewLabel(new Rect(head.center.x, head.y, right - head.center.x, head.height),
                $"{matchLabel}   •   {CurrentMinute():00}'", font, HubTheme.AccentTextColor, TextAnchor.MiddleRight);
            if (close)
            {
                var button = new Rect(head.xMax - head.height, head.y, head.height * .9f, head.height * .9f);
                if (GUI.Button(button, "X", pauseCloseStyle))
                {
                    ResumeMatch();
                    return;
                }
            }
            DrawReviewScore(layout.Score, font);
            if (GUI.Button(layout.StatsTab, "MATCH STATS", showGoals ? reviewSecondary : reviewPrimary))
                showGoals = false;
            if (GUI.Button(layout.GoalsTab, $"GOALS  ({Goals.Count})", showGoals ? reviewPrimary : reviewSecondary))
                showGoals = true;
            if (showGoals) DrawGoalList(layout, font);
            else DrawStats(layout.Content, font);

            if (paused) DrawPauseActions(layout, font);
            else if (halfTimePending) DrawHalfTimeActions(layout, font);
            else DrawResult(layout, font);
        }

        private void DrawReviewScore(Rect area, int font)
        {
            GUI.Box(area, GUIContent.none, scoreboardStyle);
            float crest = area.height * .64f;
            var left = new Rect(area.x + area.height * .18f, area.center.y - crest / 2f, crest, crest);
            var right = new Rect(area.xMax - area.height * .18f - crest, left.y, crest, crest);
            HubTheme.Crest(left, ClubPrimary32(homeClub), ClubSecondary32(homeClub),
                CrestInitials(homeClub, homeTeamName), font - 2);
            HubTheme.Crest(right, ClubPrimary32(awayClub), ClubSecondary32(awayClub),
                CrestInitials(awayClub, awayTeamName), font - 2);
            float side = area.width * .11f;
            float width = area.center.x - side - left.xMax - 8f;
            ReviewLabel(new Rect(left.xMax + 8f, area.y, width, area.height),
                homeTeamName.ToUpperInvariant(), font * 1.17f, HubTheme.AccentTextColor, TextAnchor.MiddleLeft);
            ReviewLabel(new Rect(area.center.x + side, area.y, width, area.height),
                awayTeamName.ToUpperInvariant(), font * 1.17f, HubTheme.DangerTextColor, TextAnchor.MiddleRight);
            ReviewLabel(new Rect(area.center.x - side, area.y, side * 2f, area.height),
                $"{homeScore} — {awayScore}", font * 2.08f, HubTheme.TextColor);
        }

        private void DrawStats(Rect area, int font)
        {
            float total = homePossession + awayPossession;
            int share = total > .5f ? Mathf.RoundToInt(homePossession / total * 100f) : 50;
            Row(0, "POSSESSION", share, 100 - share, "%");
            Row(1, "SHOTS", homeShots, awayShots);
            Row(2, "ON TARGET", homeShotsOnTarget, awayShotsOnTarget);
            Row(3, "TACKLES WON", homeTacklesWon, awayTacklesWon);

            void Row(int index, string label, int home, int away, string suffix = "")
            {
                float h = area.height * .25f;
                var line = new Rect(area.x, area.y + h * index, area.width, h * .83f);
                ReviewLabel(line, label, font, HubTheme.SecondaryTextColor);
                ReviewLabel(line, home + suffix, font * 1.16f, HubTheme.AccentTextColor, TextAnchor.MiddleLeft);
                ReviewLabel(line, away + suffix, font * 1.16f, HubTheme.DangerTextColor, TextAnchor.MiddleRight);
                var track = new Rect(line.x, line.yMax, line.width, Mathf.Max(3f, h * .06f));
                if (home + away == 0)
                {
                    HubTheme.Divider(track, HubTheme.TableHeaderColor);
                    return;
                }
                float split = track.width * home / (home + away);
                if (home > 0)
                    HubTheme.Divider(new Rect(track.x, track.y, split, track.height), HubTheme.AccentColor);
                if (away > 0)
                    HubTheme.Divider(new Rect(track.x + split, track.y, track.width - split, track.height),
                        HubTheme.DangerTextColor);
            }
        }

        private void DrawGoalList(MatchReviewLayout layout, int font)
        {
            if (Goals.Count == 0)
            {
                ReviewLabel(layout.Content, "No goals yet", font, HubTheme.SecondaryTextColor);
                return;
            }
            goalPage = Mathf.Clamp(goalPage, 0, layout.Pages - 1);
            int latest = Goals.Count - 1 - goalPage * layout.Rows;
            for (int row = 0; row < layout.Rows && latest >= row; row++)
            {
                var goal = Goals[latest - row];
                var area = layout.GoalRow(row);
                var home = goal.TeamId == 1;
                var color = home ? HubTheme.AccentTextColor : HubTheme.DangerTextColor;
                var code = home ? CrestInitials(homeClub, homeTeamName) : CrestInitials(awayClub, awayTeamName);
                float tag = area.width * .14f;
                float score = area.width * .17f;
                float h = area.height * .5f;
                ReviewLabel(new Rect(area.x, area.y, tag, h), $"{goal.Minute}'", font * 1.1f, color);
                ReviewLabel(new Rect(area.x, area.y + h, tag, h), code, font - 1, color);
                float x = area.x + tag + 4f;
                if (goal.Scorer.Known)
                {
                    float side = Mathf.Min(area.height * .78f, area.width * .13f);
                    portraitCache.Draw(new Rect(x, area.center.y - side / 2f, side, side),
                        goal.Scorer.FaceVariant, goal.Scorer.SkinTone);
                    x += side + 8f;
                }
                string detail = GoalDetail(goal);
                float width = area.xMax - score - x;
                ReviewLabel(new Rect(x, area.y, width, detail.Length > 0 ? h : area.height),
                    ScorerName(goal), font, HubTheme.TextColor, TextAnchor.MiddleLeft);
                if (detail.Length > 0)
                    ReviewLabel(new Rect(x, area.y + h, width, h), detail, Mathf.Max(10, font - 2),
                        HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft);
                ReviewLabel(new Rect(area.xMax - score, area.y, score, area.height),
                    $"{goal.HomeScore} – {goal.AwayScore}", font, color, TextAnchor.MiddleRight);
                HubTheme.Divider(new Rect(area.x, area.yMax - 1f, area.width, 1f), HubTheme.TableHeaderColor);
            }
            if (layout.Pages == 1) return;
            var pager = layout.Pager;
            var button = new Rect(pager.x, pager.y, pager.width * .32f, pager.height);
            if (goalPage > 0 && GUI.Button(button, "NEWER", reviewSecondary)) goalPage--;
            button.x = pager.xMax - button.width;
            if (goalPage + 1 < layout.Pages && GUI.Button(button, "OLDER", reviewSecondary)) goalPage++;
            ReviewLabel(new Rect(pager.x + button.width, pager.y, pager.width - button.width * 2f, pager.height),
                $"{goalPage + 1} / {layout.Pages}", font, HubTheme.TextColor);
        }

        private static string TacticName(MatchTacticPreset tactic) => tactic switch
        {
            MatchTacticPreset.Balanced => "BALANCED",
            MatchTacticPreset.HighPress => "HIGH PRESS",
            _ => "COUNTER ATTACK"
        };

        private void DrawPauseActions(MatchReviewLayout layout, int font)
        {
            if (confirmRestart || confirmAbandon)
            {
                ReviewLabel(layout.Action(0), confirmRestart ? "RESTART MATCH?" : "LEAVE MATCH?",
                    font * 1.16f, HubTheme.GoldTextColor);
                var prompt = layout.Action(1);
                prompt.yMax = layout.Action(2).yMax;
                ReviewLabel(prompt, confirmRestart ? "The score, goals and match clock will reset."
                    : "Leave without recording this result in your career?", font, HubTheme.TextColor,
                    TextAnchor.MiddleCenter, true);
                if (GUI.Button(layout.Action(3), confirmRestart ? "RESTART MATCH" : "LEAVE MATCH", reviewDanger))
                {
                    if (confirmRestart) RestartMatch();
                    else AbandonMatch();
                    return;
                }
                if (GUI.Button(layout.Action(4), "CANCEL", reviewSecondary))
                    confirmRestart = confirmAbandon = false;
                return;
            }

            if (GUI.Button(layout.Action(0), "RESUME MATCH", reviewPrimary))
                ResumeMatch();
            if (GUI.Button(layout.Action(1), "TACTIC   " + TacticName(selectedTactic), reviewSecondary))
                ApplyHomeTactic((MatchTacticPreset)(((int)selectedTactic + 1) % 3));
            if (GUI.Button(layout.Action(2), "OPPONENT   " + selectedDifficulty.ToString().ToUpperInvariant(), reviewSecondary))
                ApplyCpuDifficulty((MatchDifficultyPreset)(((int)selectedDifficulty + 1) % 3));
            if (GUI.Button(layout.Action(3), "TEAMMATES   " + selectedTeammateDifficulty.ToString().ToUpperInvariant(), reviewSecondary))
                ApplyTeammateCpuDifficulty((MatchDifficultyPreset)(((int)selectedTeammateDifficulty + 1) % 3));
            var action = layout.Action(4);
            action.width = (action.width - layout.Gap) * .5f;
            if (GUI.Button(action, "RESTART", reviewSecondary)) confirmRestart = true;
            action.x += action.width + layout.Gap;
            if (GUI.Button(action, "LEAVE", reviewSecondary)) confirmAbandon = true;
        }

        private void DrawHalfTimeActions(MatchReviewLayout layout, int font)
        {
            ReviewLabel(layout.Action(0), "SECOND-HALF TACTICS", font, HubTheme.GoldTextColor);
            for (int i = 0; i < 3; i++)
            {
                var tactic = (MatchTacticPreset)i;
                bool selected = tactic == selectedTactic;
                if (GUI.Button(layout.Action(i + 1), (selected ? "✓  " : "") + TacticName(tactic),
                    selected ? reviewPrimary : reviewSecondary))
                    ApplyHomeTactic(tactic);
            }
            if (GUI.Button(layout.Action(4), "START SECOND HALF", reviewPrimary))
                BeginSecondHalf();
        }

        private void DrawResult(MatchReviewLayout layout, int font)
        {
            if (cupShootoutPending)
            {
                ReviewLabel(layout.Action(0), "PENALTY SHOOTOUT", font, HubTheme.GoldTextColor);
                ReviewLabel(layout.Action(1), $"{cupShootout.UserScore} — {cupShootout.OpponentScore}",
                    font * 1.65f, HubTheme.TextColor);
                var winner = cupShootout.UserWon ? homeTeamName : awayTeamName;
                ReviewLabel(layout.Action(2), winner + " advance", font, HubTheme.TextColor);
            }
            else
            {
                var result = homeScore == awayScore ? "DRAW" : homeScore > awayScore ? "VICTORY" : "DEFEAT";
                ReviewLabel(layout.Action(1), result, font * 1.6f, HubTheme.GoldTextColor);
                ReviewLabel(layout.Action(2), homeTeamName, font, HubTheme.TextColor);
            }
            if (GUI.Button(layout.Action(4), "SAVE RESULT & RETURN", reviewPrimary))
                CompleteCareerMatch();
        }
    }
}
