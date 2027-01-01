using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct SquadLayout
    {
        internal readonly Rect Rating, FormationLabel, MentalityLabel, Body;
        internal readonly bool SingleRow, CanShowPitch;
        private readonly Rect formations, mentalities, footer;
        private readonly float gap;

        internal SquadLayout(Rect panel, float top)
        {
            gap = HubLayout.Gap(panel);
            float pad = HubLayout.Inset(panel);
            float left = panel.x + pad;
            float width = panel.width - 2f * pad;
            float chip = Mathf.Clamp(width * .17f, 66f, 132f);
            Rating = new Rect(panel.xMax - chip - pad, panel.y + 12f, chip, 32f);

            float tabHeight = Mathf.Clamp(panel.height * .07f, 40f, 48f);
            SingleRow = panel.height < 250f;
            if (SingleRow)
            {
                // Keep the selected style's full name in the header.
                float groupWidth = (width - 2f * gap) * .56f;
                formations = new Rect(left, top, groupWidth, tabHeight);
                mentalities = new Rect(formations.xMax + 2f * gap, top, width - groupWidth - 2f * gap, tabHeight);
                FormationLabel = MentalityLabel = Rect.zero;
            }
            else
            {
                float labels = width >= 410f ? Mathf.Min(120f, width * .22f) : 0f;
                formations = new Rect(left + labels, top, width - labels, tabHeight);
                mentalities = new Rect(formations.x, formations.yMax + gap, formations.width, tabHeight);
                FormationLabel = new Rect(left, top, labels, tabHeight);
                MentalityLabel = new Rect(left, mentalities.y, labels, tabHeight);
            }

            footer = HubLayout.Footer(panel);
            Body = new Rect(left, mentalities.yMax + gap, width, footer.y - mentalities.yMax - 2f * gap);
            // The pitch shares the screen with the tactics tabs and footer. Check the space between
            // them when the pitch toggle disappears.
            CanShowPitch = Body.width >= 560f && Body.height >= 250f;
        }

        internal Rect Formation(int index) =>
            HubLayout.Cell(formations, index, CareerFormationSystem.FormationIds.Length, 1, gap);

        internal Rect Mentality(int index) =>
            HubLayout.Cell(mentalities, index, CareerFormationSystem.TacticalStyles.Length, 1, gap);

        internal Rect Footer(int index) => HubLayout.Cell(footer, index, CanShowPitch ? 3 : 2, 1, gap);
    }

    internal readonly struct SquadListLayout
    {
        internal readonly Rect Header, Viewport;
        internal readonly bool Compact;
        private readonly float rowHeight;

        internal SquadListLayout(Rect area)
        {
            Compact = area.width < 530f || area.height < 76f;
            float headerHeight = Compact ? 0f : Mathf.Clamp(area.height * .07f, 22f, 28f);
            Header = new Rect(area.x, area.y, area.width - 22f, headerHeight);
            Viewport = new Rect(area.x, Header.yMax, area.width, area.height - headerHeight);
            rowHeight = Mathf.Min(Viewport.height, Compact ? 50f : 42f);
        }

        internal Rect Content(int count) => new Rect(0f, 0f, Header.width, count * rowHeight);
        internal Rect Row(int index) => new Rect(0f, index * rowHeight, Header.width, rowHeight);
    }

    internal readonly struct SquadPitchLayout
    {
        internal readonly Rect Pitch, Bench;

        internal SquadPitchLayout(Rect area)
        {
            float width = Mathf.Clamp(area.width * .3f, 180f, 260f);
            Pitch = new Rect(area.x, area.y, area.width - width - 8f, area.height);
            Bench = new Rect(Pitch.xMax + 8f, area.y, width, area.height);
        }

        internal Rect Starter(int index, Vector3 point, string formation)
        {
            // Keep the real formation's width and depth where possible. Reserve
            // a card for each line so the keeper and lone striker stay tappable.
            bool splitMidfield = formation == "4-2-3-1";
            int lines = splitMidfield ? 5 : 4;
            int line = CareerLineup.RoleForIndex(index, formation) switch
            {
                PlayerPosition.Goalkeeper => 0,
                PlayerPosition.Defender => 1,
                PlayerPosition.Midfielder => splitMidfield && index >= 7 ? 3 : 2,
                _ => lines - 1
            };

            float width = Mathf.Min(Pitch.width * .13f, 70f);
            float height = Mathf.Min(58f, (Pitch.height - 16f - (lines - 1) * 4f) / lines);
            float inset = Pitch.width * .045f + 2f;
            float x = (point.x + 30f) / 60f * (Pitch.width - 2f * inset - width);
            float travel = Pitch.height - 16f - height;
            float stride = travel / (lines - 1);
            float room = Mathf.Max(0f, (stride - height - 4f) * .5f);
            float depth = Mathf.Clamp((point.z + 48f) / 65f * travel,
                line * stride - room, line * stride + room);
            return new Rect(Pitch.x + inset + x, Pitch.yMax - 8f - height - depth, width, height);
        }
    }
}
