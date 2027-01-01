using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct NationsLayout
    {
        internal readonly Rect Body, Status, Footer, Hero, Cancel, Confirm;
        internal readonly bool Stacked;
        internal readonly float PlayerHeight, PlayerWidth;
        private readonly float gap, rowGap, headingHeight;
        private readonly int columns, rows;

        internal NationsLayout(Rect panel, float top, int actions)
        {
            float inset = HubLayout.Inset(panel);
            gap = HubLayout.Gap(panel);
            float width = panel.width - 2f * inset;
            float x = panel.x + inset;
            // Stacking the two lists cuts their height in half. Keep them side by side on short
            // screens to leave room for a player below each heading.
            Stacked = width < 350f && panel.height >= 320f;
            rows = Stacked && actions == 4 ? 2 : 1;
            columns = actions / rows;
            float button = HubLayout.ActionHeight(panel);
            float height = rows * button + (rows - 1) * gap;
            Footer = new Rect(x, panel.yMax - gap - height, width, height);
            float status = Mathf.Clamp(panel.height * .06f, 18f, 30f);
            Status = new Rect(x, Footer.y - gap - status, width, status);
            Body = new Rect(x, top, width, Status.y - gap - top);
            Hero = new Rect(x, top, width, Body.height * .38f);
            rowGap = Body.height < 140f ? 2f : gap;
            // Leave space for Unity's vertical scrollbar in both lists.
            PlayerWidth = (Stacked ? width : (width - gap) * .5f) - 20f;
            PlayerHeight = Mathf.Clamp(panel.height * .1f, 44f, 60f);
            headingHeight = Mathf.Clamp(panel.height * .055f, 20f, 32f);

            // A second tap on Simulate should cancel, never save a result.
            float confirmWidth = (width - (Stacked ? gap : 3f * gap)) / (Stacked ? 2 : 4);
            Confirm = new Rect(Footer.xMax - confirmWidth, Footer.yMax - button, confirmWidth, button);
            Cancel = new Rect(x, Confirm.y, width - confirmWidth - gap, button);
        }

        internal Rect Action(int index) => HubLayout.Cell(Footer, index, columns, rows, gap);

        internal Rect Stage(int index)
        {
            var list = new Rect(Body.x, Hero.yMax + rowGap, Body.width, Body.yMax - Hero.yMax - rowGap);
            return HubLayout.Cell(list, index, 1, CareerNationsCup.Rounds, rowGap);
        }

        internal Rect Tie(int index, int count) => HubLayout.Cell(Body, index, 1, count, rowGap);

        internal Rect PlayerRow(int index) => new(0f, index * PlayerHeight, PlayerWidth, PlayerHeight - 2f);

        private Rect Players(bool candidates) => HubLayout.Cell(Body, candidates ? 1 : 0,
            Stacked ? 1 : 2, Stacked ? 2 : 1, gap);

        internal Rect ListHeading(bool candidates)
        {
            var area = Players(candidates);
            return new Rect(area.x, area.y, area.width, headingHeight);
        }

        internal Rect ListViewport(bool candidates)
        {
            var area = Players(candidates);
            return new Rect(area.x, area.y + headingHeight, area.width, area.height - headingHeight);
        }
    }

    internal readonly struct CallUpRow
    {
        internal readonly Rect Portrait, Name, Detail, Rating;

        internal CallUpRow(Rect row)
        {
            // Preserve the name, position and rating before adding a portrait.
            float size = row.width < 185f ? 0f : Mathf.Min(row.height - 8f, row.width * .16f);
            Portrait = new Rect(row.x + 4f, row.center.y - size * .5f, size, size);
            float left = Portrait.xMax + 4f;
            Rating = new Rect(row.xMax - 34f, row.y, 32f, row.height);
            Name = new Rect(left, row.y, Rating.x - left, row.height * .52f);
            Detail = new Rect(left, Name.yMax, Name.width, row.yMax - Name.yMax);
        }
    }
}
