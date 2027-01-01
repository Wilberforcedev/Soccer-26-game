using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct TransferLayout
    {
        internal readonly Rect Toolbar, List, Notice, Back, Review;
        internal readonly ConfederationTabs Confederations;
        internal readonly bool CycleRegions;
        private readonly Rect tabs;
        private readonly float gap;

        internal TransferLayout(Rect panel, float top, bool countries = false)
        {
            gap = Mathf.Clamp(panel.height * .014f, 4f, 8f);
            float inset = gap * 2f;
            float width = panel.width - 2f * inset;
            float height = panel.height < 280f ? 36f : Mathf.Clamp(panel.height * .075f, 40f, 48f);
            tabs = new Rect(panel.x + inset, top, width, height);
            Toolbar = new Rect(tabs.x, tabs.yMax + gap, width, height);
            Confederations = new ConfederationTabs(Toolbar, gap);

            float bottom = panel.yMax - gap;
            Back = Rect.zero;
            if (panel.height >= 440f)
            {
                Back = new Rect(tabs.x, bottom - height, width, height);
                bottom = Back.y - gap;
            }

            float noticeHeight = Mathf.Clamp(panel.height * .06f, 18f, 32f);
            Notice = new Rect(tabs.x, bottom - noticeHeight, width, noticeHeight);
            // With both a notch and a short screen, two rows of region
            // buttons would leave less than one country visible.
            CycleRegions = countries && Notice.y - Confederations.Bottom - 2f * gap < 40f;
            float listTop = (countries && !CycleRegions ? Confederations.Bottom : Toolbar.yMax) + gap;
            List = new Rect(tabs.x, listTop, width, Notice.y - listTop - gap);

            // Confirm and Cancel use the old tab row, away from the card or
            // contract action that opened the review, even on a double tap.
            Review = new Rect(tabs.x, Toolbar.y, width, panel.yMax - gap - Toolbar.y);
        }

        internal Rect Tab(int index) => HubLayout.Cell(tabs, index, 3, 1, gap);
        internal Rect Option(int index, int count) => HubLayout.Cell(Toolbar, index, count, 1, gap);
        internal Rect Decision(int index) => HubLayout.Cell(tabs, index, 2, 1, gap);
    }

    internal readonly struct TransferGridLayout
    {
        internal readonly Rect Content;
        internal readonly bool Compact;
        private readonly int columns;
        private readonly float step, width, height;

        internal TransferGridLayout(Rect viewport, int count, bool players = true)
        {
            Compact = viewport.height < 124f || !players;
            float available = viewport.width - 22f;
            float minimum = !players ? 164f : Compact ? 320f : 165f;
            columns = Mathf.Clamp(Mathf.FloorToInt((available + 6f) / (minimum + 6f)), 1, 4);
            width = (available - 6f * (columns - 1)) / columns;
            float preferred = !players ? 48f : Compact ? 64f : 138f;
            height = Mathf.Min(preferred, viewport.height);
            step = height + 6f;
            int rows = (count + columns - 1) / columns;
            Content = new Rect(0f, 0f, available, Mathf.Max(0f, rows * step - 6f));
        }

        internal Rect Item(int index) =>
            new Rect(index % columns * (width + 6f), index / columns * step, width, height);

        internal int FirstVisible(float scroll) => Mathf.Max(0, Mathf.FloorToInt(scroll / step)) * columns;
        internal int EndVisible(float bottom) => Mathf.CeilToInt(bottom / step) * columns;
    }

    internal readonly struct TransferCardLayout
    {
        internal readonly Rect Portrait, Rating, Position, Name, Detail, Price;

        internal TransferCardLayout(Rect card, bool compact)
        {
            float pad = compact ? 4f : 8f;
            float size = compact ? card.height - 2f * pad : 44f;
            Portrait = new Rect(card.x + pad, card.y + pad, size, size);
            float left = Portrait.xMax + 6f;
            float width = card.xMax - pad - left;
            if (compact)
            {
                float half = size * .5f;
                float stats = Mathf.Min(width * .26f, 84f);
                Rating = new Rect(left, Portrait.y, stats, half);
                Position = new Rect(left, Rating.yMax, stats, half);
                Name = new Rect(Rating.xMax + 4f, Portrait.y, width - stats - 4f, half);
                Detail = new Rect(Name.x, Position.y, Name.width * .55f, half);
                Price = new Rect(Detail.xMax, Detail.y, Name.width - Detail.width, half);
                return;
            }

            Rating = new Rect(left, Portrait.y, width, 24f);
            Position = new Rect(left, Rating.yMax, width, 20f);
            var lines = new Rect(Portrait.x, Portrait.yMax + 4f,
                card.width - pad * 2f, card.yMax - pad - Portrait.yMax - 4f);
            Name = HubLayout.Cell(lines, 0, 1, 3, 1f);
            Detail = HubLayout.Cell(lines, 1, 1, 3, 1f);
            Price = HubLayout.Cell(lines, 2, 1, 3, 1f);
        }
    }

    internal readonly struct TransferTermsLayout
    {
        internal readonly Rect Card, Portrait, Attack, Defence;
        private readonly Rect lines;

        internal TransferTermsLayout(Rect area)
        {
            float height = Mathf.Min(area.height, 340f);
            Card = new Rect(area.x, area.y + (area.height - height) * .5f, area.width, height);
            float pad = height >= 210f ? 12f : 4f;
            float left = Card.x + pad;
            float top = Card.y + pad;
            Portrait = Attack = Defence = Rect.zero;
            if (height >= 210f)
            {
                float size = Mathf.Clamp(height * .25f, 50f, 80f);
                Portrait = new Rect(left, top, size, size);
                float x = Portrait.xMax + 8f;
                Attack = new Rect(x, top, Card.xMax - pad - x, size * .5f);
                Defence = new Rect(x, Attack.yMax, Attack.width, Attack.height);
                top = Portrait.yMax + 6f;
            }
            lines = new Rect(left, top, Card.width - 2f * pad, Card.yMax - pad - top);
        }

        internal Rect Line(int index) => HubLayout.Cell(lines, index, 1, 5, 1f);
    }
}
