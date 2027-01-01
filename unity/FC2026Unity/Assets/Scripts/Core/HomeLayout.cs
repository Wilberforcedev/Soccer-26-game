using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct HomeLayout
    {
        // Play and Career take 1.35 and 1.15 rows above three rows of shortcuts.
        private const float MenuRows = 5.5f;

        internal readonly Rect Title, Subtitle, Budget, Season, Divider, Club, Fixture;
        internal readonly Rect Play, Career;
        internal readonly bool ShowCards;
        private readonly Rect shortcuts;
        private readonly int columns;
        private readonly float gap;

        internal HomeLayout(Rect panel, bool hasFixture)
        {
            // These thresholds apply to the panel after safe area and margin adjustments.
            ShowCards = panel.width >= 680f && panel.height >= 500f;
            bool shortScreen = panel.height < 340f;
            float pad = HubLayout.Inset(panel);
            gap = HubLayout.Gap(panel);
            float x = panel.x + pad;
            float y = panel.y + (shortScreen ? 6f : pad);
            float width = panel.width - 2f * pad;
            float titleHeight = shortScreen ? 30f : ShowCards ? 42f : 36f;
            float titleWidth = shortScreen ? width * .45f : width;
            Budget = Season = Club = Fixture = Rect.zero;
            if (ShowCards)
            {
                Season = new Rect(panel.xMax - pad - 188f, y + 6f, 188f, 32f);
                Budget = new Rect(Season.x - 140f, Season.y, 132f, Season.height);
                titleWidth = Budget.x - x - gap;
            }
            Title = new Rect(x, y, titleWidth, titleHeight);
            Subtitle = shortScreen
                ? new Rect(Title.xMax + gap, y, width - titleWidth - gap, titleHeight)
                : new Rect(x, Title.yMax, width, 22f);
            Divider = new Rect(x, Subtitle.yMax + (shortScreen ? 2f : 10f), width, 1f);

            float top = Divider.yMax + (ShowCards ? 14f : gap);
            float bottom = panel.yMax - (shortScreen ? 6f : pad);
            float height = bottom - top;
            float menuWidth = width;
            if (ShowCards)
            {
                menuWidth = width * .51f;
                // Without an upcoming fixture the club card fills the entire column.
                float clubHeight = hasFixture ? (height - 10f) * .59f : height;
                Club = new Rect(x + menuWidth + 14f, top, width - menuWidth - 14f, clubHeight);
                if (hasFixture)
                    Fixture = new Rect(Club.x, Club.yMax + 10f, Club.width, height - clubHeight - 10f);
            }
            else if (panel.height > panel.width)
            {
                // Reserve the menu first so both team rows can fit without shrinking a tap below 40px.
                float menuHeight = MenuRows * 40f + 4f * gap;
                float rowHeight = Mathf.Min(88f, (height - menuHeight) * .5f - gap);
                if (rowHeight >= 52f)
                {
                    Club = new Rect(x, top, width, rowHeight);
                    top = Club.yMax + gap;
                    if (hasFixture)
                    {
                        Fixture = new Rect(x, top, width, rowHeight);
                        top = Fixture.yMax + gap;
                    }
                    height = bottom - top;
                }
            }

            // On the shortest landscape screens, trading a row for an extra
            // column keeps the last two buttons clear of the kit and market.
            columns = height < 182f && menuWidth >= 300f ? 3 : 2;
            if (shortScreen && menuWidth >= 300f)
            {
                int rows = 1 + 6 / columns;
                float rowHeight = (height - gap * (rows - 1)) / rows;
                var first = new Rect(x, top, menuWidth, rowHeight);
                Play = HubLayout.Cell(first, 0, 2, 1, gap);
                Career = HubLayout.Cell(first, 1, 2, 1, gap);
            }
            else
            {
                float unit = (height - 4f * gap) / MenuRows;
                Play = new Rect(x, top, menuWidth, unit * 1.35f);
                Career = new Rect(x, Play.yMax + gap, menuWidth, unit * 1.15f);
            }
            float shortcutsY = Career.yMax + gap;
            shortcuts = new Rect(x, shortcutsY, menuWidth, bottom - shortcutsY);
        }

        internal Rect Shortcut(int index) => HubLayout.Cell(shortcuts, index, columns, 6 / columns, gap);
    }

    internal readonly struct HomeTeamRow
    {
        internal readonly Rect Crest, Caption, Name;

        internal HomeTeamRow(Rect row)
        {
            float size = Mathf.Min(52f, row.height - 16f);
            Crest = new Rect(row.x + 8f, row.center.y - size * .5f, size, size);
            float x = Crest.xMax + 10f;
            float width = row.xMax - x - 8f;
            float height = Mathf.Min(48f, row.height - 12f);
            Caption = new Rect(x, row.center.y - height * .5f, width, 18f);
            Name = new Rect(x, Caption.yMax, width, height - Caption.height);
        }
    }
}
