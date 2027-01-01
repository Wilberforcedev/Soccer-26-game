using UnityEngine;

namespace FC2026.Core
{
    internal readonly struct ScoreboardLayout
    {
        public readonly Rect Panel, HomeCrest, HomeName, Score, AwayName, AwayCrest, Clock, Possession;

        public ScoreboardLayout(Rect board, Rect pause)
        {
            // The player meter and radar still use the original centred bounds.
            float right = Mathf.Min(board.xMax, pause.x - 6f);
            Panel = new Rect(board.x, board.y, right - board.x, board.height);
            float pad = Mathf.Clamp(Panel.width * .02f, 6f, 12f);
            float gap = 4f;
            float verticalPad = Panel.height * .08f;
            float top = Panel.y + verticalPad;
            float height = Panel.height * .52f;
            float crest = Mathf.Min(height, Panel.width * .09f);
            float crestY = top + (height - crest) * .5f;
            HomeCrest = new Rect(Panel.x + pad, crestY, crest, crest);
            AwayCrest = new Rect(Panel.xMax - pad - crest, crestY, crest, crest);

            // Centre the score in the space left by Pause. The two names share the remaining width
            // equally.
            float scoreWidth = Mathf.Clamp(Panel.width * .25f, 72f, 144f);
            Score = new Rect(Panel.center.x - scoreWidth * .5f, top, scoreWidth, height);
            float nameWidth = Score.x - HomeCrest.xMax - 2f * gap;
            HomeName = new Rect(HomeCrest.xMax + gap, top, nameWidth, height);
            AwayName = new Rect(Score.xMax + gap, top, nameWidth, height);

            float bottom = Score.yMax + gap;
            float infoHeight = Panel.yMax - verticalPad - bottom;
            float clockWidth = (Panel.width - 2f * pad - gap) * .55f;
            Clock = new Rect(Panel.x + pad, bottom, clockWidth, infoHeight);
            Possession = new Rect(Clock.xMax + gap, bottom, AwayCrest.xMax - Clock.xMax - gap, infoHeight);
        }

        // Fit restart instructions between the controls that cross this strip.
        public static Rect Banner(Rect safe, float meterBottom, Rect map, MatchTouchControls controls, float stickRadius)
        {
            float y = Mathf.Max(meterBottom + 6f, safe.y + safe.height * .33f);
            float height = Mathf.Clamp(safe.height * .2f, 56f, 100f);
            float left = safe.x + 8f;
            float right = safe.xMax - 8f;
            if (map.yMax > y)
                left = Mathf.Max(left, map.xMax + 6f);
            if (controls != null && controls.ActionSize > 0f)
            {
                if (controls.StickCenter.y - stickRadius < y + height)
                    left = Mathf.Max(left, controls.StickCenter.x + stickRadius + 6f);
                for (var action = MatchControl.Shoot; action < MatchControl.Count; action++)
                {
                    var button = controls.Area(action);
                    if (button.yMax > y && button.y < y + height)
                        right = Mathf.Min(right, button.x - 6f);
                }
            }
            return new Rect(left, y, Mathf.Max(0f, right - left), height);
        }
    }
}
