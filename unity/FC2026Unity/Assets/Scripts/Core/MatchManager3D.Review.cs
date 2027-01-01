using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        private readonly MatchReviewView review = new();
        private GUIStyle reviewHero;

        private int HomePossessionPercent
        {
            get
            {
                // Loose-ball time belongs to neither side. Show an even split until there is enough possession to compare.
                float total = homePossession + awayPossession;
                return total > .5f ? Mathf.RoundToInt(homePossession / total * 100f) : 50;
            }
        }

        private void ResetReview() => review.SetMatch(homeClub, awayClub, Goals, portraitCache);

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
            var detail = MatchReviewView.GoalDetail(goal);
            review.Label(new Rect(x, card.y + card.height * .07f, width, line),
                $"GOAL   {goal.Minute}'   •   {team.ToUpperInvariant()}", line * .61f,
                HubTheme.GoldTextColor, TextAnchor.MiddleLeft);
            review.Label(new Rect(x, card.y + card.height * .34f, width, detail.Length > 0 ? line * 1.25f : line * 2f),
                MatchReviewView.ScorerName(goal), line * .86f, HubTheme.TextColor, TextAnchor.MiddleLeft);
            if (detail.Length > 0)
                review.Label(new Rect(x, card.yMax - line * 1.18f, width, line), detail,
                    line * .62f, HubTheme.TextColor, TextAnchor.MiddleLeft);
        }

        private void DrawReview(Rect safe)
        {
            var layout = new MatchReviewLayout(safe, Goals.Count);
            int font = review.PrepareStyles(layout);
            GUI.Box(layout.Panel, GUIContent.none, panelStyle);
            var head = layout.Header;
            var close = paused && !confirmRestart && !confirmAbandon;
            var title = paused ? "MATCH PAUSED" : halfTimePending ? "HALF TIME" : "FULL TIME";
            review.Label(new Rect(head.x, head.y, head.width * .5f, head.height), title,
                font * 1.36f, HubTheme.TextColor, TextAnchor.MiddleLeft);
            float right = close ? head.xMax - head.height - layout.Gap : head.xMax;
            review.Label(new Rect(head.center.x, head.y, right - head.center.x, head.height),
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
            review.DrawBody(layout, HomePossessionPercent, homeShots, awayShots,
                homeShotsOnTarget, awayShotsOnTarget, homeTacklesWon, awayTacklesWon);
            if (paused)
                DrawPauseActions(layout, font);
            else if (halfTimePending)
                DrawHalfTimeActions(layout, font);
            else
                DrawResult(layout, font);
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
                review.Label(layout.Action(0), confirmRestart ? "RESTART MATCH?" : "LEAVE MATCH?",
                    font * 1.16f, HubTheme.GoldTextColor);
                var prompt = layout.Action(1);
                prompt.yMax = layout.Action(2).yMax;
                review.Label(prompt, confirmRestart ? "The score, goals and match clock will reset."
                    : "Leave without recording this result in your career?", font, HubTheme.TextColor,
                    TextAnchor.MiddleCenter, true);
                if (HubTheme.FittedButton(layout.Action(3), confirmRestart ? "RESTART MATCH" : "LEAVE MATCH", review.Danger))
                {
                    if (confirmRestart)
                        RestartMatch();
                    else
                        AbandonMatch();
                    return;
                }
                if (HubTheme.FittedButton(layout.Action(4), "CANCEL", review.Secondary))
                    confirmRestart = confirmAbandon = false;
                return;
            }

            if (HubTheme.FittedButton(layout.Action(0), "RESUME MATCH", review.Primary))
                ResumeMatch();
            if (HubTheme.FittedButton(layout.Action(1), "TACTIC   " + TacticName(selectedTactic), review.Secondary))
                ApplyHomeTactic((MatchTacticPreset)(((int)selectedTactic + 1) % 3));
            if (HubTheme.FittedButton(layout.Action(2), "OPPONENT   " + selectedDifficulty.ToString().ToUpperInvariant(), review.Secondary))
                ApplyCpuDifficulty((MatchDifficultyPreset)(((int)selectedDifficulty + 1) % 3));
            if (HubTheme.FittedButton(layout.Action(3), "TEAMMATES   " + selectedTeammateDifficulty.ToString().ToUpperInvariant(), review.Secondary))
                ApplyTeammateCpuDifficulty((MatchDifficultyPreset)(((int)selectedTeammateDifficulty + 1) % 3));
            var action = layout.Action(4);
            action.width = (action.width - layout.Gap) * .5f;
            if (HubTheme.FittedButton(action, "RESTART", review.Secondary))
                confirmRestart = true;
            action.x += action.width + layout.Gap;
            if (HubTheme.FittedButton(action, "LEAVE", review.Secondary))
                confirmAbandon = true;
        }

        private void DrawHalfTimeActions(MatchReviewLayout layout, int font)
        {
            review.Label(layout.Action(0), "SECOND-HALF TACTICS", font, HubTheme.GoldTextColor);
            for (int i = 0; i < 3; i++)
            {
                var tactic = (MatchTacticPreset)i;
                bool selected = tactic == selectedTactic;
                if (review.Tab(layout.Action(i + 1), TacticName(tactic), selected))
                    ApplyHomeTactic(tactic);
            }
            if (HubTheme.FittedButton(layout.Action(4), "START SECOND HALF", review.Primary))
                BeginSecondHalf();
        }

        private void DrawResult(MatchReviewLayout layout, int font)
        {
            // After a failed save, Leave asks for confirmation. Only Discard Result exits without retrying.
            if (resultSaveError != null)
            {
                var message = layout.Action(0);
                message.yMax = layout.Action(2).yMax;
                review.Label(message, confirmAbandon ? "Leave without saving this result?" : resultSaveError,
                    font, HubTheme.WarningColor, TextAnchor.MiddleCenter, true);
                if (HubTheme.FittedButton(layout.Action(3), confirmAbandon ? "CANCEL" : "TRY AGAIN",
                    confirmAbandon ? review.Secondary : review.Primary))
                {
                    if (confirmAbandon)
                        confirmAbandon = false;
                    else
                        CompleteCareerMatch();
                    return;
                }
                if (HubTheme.FittedButton(layout.Action(4), confirmAbandon ? "DISCARD RESULT" : "LEAVE", review.Danger))
                {
                    if (confirmAbandon)
                        CompleteCareerMatch(false);
                    else
                        confirmAbandon = true;
                }
                return;
            }

            if (cupShootoutPending)
            {
                review.Label(layout.Action(0), "PENALTY SHOOTOUT", font, HubTheme.GoldTextColor);
                review.Label(layout.Action(1), $"{cupShootout.UserScore} — {cupShootout.OpponentScore}",
                    font * 1.65f, HubTheme.TextColor);
                var winner = cupShootout.UserWon ? homeTeamName : awayTeamName;
                bool final = nationalMatch?.Round == CareerNationsCup.Rounds ||
                    nextFixture?.Round == CareerCupSystem.Rounds;
                review.Label(layout.Action(2), winner + (final ? " win the cup" : " advance"), font, HubTheme.TextColor);
            }
            else
            {
                var result = homeScore == awayScore ? "DRAW" : homeScore > awayScore ? "VICTORY" : "DEFEAT";
                review.Label(layout.Action(1), result, font * 1.6f, HubTheme.GoldTextColor);
                review.Label(layout.Action(2), homeTeamName, font, HubTheme.TextColor);
            }
            var returnLabel = nationalMatch != null ? "SAVE CUP RESULT"
                : careerSave == null ? "RETURN TO MENU" : "SAVE RESULT & RETURN";
            if (HubTheme.FittedButton(layout.Action(4), returnLabel, review.Primary))
                CompleteCareerMatch();
        }
    }
}
