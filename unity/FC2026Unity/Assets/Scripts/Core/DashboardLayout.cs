using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct DashboardLayout
    {
        internal readonly Rect Budget, Record, Season, Fixture, Transfer, Notice;
        internal readonly DashboardFormLayout Form;
        internal readonly bool Compact;
        private readonly Rect actions;
        private readonly int columns;
        private readonly float gap;

        internal DashboardLayout(Rect panel, float top, bool showTransfer, int reportCount = 0)
        {
            Compact = panel.width < 680f || panel.height < 470f;
            gap = HubLayout.Gap(panel);
            float pad = HubLayout.Inset(panel);
            float x = panel.x + pad;
            float width = panel.width - 2f * pad;
            float noticeHeight = Mathf.Clamp(panel.height * .07f, 20f, 32f);
            Notice = new Rect(x, panel.yMax - gap - noticeHeight, width, noticeHeight);
            Transfer = Budget = Record = Season = Rect.zero;
            Form = default;
            float formHeight = Mathf.Clamp(panel.height * .065f, 26f, 36f);
            if (Compact)
            {
                // The play button and every destination stay on the same page.
                columns = panel.height < 380f || panel.width >= 560f ? 4 : 2;
                float available = Notice.y - top - 2f * gap;
                int rows = 8 / columns;
                float gridHeight = rows * 40f + (rows - 1) * gap;
                // Short landscape screens can share the fixture row without losing a button row.
                bool besidePlay = reportCount > 0 && available < gridHeight + 40f + gap + formHeight;
                if (reportCount > 0 && !besidePlay)
                    available -= gap + formHeight;
                float height = Mathf.Clamp(available * .30f, 40f, 84f);
                if (reportCount > 0)
                    height = Mathf.Clamp(available - gridHeight, 40f, height);

                float formWidth = Mathf.Min(width * .5f, 224f);
                Fixture = new Rect(x, top, besidePlay ? width - formWidth - gap : width, height);
                float gridTop = Fixture.yMax + gap;
                if (besidePlay)
                    Form = new DashboardFormLayout(new Rect(Fixture.xMax + gap, top, formWidth, height), reportCount);
                else if (reportCount > 0)
                {
                    Form = new DashboardFormLayout(new Rect(x, gridTop, width, formHeight), reportCount);
                    gridTop = Form.Bounds.yMax + gap;
                }
                actions = new Rect(x, gridTop, width, available - height);
                return;
            }

            float chipWidth = Mathf.Clamp(width * .2f, 132f, 156f);
            Record = new Rect(panel.xMax - pad - chipWidth, panel.y + 18f, chipWidth, 32f);
            Budget = new Rect(Record.x - gap - chipWidth, Record.y, chipWidth, Record.height);

            float cardHeight = Mathf.Clamp(panel.height * .31f, 158f, 196f);
            var cards = new Rect(x, top, width, cardHeight);
            Season = HubLayout.Cell(cards, 0, 2, 1, gap);
            Fixture = HubLayout.Cell(cards, 1, 2, 1, gap);
            float bottom = Notice.y;
            // The transfer summary takes its space from the action grid. Short panels keep that space
            // for the buttons.
            if (showTransfer && panel.height >= 600f)
            {
                Transfer = new Rect(x, bottom - 20f, width, 20f);
                bottom = Transfer.y;
            }
            columns = 4;
            float actionsTop = cards.yMax + gap;
            if (reportCount > 0)
            {
                Form = new DashboardFormLayout(new Rect(x, actionsTop, width, formHeight), reportCount);
                actionsTop = Form.Bounds.yMax + gap;
            }
            actions = new Rect(x, actionsTop, width, bottom - actionsTop - gap);
        }

        internal Rect Action(int index) => HubLayout.Cell(actions, index, columns, 8 / columns, gap);
    }

    internal readonly struct DashboardFormLayout
    {
        internal readonly Rect Bounds, Label;
        internal readonly int Count;
        private readonly Rect badges;
        private readonly float gap;

        internal DashboardFormLayout(Rect area, int reportCount)
        {
            Bounds = area;
            Count = Mathf.Min(5, reportCount);
            gap = area.width < 220f ? 2f : 6f;
            float labelWidth = area.width < 220f ? 36f : 54f;
            float step = Mathf.Min(46f, (area.width - labelWidth) / Count);
            float x = area.center.x - (labelWidth + step * Count) * .5f;
            float height = Mathf.Min(36f, area.height);
            Label = new Rect(x, area.center.y - height * .5f, labelWidth, height);
            badges = new Rect(Label.xMax + gap, Label.y, step * Count - gap, height);
        }

        // Reports are saved newest first. Place report zero at the right edge without reordering the archive.
        internal Rect Badge(int reportIndex) => HubLayout.Cell(badges, Count - 1 - reportIndex, Count, 1, gap);
    }
}
