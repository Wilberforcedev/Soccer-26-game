using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct FacilityLayout
    {
        internal readonly Rect Load, Body, Status, Footer, Columns;
        internal readonly int Rows, Font;
        internal readonly float Gap, LoadReserve;
        private readonly bool stacked;
        private readonly float rowHeight;

        internal FacilityLayout(Rect panel)
        {
            Gap = HubLayout.Gap(panel);
            var header = new HubHeaderLayout(panel, true, true);
            float width = header.Divider.width;
            float left = header.Divider.x;
            float loadWidth = Mathf.Clamp(width * .25f, 74f, 156f);
            Load = new Rect(header.Divider.xMax - loadWidth, header.Back.y, loadWidth, header.Back.height);
            LoadReserve = loadWidth + Gap;

            Footer = HubLayout.Footer(panel);
            float status = Mathf.Clamp(panel.height * .075f, 18f, 36f);
            Status = new Rect(left, Footer.y - Gap - status, width, status);
            Body = new Rect(left, header.BodyTop, width, Status.y - Gap - header.BodyTop);
            stacked = width < 370f && Body.height >= 218f;
            Font = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(width * .026f, panel.height * .042f)), 10, 17);

            Columns = new Rect(left, Body.y, width, Mathf.Clamp(Body.height * .094f, 18f, 32f));
            float available = Body.yMax - Columns.yMax;
            // Allow 40 pixels per tap target plus the two pixels that Row leaves between entries.
            Rows = Mathf.Clamp(Mathf.FloorToInt(available / 42f), 1, 8);
            rowHeight = available / Rows;
        }

        internal Rect Card(int index) => stacked
            ? HubLayout.Cell(Body, index, 1, 2, Gap)
            : HubLayout.Cell(Body, index, 2, 1, Gap);

        internal Rect Upgrade(int index)
        {
            var card = Card(index);
            return new Rect(card.x + Gap, card.yMax - Footer.height - Gap, card.width - 2f * Gap, Footer.height);
        }

        internal Rect Action(int index, int count) => HubLayout.Cell(Footer, index, count, 1, Gap);

        internal Rect Row(int index) =>
            new Rect(Columns.x, Columns.yMax + rowHeight * index, Columns.width, rowHeight - 2f);
    }
}
