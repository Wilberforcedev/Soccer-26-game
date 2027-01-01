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
            float scoreHeight = reports ? Mathf.Clamp(h * .16f, 36f, Mathf.Min(90f, inner * .18f)) : h * .175f;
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
}
