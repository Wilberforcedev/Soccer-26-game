using System.Collections.Generic;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    // Live and saved games share one scorecard, including goal pagination.
    // The managed team is always on the left, regardless of the venue.
    internal sealed class MatchReviewView
    {
        private WorldClub homeClub, awayClub;
        private string homeTeamName, awayTeamName;
        private PlayerPortraitCache portraitCache;
        private IReadOnlyList<MatchGoal> Goals;
        private bool showGoals;
        private int goalPage;
        private GUIStyle reviewText, scoreboardStyle;
        internal GUIStyle Primary { get; private set; }
        internal GUIStyle Secondary { get; private set; }
        private GUIStyle selectedTab;
        internal GUIStyle Danger { get; private set; }

        internal void SetMatch(WorldClub home, WorldClub away, IReadOnlyList<MatchGoal> goals,
            PlayerPortraitCache portraits)
        {
            homeClub = home;
            awayClub = away;
            homeTeamName = home?.Name ?? "HOME";
            awayTeamName = away?.Name ?? "AWAY";
            Goals = goals;
            portraitCache = portraits;
            // This view survives report changes. Start each match on its newest goals or show stats at 0-0.
            showGoals = Goals.Count > 0;
            goalPage = 0;
        }

        internal static string CrestInitials(WorldClub club, string teamName)
        {
            if (club != null && !string.IsNullOrEmpty(club.ShortName))
                return club.ShortName;
            if (string.IsNullOrEmpty(teamName))
                return "?";
            return teamName.Substring(0, teamName.Length < 3 ? teamName.Length : 3).ToUpperInvariant();
        }

        internal static Color32 ClubPrimary32(WorldClub club)
        {
            return club == null ? new Color32(0x2A, 0x4A, 0x66, 0xFF) : ToColor32(club.PrimaryColor);
        }

        internal static Color32 ClubSecondary32(WorldClub club)
        {
            return club == null ? new Color32(0x0F, 0x22, 0x33, 0xFF) : ToColor32(club.SecondaryColor);
        }

        private static Color32 ToColor32(WorldColor color)
        {
            return new Color32(
                (byte)Mathf.Clamp(color.R * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.G * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.B * 255f, 0f, 255f),
                0xFF);
        }

        // Both the celebration and the review read the same immutable player snapshots.
        internal static string ScorerName(MatchGoal goal) => goal.Scorer.Known
            ? $"#{goal.Scorer.Number}  {goal.Scorer.Name}" : "Goal";

        internal static string GoalDetail(MatchGoal goal)
        {
            if (!goal.Assist.Known)
                return goal.Detail;
            var prefix = goal.Detail.Length > 0 ? goal.Detail + "   •   " : "";
            return $"{prefix}Assist  #{goal.Assist.Number}  {goal.Assist.Name}";
        }

        internal void Label(Rect area, string text, float size, Color32 color,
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
            if (wrap)
                GUI.Label(area, text, reviewText);
            else
                HubTheme.FittedLabel(area, text, reviewText);
        }

        internal int PrepareStyles(MatchReviewLayout layout)
        {
            int font = Mathf.RoundToInt(Mathf.Clamp(Mathf.Min(layout.Actions.width * .054f,
                layout.Action(0).height * .34f), 10f, 16f));
            if (Primary == null || Primary.fontSize != font)
            {
                Primary = HubTheme.PrimaryButton(font);
                Secondary = HubTheme.SecondaryButton(font);
                Danger = HubTheme.DangerButton(font);
                selectedTab = HubTheme.AccentButton(font);
            }

            scoreboardStyle ??= HubTheme.Card();
            return font;
        }

        internal bool Tab(Rect rect, string label, bool selected) =>
            HubTheme.DrawTab(rect, label, selected, Secondary, selectedTab);

        internal void DrawBody(MatchReviewLayout layout, int possession, int homeShots, int awayShots,
            int homeOnTarget, int awayOnTarget, int homeTackles, int awayTackles, string penalties = null)
        {
            int font = Primary.fontSize;
            DrawReviewScore(layout.Score, font, penalties);
            if (Tab(layout.StatsTab, layout.StatsTab.width < 98f ? "STATS" : "MATCH STATS", !showGoals))
                showGoals = false;
            if (Tab(layout.GoalsTab, $"GOALS  ({Goals.Count})", showGoals))
                showGoals = true;
            if (showGoals)
                DrawGoalList(layout, font);
            else
                DrawStats(layout.Content, font, possession, homeShots, awayShots,
                homeOnTarget, awayOnTarget, homeTackles, awayTackles);
        }

        private void DrawReviewScore(Rect area, int font, string penalties)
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
            Label(new Rect(left.xMax + 8f, area.y, width, area.height),
                homeTeamName.ToUpperInvariant(), font * 1.17f, HubTheme.AccentTextColor, TextAnchor.MiddleLeft);
            Label(new Rect(area.center.x + side, area.y, width, area.height),
                awayTeamName.ToUpperInvariant(), font * 1.17f, HubTheme.DangerTextColor, TextAnchor.MiddleRight);
            var last = Goals.Count == 0 ? null : Goals[Goals.Count - 1];
            var score = new Rect(area.center.x - side, area.y, side * 2f, area.height);
            if (penalties != null)
                score.height *= .65f;
            Label(score, $"{last?.HomeScore ?? 0} — {last?.AwayScore ?? 0}", font * 2.08f, HubTheme.TextColor);
            if (penalties != null)
                Label(new Rect(score.x, score.yMax, score.width, area.yMax - score.yMax),
                    penalties, font, HubTheme.GoldTextColor);
        }

        private void DrawStats(Rect area, int font, int share, int homeShots, int awayShots,
            int homeShotsOnTarget, int awayShotsOnTarget, int homeTacklesWon, int awayTacklesWon)
        {
            Row(0, "POSSESSION", share, 100 - share, "%");
            Row(1, "SHOTS", homeShots, awayShots);
            Row(2, "ON TARGET", homeShotsOnTarget, awayShotsOnTarget);
            Row(3, "TACKLES WON", homeTacklesWon, awayTacklesWon);

            void Row(int index, string label, int home, int away, string suffix = "")
            {
                float h = area.height * .25f;
                var line = new Rect(area.x, area.y + h * index, area.width, h * .83f);
                float side = line.width * .21f;
                Label(new Rect(line.x + side, line.y, line.width - 2f * side, line.height),
                    label, font, HubTheme.SecondaryTextColor);
                Label(new Rect(line.x, line.y, side, line.height), home + suffix, font * 1.16f,
                    HubTheme.AccentTextColor, TextAnchor.MiddleLeft);
                Label(new Rect(line.xMax - side, line.y, side, line.height), away + suffix, font * 1.16f,
                    HubTheme.DangerTextColor, TextAnchor.MiddleRight);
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
                Label(layout.Content, "No goals yet", font, HubTheme.SecondaryTextColor);
                return;
            }
            // A larger display can fit more rows per page. Clamp the old page before counting back from the newest goal.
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
                Label(new Rect(area.x, area.y, tag, h), $"{goal.Minute}'", font * 1.1f, color);
                Label(new Rect(area.x, area.y + h, tag, h), code, font - 1, color);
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
                Label(new Rect(x, area.y, width, detail.Length > 0 ? h : area.height),
                    ScorerName(goal), font, HubTheme.TextColor, TextAnchor.MiddleLeft);
                if (detail.Length > 0)
                    Label(new Rect(x, area.y + h, width, h), detail, Mathf.Max(10, font - 2),
                        HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft);
                Label(new Rect(area.xMax - score, area.y, score, area.height),
                    $"{goal.HomeScore} – {goal.AwayScore}", font, color, TextAnchor.MiddleRight);
                HubTheme.Divider(new Rect(area.x, area.yMax - 1f, area.width, 1f), HubTheme.TableHeaderColor);
            }
            if (layout.Pages == 1)
                return;
            var pager = layout.Pager;
            var button = new Rect(pager.x, pager.y, pager.width * .32f, pager.height);
            if (goalPage > 0 && HubTheme.FittedButton(button, button.width < 60f ? "‹" : "NEWER", Secondary))
                goalPage--;
            button.x = pager.xMax - button.width;
            if (goalPage + 1 < layout.Pages && HubTheme.FittedButton(button, button.width < 60f ? "›" : "OLDER", Secondary))
                goalPage++;
            Label(new Rect(pager.x + button.width, pager.y, pager.width - button.width * 2f, pager.height),
                $"{goalPage + 1} / {layout.Pages}", font, HubTheme.TextColor);
        }

    }
}
