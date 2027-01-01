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
            float chip = Mathf.Clamp(width * .17f, 72f, 132f);
            Rating = new Rect(panel.xMax - chip - pad, panel.y + 12f, chip, 32f);

            float tabHeight = Mathf.Clamp(panel.height * .07f, 40f, 48f);
            SingleRow = panel.height < 250f;
            if (SingleRow)
            {
                // Keep the selected style's full name in the header.
                float groupWidth = (width - 2f * gap) * .59f;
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
        private static readonly float[] Columns = { 0f, .085f, .14f, .44f, .52f, .59f, .69f, .77f, .845f, .92f, 1f };
        internal readonly Rect Header, Viewport;
        internal readonly bool Compact;
        private readonly float rowHeight;

        internal SquadListLayout(Rect area)
        {
            Compact = area.width < 530f || area.height < 76f;
            float headerHeight = Compact ? 0f : Mathf.Clamp(area.height * .07f, 22f, 28f);
            Header = new Rect(area.x, area.y, area.width - 22f, headerHeight);
            Viewport = new Rect(area.x, Header.yMax, area.width, area.height - headerHeight);
            // Share spare space between whole rows so the first screen ends on a player boundary.
            float target = Compact ? 48f : 42f;
            int visible = Mathf.Max(1, Mathf.FloorToInt(Viewport.height / target));
            rowHeight = Mathf.Min(Compact ? 56f : 46f, Viewport.height / visible);
        }

        private float RowTop(int index) => Mathf.FloorToInt(index * rowHeight);

        internal Rect Content(int count) => new Rect(0f, 0f, Header.width, RowTop(count));

        internal Rect Row(int index)
        {
            // Adjacent tap targets share a pixel boundary even when the ideal height is fractional.
            float y = RowTop(index);
            return new Rect(0f, y, Header.width, RowTop(index + 1) - y);
        }

        internal float Reveal(int index, float scroll)
        {
            var row = Row(index);
            return Mathf.Clamp(scroll, row.yMax - Viewport.height, row.y);
        }

        internal static Rect Cell(Rect row, int column)
        {
            float x = row.x + Columns[column] * row.width;
            return new Rect(x, row.y, row.x + Columns[column + 1] * row.width - x, row.height);
        }
    }

    internal readonly struct CompactSquadRow
    {
        internal readonly Rect Status, Portrait, Name, Details, Rating, Fitness;

        internal CompactSquadRow(Rect row)
        {
            Status = new Rect(row.x, row.y, Mathf.Clamp(row.width * .13f, 36f, 46f), row.height);
            float x = Status.xMax;
            Portrait = Rect.zero;
            if (row.width >= 310f)
            {
                float size = row.height - 8f;
                Portrait = new Rect(x, row.y + 4f, size, size);
                x = Portrait.xMax + 6f;
            }
            float half = row.height * .5f;
            float split = row.xMax - 74f;
            Name = new Rect(x, row.y, split - x, half);
            Details = new Rect(x, row.y + half, split - x, half);
            Rating = new Rect(split, row.y, 68f, half);
            Fitness = new Rect(split, row.y + half, 68f, half);
        }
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
