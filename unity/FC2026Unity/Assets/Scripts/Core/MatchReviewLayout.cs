using UnityEngine;

namespace FC2026.Core
{
    // All review screens use the same safe-area coordinates as the live HUD.
    public readonly struct MatchReviewLayout
    {
        public readonly Rect Panel, Header, Score, StatsTab, GoalsTab, Content, Actions;
        public readonly float Gap;
        public readonly int Rows, Pages;
        public readonly Rect Pager;

        public MatchReviewLayout(Rect safe, int goalCount)
        {
            float w = Mathf.Min(940f, safe.width - 20f);
            float h = Mathf.Min(550f, safe.height - 20f);
            Panel = new Rect(safe.center.x - w * .5f, safe.center.y - h * .5f, w, h);
            float pad = Mathf.Clamp(h * .033f, 8f, 18f);
            Gap = Mathf.Clamp(h * .018f, 4f, 10f);
            float inner = w - 2f * pad;
            Header = new Rect(Panel.x + pad, Panel.y + pad, inner, h * .1f);
            Score = new Rect(Header.x, Header.yMax, inner, h * .175f);

            float top = Score.yMax + 2f * Gap;
            float body = Panel.yMax - pad - top;
            float actionsWidth = Mathf.Min(340f, inner * .39f);
            Actions = new Rect(Score.xMax - actionsWidth, top, actionsWidth, body);
            float column = Actions.x - 2f * Gap - Header.x;
            float tabWidth = (column - Gap) * .5f;
            float tabHeight = Mathf.Clamp(body * .17f, 28f, 48f);
            StatsTab = new Rect(Header.x, top, tabWidth, tabHeight);
            GoalsTab = new Rect(StatsTab.xMax + Gap, top, tabWidth, tabHeight);
            Content = new Rect(Header.x, StatsTab.yMax + Gap, column, body - tabHeight - Gap);

            float minRow = Mathf.Clamp(h * .135f, 42f, 64f);
            int capacity = Mathf.Max(1, Mathf.FloorToInt(Content.height / minRow));
            Pager = goalCount > capacity
                ? new Rect(Content.x, Content.yMax - tabHeight, column, tabHeight) : Rect.zero;
            Rows = Pager.height > 0f
                ? Mathf.Max(1, Mathf.FloorToInt((Pager.y - Gap - Content.y) / minRow)) : capacity;
            Pages = Mathf.Max(1, (goalCount + Rows - 1) / Rows);
        }

        public Rect Action(int row)
        {
            float height = (Actions.height - 4f * Gap) / 5f;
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
