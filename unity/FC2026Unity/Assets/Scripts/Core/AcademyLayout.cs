using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct AcademyLayout
    {
        internal readonly Rect List, Details, Identity, Terms, Hint, Previous, Page, Next, Cancel, Promote;
        internal readonly float Gap;
        internal bool ShowList => List.width > 0f;
        private readonly Rect attributes;
        private readonly int columns;

        internal AcademyLayout(Rect panel, bool confirming = false)
        {
            var header = new HubHeaderLayout(panel, true, true);
            Gap = HubLayout.Gap(panel);
            float x = header.Divider.x;
            float width = header.Divider.width;
            float height = HubLayout.ActionHeight(panel);
            float bottom = panel.yMax - Gap;
            float top = header.BodyTop;
            float available = bottom - top - height - Gap;

            // The confirmation row moves away from the original Promote tap.
            var actions = new Rect(x, confirming ? top : bottom - height, width, height);
            if (confirming)
                top = actions.yMax + Gap;
            // Only show the list if four 40-pixel rows fit beside the details. The arrows let players
            // browse one prospect at a time on smaller screens.
            List = Previous = Page = Next = Cancel = Rect.zero;
            if (confirming)
            {
                Cancel = HubLayout.Cell(actions, 0, 2, 1, Gap);
                Promote = HubLayout.Cell(actions, 1, 2, 1, Gap);
            }
            else if (width >= 480f && available >= 4f * 40f + 3f * Gap)
            {
                List = new Rect(x, top, width * .39f, bottom - top);
                x = List.xMax + Gap;
                width = actions.xMax - x;
                Promote = new Rect(x, actions.y, width, height);
            }
            else
            {
                float arrow = Mathf.Clamp(width * .14f, 40f, 68f);
                Previous = new Rect(x, actions.y, arrow, height);
                Page = new Rect(Previous.xMax, actions.y, arrow, height);
                Next = new Rect(Page.xMax, actions.y, arrow, height);
                Promote = new Rect(Next.xMax + Gap, actions.y, actions.xMax - Next.xMax - Gap, height);
            }

            Details = new Rect(x, top, width, available);
            float inner = width - 2f * Gap;
            float h = available - 2f * Gap;
            float line = Mathf.Clamp(h * .13f, 13f, 32f);
            Identity = new Rect(x + Gap, top + Gap, inner, Mathf.Clamp(h * .32f, 36f, 116f));
            Hint = new Rect(Identity.x, Details.yMax - Gap - line, inner, line);
            Terms = new Rect(Identity.x, Hint.y - line, inner, line);
            attributes = new Rect(Identity.x, Identity.yMax, inner, Terms.y - Identity.yMax);
            columns = inner >= 300f && attributes.height < 84f ? 3 : 2;
        }

        internal Rect Row(int index) => HubLayout.Cell(List, index, 1, 4, Gap);

        internal Rect Attribute(int index) => HubLayout.Cell(attributes, index, columns, 6 / columns, Gap);
    }
}
