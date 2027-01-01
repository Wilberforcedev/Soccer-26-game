using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct CompetitionLayout
    {
        internal readonly Rect Body, MenuContent;
        internal readonly float Gap;
        private readonly bool paired;
        private readonly float honourHeight;

        internal CompetitionLayout(Rect panel, float top)
        {
            float inset = HubLayout.Inset(panel);
            Gap = HubLayout.Gap(panel);
            Body = new Rect(panel.x + inset, top, panel.width - 2f * inset, panel.yMax - inset - top);
            paired = Body.width >= 320f && Body.height < 5f * 48f + 4f * Gap;
            int rows = paired ? 3 : 5;
            MenuContent = ScrollContent(Body, Mathf.Max(Body.height, rows * 40f + (rows - 1) * Gap));
            honourHeight = Mathf.Clamp(panel.height * .09f, 42f, 60f);
        }

        // A full-width reports button and two pairs of destinations fit on a
        // short landscape screen. Scroll only if a row would be too small to tap.
        internal Rect MenuItem(int index)
        {
            if (!paired)
                return HubLayout.Cell(MenuContent, index, 1, 5, Gap);
            if (index == 0)
                return HubLayout.Cell(MenuContent, 0, 1, 3, Gap);
            // Reports occupies both cells in the first row, so menu item 1 starts at cell 2.
            return HubLayout.Cell(MenuContent, index + 1, 2, 3, Gap);
        }

        internal Rect Round(int index) => HubLayout.Cell(Body, index, 1, CareerCupSystem.Rounds, Gap);

        internal Rect Honours(int count) => ScrollContent(Body,
            Mathf.Max(0f, count * (honourHeight + Gap) - Gap));

        internal Rect Honour(Rect content, int index) =>
            new Rect(0f, index * (honourHeight + Gap), content.width, honourHeight);

        internal static Rect ScrollContent(Rect viewport, float height) =>
            new Rect(0f, 0f, viewport.width - (height > viewport.height ? 22f : 0f), height);
    }

    internal readonly struct CupRoundLayout
    {
        internal readonly Rect Round, Opponent, Score;
        internal readonly bool ShortName;

        internal CupRoundLayout(Rect row, bool played)
        {
            float pad = row.width < 450f ? 6f : 12f;
            float width = row.width - 2f * pad;
            bool stacked = row.height >= 56f && row.width < 450f;
            ShortName = !stacked && row.width < 450f;
            float height = stacked ? row.height * .5f : row.height;
            float scoreWidth = played ? Mathf.Clamp(width * .24f, 110f, 174f) : 0f;
            Score = new Rect(row.xMax - pad - scoreWidth, row.y, scoreWidth, height);
            float left = row.x + pad;
            float right = Score.x - (played ? 4f : 0f);
            if (stacked)
            {
                Round = new Rect(left, row.y, right - left, height);
                Opponent = new Rect(left, Round.yMax, width, height);
            }
            else
            {
                Round = new Rect(left, row.y, ShortName ? 52f : width * .28f, height);
                Opponent = new Rect(Round.xMax + 4f, row.y, right - Round.xMax - 4f, height);
            }
        }
    }

    internal readonly struct LeagueTableLayout
    {
        internal readonly Rect Header, Viewport, Content;
        internal readonly int TabCount;
        internal readonly bool Compact;
        private readonly Rect tabs;
        private readonly float rowHeight, gap;

        internal LeagueTableLayout(CompetitionLayout layout, int clubs, bool divisions, bool history)
        {
            var area = layout.Body;
            gap = layout.Gap;
            TabCount = divisions ? (history ? 4 : 2) : 0;
            float height = Mathf.Clamp(area.height * .1f, 40f, 52f);
            tabs = new Rect(area.x, area.y, area.width, height);
            float top = TabCount > 0 ? tabs.yMax + gap : area.y;
            float headerHeight = Mathf.Clamp(area.height * .055f, 22f, 30f);
            float start = top + headerHeight;
            Viewport = new Rect(area.x, start, area.width, area.yMax - start);
            Compact = area.width < 410f;
            float fit = Mathf.FloorToInt(Viewport.height / Mathf.Max(clubs, 1));
            rowHeight = Compact ? 44f : Mathf.Clamp(fit, 24f, 34f);
            Content = CompetitionLayout.ScrollContent(Viewport, clubs * rowHeight);
            // Match the header to the usable table width, which shrinks when the scrollbar appears.
            Header = new Rect(area.x, top, Content.width, headerHeight);
        }

        internal Rect Tab(int index) => HubLayout.Cell(tabs, index, TabCount, 1, gap);
        internal Rect Row(int index) => new Rect(0f, index * rowHeight, Content.width, rowHeight);

        // Columns share the same widths in screen coordinates (header)
        // and local scroll coordinates (standings).
        internal Rect Cell(Rect row, int column)
        {
            float height = Compact ? 22f : row.height;
            float nameWidth = (row.width - 76f) * (Compact ? 1f : .48f);
            float left = row.x + 32f;
            if (column == 0)
                return new Rect(row.x + 6f, row.y, 26f, height);
            if (column == 1)
                return new Rect(left, row.y, nameWidth, height);
            if (column == 7)
                return new Rect(row.xMax - 44f, row.y, 44f, height);

            // On narrow phones all five form statistics sit below the club name.
            var stats = Compact
                ? new Rect(left, row.y + height, row.width - 32f, height)
                : new Rect(left + nameWidth, row.y, row.width - 76f - nameWidth, height);
            return HubLayout.Cell(stats, column - 2, 5, 1, 1f);
        }
    }
}
