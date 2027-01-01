using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct KitRoomLayout
    {
        internal readonly Rect Preview, Shirt, SlotName, PaletteName;
        private readonly Rect tabs, palettes, colours;
        private readonly int slotCount, columns, rows;
        private readonly float gap;

        internal KitRoomLayout(Rect panel, float top, int slotCount, int paletteCount)
        {
            this.slotCount = slotCount;
            gap = HubLayout.Gap(panel);
            float inset = HubLayout.Inset(panel);
            float width = panel.width - 2f * inset;
            tabs = new Rect(panel.x + inset, top, width, Mathf.Clamp(panel.height * .085f, 40f, 52f));

            // A short phone can fit two rows of palettes beside the shirt.
            // Taller screens keep the preview above the colour choices.
            float y = tabs.yMax + gap;
            float height = panel.yMax - inset - y;
            bool beside = height < 215f;
            rows = !beside && (width + gap) / paletteCount >= 100f ? 1 : 2;
            // Round up so an odd number of palettes still leaves a cell for the final colour.
            columns = (paletteCount + rows - 1) / rows;
            if (beside)
            {
                float previewWidth = Mathf.Max(160f, width * .44f);
                Preview = new Rect(tabs.x, y, previewWidth, height);
                palettes = new Rect(Preview.xMax + gap, y, width - previewWidth - gap, height);
            }
            else
            {
                float rowHeight = Mathf.Clamp(height * .18f, 54f, 80f);
                float previewHeight = height - rows * (rowHeight + gap);
                Preview = new Rect(tabs.x, y, width, previewHeight);
                palettes = new Rect(tabs.x, Preview.yMax + gap, width, height - previewHeight - gap);
            }

            float left = Preview.width * .44f;
            float size = Mathf.Min(left - 2f * gap, Preview.height - 2f * gap);
            Shirt = new Rect(Preview.x + (left - size) * .5f, Preview.center.y - size * .5f, size, size);
            float infoX = Preview.x + left;
            float infoWidth = Preview.width - left - gap;
            float infoHeight = Mathf.Min(180f, Preview.height - 2f * gap);
            float infoY = Preview.center.y - infoHeight * .5f;
            SlotName = new Rect(infoX, infoY, infoWidth, infoHeight * .2f);
            PaletteName = new Rect(infoX, SlotName.yMax, infoWidth, infoHeight * .35f);
            colours = new Rect(infoX, PaletteName.yMax + gap, infoWidth, infoHeight * .45f - gap);
        }

        internal Rect Tab(int index) => HubLayout.Cell(tabs, index, slotCount, 1, gap);
        internal Rect Colour(int index) => HubLayout.Cell(colours, index, 1, 2, 0f);
        internal KitPaletteLayout Palette(int index) =>
            new KitPaletteLayout(HubLayout.Cell(palettes, index, columns, rows, gap));
    }

    internal readonly struct KitPaletteLayout
    {
        internal readonly Rect Card, Primary, Secondary, Label, Marker;

        internal KitPaletteLayout(Rect card)
        {
            Card = card;
            // Reserve two lines for names such as CLUB COLORS on narrow buttons.
            float height = Mathf.Clamp(card.height - 34f, 8f, 26f);
            var samples = new Rect(card.x + 4f, card.y + 3f, card.width - 8f, height);
            Primary = HubLayout.Cell(samples, 0, 2, 1, 3f);
            Secondary = HubLayout.Cell(samples, 1, 2, 1, 3f);
            Marker = new Rect(card.x + 6f, card.yMax - 3f, card.width - 12f, 2f);
            Label = new Rect(card.x + 2f, samples.yMax, card.width - 4f, Marker.y - samples.yMax);
        }
    }
}
