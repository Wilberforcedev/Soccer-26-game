using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct SettingsLayout
    {
        internal readonly Rect Back, Previous, Next;
        internal readonly int CardsPerPage, PageCount;
        private readonly Rect body;

        internal SettingsLayout(Rect panel, float top, int count)
        {
            float inset = panel.height < 320f ? 6f : 12f;
            float width = panel.width - 2f * inset;
            float height = Mathf.Clamp(panel.height * .09f, 42f, 52f);
            var footer = new Rect(panel.x + inset, panel.yMax - height - inset, width, height);
            body = new Rect(footer.x, top, width, footer.y - top - 6f);

            CardsPerPage = Mathf.Clamp(Mathf.FloorToInt((body.height + 6f) / 94f), 1, count);
            PageCount = (count + CardsPerPage - 1) / CardsPerPage;
            float arrow = Mathf.Min(84f, width * .2f);
            Previous = new Rect(footer.x, footer.y, arrow, height);
            Next = new Rect(footer.xMax - arrow, footer.y, arrow, height);
            Back = PageCount == 1 ? footer :
                new Rect(Previous.xMax + 6f, footer.y, width - 2f * arrow - 12f, height);
        }

        internal Rect Card(int index) => HubLayout.Cell(body, index, 1, CardsPerPage, 6f);
    }
}
