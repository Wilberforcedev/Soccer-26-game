using UnityEngine;

namespace FC2026.Core
{
    // All review screens use the same safe-area coordinates as the live HUD.
    public readonly struct MatchReviewLayout
    {
        public readonly Rect Panel, Header, Score, StatsTab, GoalsTab, Content, Actions;
        public readonly float Gap;
        public readonly int Rows, Pages;
        internal readonly int ActionCount;
        public readonly Rect Pager;

        public MatchReviewLayout(Rect safe, int goalCount) : this(MatchPanel(safe), goalCount, false) { }

        internal static MatchReviewLayout ForReports(Rect panel, int goalCount) => new(panel, goalCount, true);

        private static Rect MatchPanel(Rect safe)
        {
            float w = Mathf.Min(940f, safe.width - 20f);
            float h = Mathf.Min(550f, safe.height - 20f);
            return new Rect(safe.center.x - w * .5f, safe.center.y - h * .5f, w, h);
        }

        private MatchReviewLayout(Rect panel, int goalCount, bool reports)
        {
            Panel = panel;
            float h = panel.height;
            Gap = reports ? HubLayout.Gap(panel) : Mathf.Clamp(h * .018f, 4f, 10f);
            float pad = reports ? HubLayout.Inset(panel) : Mathf.Clamp(h * .033f, 8f, 18f);
            float inner = panel.width - 2f * pad;
            float scoreTop = reports ? new HubHeaderLayout(panel, true, true).BodyTop : panel.y + pad + h * .1f;
            Header = new Rect(panel.x + pad, panel.y + (reports ? 0f : pad), inner,
                reports ? scoreTop - panel.y : h * .1f);
            // A tall phone can fit a crest and two lines of club name even at the narrowest width.
            float scoreHeight = reports ? Mathf.Clamp(h * .16f, 36f, Mathf.Clamp(inner * .18f, 60f, 90f)) : h * .175f;
            Score = new Rect(Header.x, scoreTop, inner, scoreHeight);

            float top = Score.yMax + (reports ? Gap : 2f * Gap);
            float bottom = panel.yMax - (reports ? Gap : pad);
            float body = bottom - top;
            float column;
            if (reports && inner < 440f && body >= 228f)
            {
                // On portrait screens the match picker fits below the goal list.
                ActionCount = body >= 370f ? 4 : 2;
                float height = ActionCount * 44f + (ActionCount - 1) * Gap;
                Actions = new Rect(Header.x, bottom - height, inner, height);
                column = inner;
                body = Actions.y - top - Gap;
            }
            else
            {
                ActionCount = reports ? Mathf.Clamp(Mathf.FloorToInt((body + Gap) / (40f + Gap)), 2, 4) : 5;
                float actionsWidth = Mathf.Min(340f, inner * .39f);
                Actions = new Rect(Score.xMax - actionsWidth, top, actionsWidth, body);
                column = Actions.x - 2f * Gap - Header.x;
            }

            float tabWidth = (column - Gap) * .5f;
            float tabHeight = Mathf.Clamp(body * .17f, reports ? 32f : 28f, 48f);
            StatsTab = new Rect(Header.x, top, tabWidth, tabHeight);
            GoalsTab = new Rect(StatsTab.xMax + Gap, top, tabWidth, tabHeight);
            Content = new Rect(Header.x, StatsTab.yMax + Gap, column, body - tabHeight - Gap);

            float minRow = Mathf.Clamp(h * .135f, 42f, 64f);
            int capacity = Mathf.Max(1, Mathf.FloorToInt(Content.height / minRow));
            // If the goals overflow, reserve the pager first and recalculate how many full rows still fit.
            Pager = goalCount > capacity
                ? new Rect(Content.x, Content.yMax - tabHeight, column, tabHeight) : Rect.zero;
            Rows = Pager.height > 0f
                ? Mathf.Max(1, Mathf.FloorToInt((Pager.y - Gap - Content.y) / minRow)) : capacity;
            Pages = Mathf.Max(1, (goalCount + Rows - 1) / Rows);
        }

        public Rect Action(int row)
        {
            float height = (Actions.height - (ActionCount - 1) * Gap) / ActionCount;
            return new Rect(Actions.x, Actions.y + row * (height + Gap), Actions.width, height);
        }

        public Rect GoalRow(int row)
        {
            float bottom = Pages > 1 ? Pager.y - Gap : Content.yMax;
            float height = (bottom - Content.y) / Rows;
            return new Rect(Content.x, Content.y + row * height, Content.width, height);
        }

        public static Rect GoalCard(Rect safe)
        {
            float width = Mathf.Min(safe.width - 32f, Mathf.Clamp(safe.width * .5f, 340f, 530f));
            float height = Mathf.Clamp(safe.height * .14f, 66f, 100f);
            return new Rect(safe.center.x - width * .5f, safe.yMax - height - 14f, width, height);
        }
    }

