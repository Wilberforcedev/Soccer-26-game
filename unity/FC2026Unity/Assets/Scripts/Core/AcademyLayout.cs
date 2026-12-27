using UnityEngine;

namespace FC2026.Core
{
    // IMGUI coordinates, with the safe area already applied by CenteredPanel.
    internal readonly struct AcademyLayout
    {
        internal readonly Rect Header, List, Details, Identity, Terms, Hint, Back, Promote;
        internal readonly float Gap;
        private readonly Rect attributes;

        internal AcademyLayout(Rect panel)
        {
            Gap = Mathf.Clamp(panel.height * .017f, 4f, 10f);
            float pad = 2f * Gap;
            float width = panel.width - 2f * pad;
            Header = new Rect(panel.x + pad, panel.y + pad, width, panel.height * .105f);
            float button = Mathf.Clamp(panel.height * .12f, 40f, 56f);
            float split = width * .39f;
            Back = new Rect(Header.x, panel.yMax - pad - button, split, button);
            Promote = new Rect(Back.xMax + Gap, Back.y, width - split - Gap, button);
            float y = Header.yMax + Gap;
            List = new Rect(Back.x, y, split, Back.y - Gap - y);
            Details = new Rect(Promote.x, y, Promote.width, List.height);
            float inner = Details.width - 2f * pad;
            float h = Details.height - 2f * Gap;
            Identity = new Rect(Details.x + pad, y + Gap, inner, h * .29f);
            attributes = new Rect(Identity.x, Identity.yMax, inner, h * .43f);
            Terms = new Rect(Identity.x, attributes.yMax, inner, h * .14f);
            Hint = new Rect(Identity.x, Terms.yMax, inner, h * .14f);
        }

        internal Rect Row(int index)
        {
            float height = (List.height - Gap * 3f) / 4f;
            return new Rect(List.x, List.y + index * (height + Gap), List.width, height);
        }

        internal Rect Attribute(int index)
        {
            float width = (attributes.width - Gap * 3f) * .5f;
            float height = attributes.height / 3f;
            return new Rect(attributes.x + (index % 2) * (width + Gap * 3f),
                attributes.y + (index / 2) * height, width, height - Gap);
        }
    }
}
