using UnityEngine;

namespace FC2026.Core
{
    // Keep navigation fixed while the list scrolls. Only the list items use local coordinates.
    internal readonly struct ClubBrowserLayout
    {
        private const float Scrollbar = 22f;
        private const float LongTabWidth = 90f;
        internal readonly Rect Viewport, Back, Hint;
        private readonly Rect tabs;
        private readonly int tabColumns, columns;
        private readonly float gap, rowHeight;
        private float ContentWidth => Viewport.width - Scrollbar;

        internal ClubBrowserLayout(Rect panel, float top, bool countries)
        {
            gap = Mathf.Clamp(panel.height * .014f, 4f, 8f);
            float inset = Mathf.Min(2f * gap, panel.width * .035f);
            float left = panel.x + inset;
            float width = panel.width - 2f * inset;
            float buttonHeight = Mathf.Clamp(panel.height * .09f, 40f, 60f);
            float bottom = panel.yMax - inset - buttonHeight;
            float backWidth = countries ? width * .55f : Mathf.Clamp(width * .25f, 84f, 154f);
            Back = new Rect(countries ? left + width - backWidth : left, bottom, backWidth, buttonHeight);
            Hint = new Rect(countries ? left : Back.xMax + gap, bottom, width - backWidth - gap, buttonHeight);

            tabColumns = countries && width - 5f * gap >= 2f * LongTabWidth + 4f * 50f ? 6 : 3;
            int tabRows = countries && tabColumns == 3 ? 2 : 1;
            tabs = new Rect(left, top, width, Mathf.Clamp(panel.height * .07f, 40f, 48f));
            float listTop = top + tabRows * (tabs.height + gap);
            Viewport = new Rect(left, listTop, width, bottom - gap - listTop);

            float minWidth = countries ? 156f : 204f;
            columns = Mathf.Clamp(Mathf.FloorToInt((width - Scrollbar + gap) / (minWidth + gap)), 1, countries ? 4 : 2);
            rowHeight = Mathf.Clamp(panel.height * .09f, countries ? 42f : 48f, 62f);
        }

        internal Rect Tab(int index)
        {
            float space = tabs.width - (tabColumns - 1) * gap;
            float width = space / tabColumns;
            float x = tabs.x + (index % tabColumns) * (width + gap);
            // CONMEBOL and CONCACAF need more room than the four short names.
            if (tabColumns == 6 && width < LongTabWidth)
            {
                float shortWidth = (space - 2f * LongTabWidth) / 4f;
                float extra = LongTabWidth - shortWidth;
                x = tabs.x + index * (shortWidth + gap) + Mathf.Clamp(index - 1, 0, 2) * extra;
                width = index == 1 || index == 2 ? LongTabWidth : shortWidth;
            }
            return new Rect(x, tabs.y + (index / tabColumns) * (tabs.height + gap), width, tabs.height);
        }

        internal Rect Content(int count)
        {
            int rows = (count + columns - 1) / columns;
            return new Rect(0f, 0f, ContentWidth, Mathf.Max(0f, rows * (rowHeight + gap) - gap));
        }

        internal Rect Item(int index)
        {
            float width = (ContentWidth - gap * (columns - 1)) / columns;
            return new Rect(index % columns * (width + gap), index / columns * (rowHeight + gap), width, rowHeight);
        }
    }

    internal readonly struct ClubConfirmationLayout
    {
        internal readonly Rect Card, Crest, Club, League, Divider, Warning, Replace, Cancel;

        internal ClubConfirmationLayout(Rect panel, float top)
        {
            float gap = Mathf.Clamp(panel.height * .017f, 4f, 10f);
            float inset = Mathf.Min(2f * gap, panel.width * .04f);
            float width = panel.width - 2f * inset;
            float height = Mathf.Clamp(panel.height * .1f, 44f, 66f);
            var footer = new Rect(panel.x + inset, panel.yMax - inset - height, width, height);
            Replace = HubLayout.Cell(footer, 0, 2, 1, gap);
            Cancel = HubLayout.Cell(footer, 1, 2, 1, gap);

            float available = Replace.y - gap - top;
            float cardHeight = Mathf.Min(available, 280f);
            Card = new Rect(Replace.x, top + (available - cardHeight) * .5f, width, cardHeight);
            float pad = Mathf.Min(inset, cardHeight * .08f);
            float size = Mathf.Min(cardHeight * .38f, Mathf.Min(width * .18f, 78f));
            Crest = new Rect(Card.x + pad, Card.y + (cardHeight * .59f - size) * .5f, size, size);
            float x = Crest.xMax + gap;
            float textWidth = Card.xMax - pad - x;
            Club = new Rect(x, Card.y + pad, textWidth, cardHeight * .24f);
            League = new Rect(x, Club.yMax, textWidth, cardHeight * .22f);
            Divider = new Rect(Crest.x, Card.y + cardHeight * .59f, width - 2f * pad, 1f);
            Warning = new Rect(Divider.x, Divider.yMax + gap, Divider.width, Card.yMax - pad - Divider.yMax - gap);
        }
    }
}