    internal readonly struct ReviewScoreLayout
    {
        internal readonly Rect HomeCrest, AwayCrest, HomeName, AwayName, Result;
        internal readonly bool Stacked;

        internal string TeamLabel(string name)
        {
            // Generated clubs have a city and a suffix. Break between them before either gets truncated.
            if (HomeName.width < 110f && HomeName.height >= 24f)
                return name.Replace(' ', '\n');
            return HomeName.width < 140f ? name : name.ToUpperInvariant();
        }

        internal ReviewScoreLayout(Rect area)
        {
            float middle = Mathf.Max(64f, area.width * .22f);
            Result = new Rect(area.center.x - middle * .5f, area.y, middle, area.height);
            float team = (area.width - middle) * .5f;
            Stacked = area.width < 480f;
            if (Stacked)
            {
                // On phones each name gets the full width below its crest.
                float size = area.height * .48f;
                float x = (team - size) * .5f;
                HomeCrest = new Rect(area.x + x, area.y + area.height * .07f, size, size);
                AwayCrest = new Rect(Result.xMax + x, HomeCrest.y, size, size);
                HomeName = new Rect(area.x + 4f, HomeCrest.yMax, team - 8f, area.height * .42f);
                AwayName = new Rect(Result.xMax + 4f, AwayCrest.yMax, HomeName.width, HomeName.height);
            }
            else
            {
                float size = area.height * .64f;
                float pad = (area.height - size) * .5f;
                HomeCrest = new Rect(area.x + pad, area.y + pad, size, size);
                AwayCrest = new Rect(area.xMax - pad - size, HomeCrest.y, size, size);
                HomeName = new Rect(HomeCrest.xMax + 8f, area.y, team - pad - size - 12f, area.height);
                AwayName = new Rect(Result.xMax + 4f, area.y, HomeName.width, area.height);
            }
        }
    }

    internal readonly struct ReviewGoalLayout
    {
        internal readonly Rect Minute, Team, Portrait, Scorer, Detail, Score;
        internal readonly bool StackAssist;

        internal ReviewGoalLayout(Rect row, MatchGoal goal)
        {
            float tag = row.width * .14f;
            Minute = new Rect(row.x, row.y, tag, row.height * .5f);
            Team = new Rect(row.x, Minute.yMax, tag, Minute.height);
            float score = row.width * .17f;
            Score = new Rect(row.xMax - score, row.y, score, row.height);

            float x = Minute.xMax + 4f;
            Portrait = Rect.zero;
            if (goal.Scorer.Known && row.width >= 270f)
            {
                float side = Mathf.Min(row.height * .78f, row.width * .13f);
                Portrait = new Rect(x, row.center.y - side * .5f, side, side);
                x = Portrait.xMax + 8f;
            }

            float width = Score.x - x;
            // Give the assist its own line if the finish would crowd out the player's name.
            bool hasDetail = goal.Detail.Length > 0;
            StackAssist = hasDetail && goal.Assist.Known && width < 230f;
            int lines = hasDetail || goal.Assist.Known ? 2 : 1;
            if (StackAssist)
                lines++;
            Scorer = new Rect(x, row.y, width, row.height / lines);
            Detail = new Rect(x, Scorer.yMax, width, row.yMax - Scorer.yMax);
        }
    }
}
