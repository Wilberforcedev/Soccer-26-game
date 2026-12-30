using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct NationsLayout
    {
        internal readonly Rect Back, Title, Record, Body, Status, Footer, Hero;
        internal readonly int Font;
        internal readonly float Gap, PlayerHeight, HeadingHeight;

        internal NationsLayout(Rect panel)
        {
            Gap = Mathf.Clamp(panel.height * .016f, 4f, 9f);
            float pad = 2f * Gap, left = panel.x + pad, width = panel.width - 2f * pad;
            float button = Mathf.Clamp(panel.height * .102f, 42f, 56f);
            Back = new Rect(left, panel.y + pad, width * .16f, button);
            Title = new Rect(Back.xMax + Gap, Back.y, width * .56f - 2f * Gap, button);
            Record = new Rect(Title.xMax + Gap, Back.y, width * .28f, button);
            Footer = new Rect(left, panel.yMax - pad - button, width, button);
            float status = Mathf.Max(24f, panel.height * .072f);
            Status = new Rect(left, Footer.y - Gap - status, width, status);
            Body = new Rect(left, Back.yMax + Gap, width, Status.y - Back.yMax - 2f * Gap);
            Hero = new Rect(left, Body.y, width, Body.height * .39f);
            Font = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(width * .022f, panel.height * .04f)), 10, 17);
            PlayerHeight = Mathf.Clamp(panel.height * .118f, 45f, 60f);
            HeadingHeight = Mathf.Max(22f, Body.height * .09f);
        }

        internal Rect Action(int index, int count)
        {
            float width = (Footer.width - Gap * (count - 1)) / count;
            return new Rect(Footer.x + (width + Gap) * index, Footer.y, width, Footer.height);
        }

        internal Rect Stage(int index)
        {
            float stride = (Body.yMax - Hero.yMax) / 3f;
            return new Rect(Body.x, Hero.yMax + stride * index + Gap, Body.width, stride - Gap);
        }

        internal Rect Tie(int index, int count)
        {
            float stride = (Body.height + Gap) / count;
            return new Rect(Body.x, Body.y + stride * index, Body.width, stride - Gap);
        }

        internal Rect Players(bool candidates)
        {
            float split = Body.width * .45f;
            return candidates
                ? new Rect(Body.x + split + Gap, Body.y, Body.width - split - Gap, Body.height)
                : new Rect(Body.x, Body.y, split, Body.height);
        }
    }
}
