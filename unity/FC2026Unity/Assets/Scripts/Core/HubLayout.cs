using UnityEngine;

namespace FC2026.Core
{
    internal static class HubLayout
    {
        internal static Rect Cell(Rect area, int index, int columns, int rows, float gap)
        {
            float width = (area.width - (columns - 1) * gap) / columns;
            float height = (area.height - (rows - 1) * gap) / rows;
            return new Rect(area.x + index % columns * (width + gap),
                area.y + index / columns * (height + gap), width, height);
        }
    }

    internal readonly struct HubHeaderLayout
    {
        internal readonly Rect Back, Title, Subtitle, Divider;
        internal readonly float BodyTop;

        internal HubHeaderLayout(Rect panel, bool showBack, bool hasSubtitle, float rightReserve = 0f)
        {
            bool compact = panel.height < 375f;
            float inset = panel.width < 400f ? 10f : 16f;
            float top = panel.y + (compact ? 6f : 12f);
            float side = Mathf.Clamp(panel.height * .075f, 40f, 46f);
            Back = new Rect(panel.x + inset, top, side, side);
            float x = showBack ? Back.xMax + 8f : Back.x;
            float width = panel.xMax - inset - rightReserve - x;
            float title = Mathf.Clamp(panel.height * .055f, 24f, 36f);
            float subtitle = hasSubtitle ? (compact ? 16f : 20f) : 0f;
            float height = Mathf.Max(side, title + subtitle);
            Title = new Rect(x, top, width, height - subtitle);
            Subtitle = new Rect(x, Title.yMax, width, subtitle);
            Divider = new Rect(Back.x, top + height + (compact ? 4f : 6f), panel.width - 2f * inset, 1f);
            BodyTop = Divider.y + (compact ? 8f : 10f);
        }
    }
}
