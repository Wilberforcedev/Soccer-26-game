using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct DashboardLayout
    {
        internal readonly Rect Budget, Record, Season, Fixture, Transfer, Notice;
        internal readonly bool Compact;
        private readonly Rect tabs, actions;
        private readonly int columns;
        private readonly float gap;

        internal DashboardLayout(Rect panel, float top, bool showTransfer)
        {
            Compact = panel.width < 680f || panel.height < 470f;
            gap = panel.height < 340f ? 4f : 8f;
            float pad = Compact ? gap * 1.5f : 20f;
            float x = panel.x + pad;
            float width = panel.width - 2f * pad;
            float noticeHeight = Mathf.Clamp(panel.height * .07f, 20f, 32f);
            Notice = new Rect(x, panel.yMax - gap - noticeHeight, width, noticeHeight);
            Transfer = Budget = Record = Season = tabs = Rect.zero;
            if (Compact)
            {
                // The play button and every destination stay on the same page.
                columns = panel.height < 380f || panel.width >= 560f ? 4 : 2;
                float available = Notice.y - top - 2f * gap;
                float height = Mathf.Clamp(available * .30f, 40f, 84f);
                Fixture = new Rect(x, top, width, height);
                actions = new Rect(x, Fixture.yMax + gap, width, available - height);
                return;
            }

            float chipWidth = Mathf.Clamp(width * .2f, 132f, 156f);
            Record = new Rect(panel.xMax - pad - chipWidth, panel.y + 18f, chipWidth, 32f);
            Budget = new Rect(Record.x - gap - chipWidth, Record.y, chipWidth, Record.height);
            tabs = new Rect(x, top, width, 40f);

            float cardHeight = Mathf.Clamp(panel.height * .31f, 158f, 196f);
            var cards = new Rect(x, tabs.yMax + gap, width, cardHeight);
            Season = HubLayout.Cell(cards, 0, 2, 1, gap);
            Fixture = HubLayout.Cell(cards, 1, 2, 1, gap);
            float bottom = Notice.y;
            if (showTransfer && panel.height >= 600f)
            {
                Transfer = new Rect(x, bottom - 20f, width, 20f);
                bottom = Transfer.y;
            }
            columns = 3;
            actions = new Rect(x, cards.yMax + gap, width, bottom - cards.yMax - 2f * gap);
        }

        internal Rect Tab(int index) => HubLayout.Cell(tabs, index, 4, 1, gap);
        internal Rect Action(int index) => HubLayout.Cell(actions, index, columns, Compact ? 8 / columns : 2, gap);
    }
}
