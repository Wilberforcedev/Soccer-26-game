using UnityEngine;

namespace FC2026.Core
{
    // The price, confirmation and page controls stay outside the changing
    // content area, including on short landscape screens.
    internal readonly struct FacilityLayout
    {
        internal readonly Rect Title, Balance, Body, Status, Footer, Columns;
        internal readonly int Rows, Font;
        internal readonly float Gap;
        private readonly float rowHeight;

        internal FacilityLayout(Rect panel)
        {
            Gap = Mathf.Clamp(panel.height * .016f, 4f, 9f);
            float pad = Gap * 2f;
            float width = panel.width - pad * 2f;
            float left = panel.x + pad;
            float height = Mathf.Max(40f, panel.height * .11f);
            Title = new Rect(left, panel.y + pad, width * .47f, height);
            Balance = new Rect(Title.xMax, Title.y, width - Title.width, height);
            float button = Mathf.Clamp(panel.height * .11f, 40f, 56f);
            Footer = new Rect(left, panel.yMax - pad - button, width, button);
            float status = Mathf.Max(24f, panel.height * .08f);
            Status = new Rect(left, Footer.y - Gap - status, width, status);
            Body = new Rect(left, Title.yMax + Gap, width, Status.y - Title.yMax - Gap * 2f);
            Font = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(width * .022f, panel.height * .04f)), 10, 17);

            Columns = new Rect(left, Body.y, width, Mathf.Max(21f, Body.height * .094f));
            float available = Body.yMax - Columns.yMax;
            Rows = Mathf.Clamp(Mathf.FloorToInt(available / 42f), 1, 8);
            rowHeight = available / Rows;
        }

        internal Rect Card(int index)
        {
            float width = (Body.width - Gap * 2f) * .5f;
            return new Rect(Body.x + index * (width + Gap * 2f), Body.y, width, Body.height);
        }

        internal Rect Upgrade(int index)
        {
            var card = Card(index);
            return new Rect(card.x + Gap * 2f, card.yMax - Footer.height - Gap * 2f,
                card.width - Gap * 4f, Footer.height);
        }

        internal Rect Action(int index, int count)
        {
            float width = (Footer.width - Gap * (count - 1)) / count;
            return new Rect(Footer.x + (width + Gap) * index, Footer.y, width, Footer.height);
        }

        internal Rect Row(int index) =>
            new Rect(Columns.x, Columns.yMax + rowHeight * index, Columns.width, rowHeight - 2f);
    }
}
