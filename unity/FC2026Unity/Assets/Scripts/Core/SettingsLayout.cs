using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct SettingsLayout
    {
        internal readonly Rect Page, Previous, Next;
        internal readonly int CardsPerPage, PageCount;
        private readonly Rect body;
        private readonly float gap;

        internal SettingsLayout(Rect panel, float top, int count)
        {
            gap = HubLayout.Gap(panel);
            float inset = HubLayout.Inset(panel);
            float width = panel.width - 2f * inset;
            float bottom = panel.yMax - gap;
            float step = 88f + gap;
            Page = Previous = Next = Rect.zero;
            // The last card needs no trailing gap. Counting one would add a pager when the cards fit
            // exactly.
            if (bottom - top + gap < count * step)
            {
                float height = Mathf.Clamp(panel.height * .09f, 42f, 52f);
                float arrow = Mathf.Min(84f, width * .2f);
                Previous = new Rect(panel.x + inset, bottom - height, arrow, height);
                Next = new Rect(panel.xMax - inset - arrow, Previous.y, arrow, height);
                Page = new Rect(Previous.xMax, Previous.y, width - 2f * arrow, height);
                bottom = Previous.y - gap;
            }
            body = new Rect(panel.x + inset, top, width, bottom - top);
            CardsPerPage = Mathf.Clamp(Mathf.FloorToInt((body.height + gap) / step), 1, count);
            PageCount = (count + CardsPerPage - 1) / CardsPerPage;
        }

        internal Rect Card(int index) => HubLayout.Cell(body, index, 1, CardsPerPage, gap);
    }
}
