using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct PlayerProfileLayout
    {
        internal readonly Rect Pick, Viewport, Progress, ProgressBar, Hint;
        internal readonly float PickReserve;
        internal readonly bool CompactStarter;
        private readonly Rect actions;
        private readonly float gap;

        // The identity, badges and attributes scroll together. The training
        // preview and the action it describes stay in view at every offset.
        internal readonly Rect Content, Identity, Rating, Portrait, Crest, Name, Club, Bio, BadgeTitle;
        private readonly Rect badges, stats;
        private readonly int badgeColumns, badgeRows, statColumns;

        internal PlayerProfileLayout(Rect panel, bool hasNominee, int badgeCount)
        {
            gap = panel.height < 240f ? 3f : panel.height < 300f ? 4f : 6f;
            float pad = HubLayout.Inset(panel);
            float width = panel.width - 2f * pad;
            float pickWidth = Mathf.Clamp(panel.width * .3f, 88f, 190f);
            PickReserve = pickWidth + gap;
            var header = new HubHeaderLayout(panel, true, hasNominee, PickReserve);
            // Reserve enough room for a two-digit shirt number and a long full name.
            CompactStarter = hasNominee && header.Subtitle.width < 164f;
            Pick = new Rect(header.Divider.xMax - pickWidth, header.Back.y, pickWidth, header.Back.height);

            actions = HubLayout.Footer(panel);
            float hintHeight = panel.height < 224f ? 16f : 32f;
            Hint = new Rect(actions.x, actions.y - gap - hintHeight, width, hintHeight);
            ProgressBar = new Rect(actions.x, Hint.y - 6f, width, 4f);
            float line = width < 310f ? 36f : panel.height < 300f ? 18f : 24f;
            Progress = new Rect(actions.x, ProgressBar.y - 2f - line, width, line);
            Viewport = new Rect(actions.x, header.BodyTop, width, Progress.y - gap - header.BodyTop);

            // Everything below uses coordinates local to the scroll view.
            width -= 20f;
            bool stacked = width < 350f && Viewport.height >= 124f;
            float cardHeight = stacked ? 124f : Mathf.Clamp(Viewport.height, 56f, 116f);
            Identity = new Rect(0f, 0f, width, cardHeight);
            // Keep the metadata legible when a tall panel is only just wide
            // enough to place both images beside the name.
            float iconLimit = Mathf.Min(80f, (width - 218f) / 3f);
            float size = stacked ? 48f : Mathf.Min(iconLimit, cardHeight - 12f);
            float iconY = stacked ? 6f : (cardHeight - size) * .5f;
            Rating = new Rect(6f, iconY, size, size);
            Portrait = new Rect(stacked ? (width - size) * .5f : Rating.xMax + gap, iconY, size, size);
            Crest = new Rect(width - size - 6f, iconY, size, size);
            float textX = stacked ? 6f : Portrait.xMax + gap;
            float textY = stacked ? Portrait.yMax + gap : 3f;
            float textWidth = stacked ? width - 12f : Crest.x - gap - textX;
            float textHeight = cardHeight - textY - 3f;
            float detail = Mathf.FloorToInt(textHeight * .30f);
            Name = new Rect(textX, textY, textWidth, textHeight - 2f * detail);
            Club = new Rect(textX, Name.yMax, textWidth, detail);
            Bio = new Rect(textX, Club.yMax, textWidth, detail);

            BadgeTitle = new Rect(0f, Identity.yMax + gap, width, 20f);
            // Even a player with no badges needs one cell so the row calculation has a valid divisor.
            int cells = Mathf.Max(1, badgeCount);
            badgeColumns = Mathf.Clamp(Mathf.FloorToInt(width / 98f), 1, cells);
            badgeRows = (cells + badgeColumns - 1) / badgeColumns;
            badges = new Rect(0f, BadgeTitle.yMax + 2f, width, badgeRows * (22f + gap) - gap);

            statColumns = width >= 380f && Viewport.height < 240f ? 3 : 2;
            float top = badges.yMax + gap;
            float minimum = (6 / statColumns) * (38f + gap) - gap;
            stats = new Rect(0f, top, width, Mathf.Max(minimum, Viewport.height - top));
            Content = new Rect(0f, 0f, width, stats.yMax);
        }

        internal Rect Badge(int index) => HubLayout.Cell(badges, index, badgeColumns, badgeRows, gap);
        internal Rect Stat(int index) => HubLayout.Cell(stats, index, statColumns, 6 / statColumns, gap);
        internal Rect Action(int index) => HubLayout.Cell(actions, index, 3, 1, gap);
    }
}
