using System;

namespace FC2026.Gameplay
{
    internal enum PitchExit { InPlay, Touchline, GoalLine, Goal }

    internal static class PitchBoundary
    {
        internal const float PitchLength = 105f;
        internal const float PitchWidth = 68f;
        internal const float GoalWidth = 7.32f;
        internal const float GoalHeight = 2.44f;

        // The crossing coordinate runs along the first boundary cleared by the whole ball.
        internal static PitchExit Classify(float fromX, float fromY, float fromZ,
            float x, float y, float z, float radius, out float crossing)
        {
            var side = ExitFraction(fromX, x, PitchWidth / 2 + radius);
            var end = ExitFraction(fromZ, z, PitchLength / 2 + radius);
            crossing = 0f;
            if (float.IsPositiveInfinity(side) && float.IsPositiveInfinity(end))
                return PitchExit.InPlay;
            // A diagonal step can clear both lines at a corner. An exact tie goes to the touchline.
            if (side <= end)
            {
                crossing = fromZ + (z - fromZ) * side;
                return PitchExit.Touchline;
            }

            crossing = fromX + (x - fromX) * end;
            var height = fromY + (y - fromY) * end;
            return FitsGoal(crossing, height, radius) ? PitchExit.Goal : PitchExit.GoalLine;
        }

        // Neutral input keeps assisted placement. Deliberate steering picks either
        // side even when the keeper is already covering that side.
        internal static float ShotTargetX(float assistedSide, float horizontal)
        {
            if (Math.Abs(horizontal) <= 0.2f)
                return assistedSide * 2.6f;
            return Math.Sign(horizontal) * (1.5f + 1.5f * Math.Min(1f, Math.Abs(horizontal)));
        }

        internal static bool FitsGoal(float x, float height, float radius)
        {
            return Math.Abs(x) <= GoalWidth / 2 - radius &&
                   height >= 0f && height <= GoalHeight - radius;
        }

        private static float ExitFraction(float start, float finish, float limit)
        {
            if (Math.Abs(finish) <= limit)
                return float.PositiveInfinity;
            var plane = finish < 0f ? -limit : limit;
            if (finish == start || Math.Abs(start) >= limit && Math.Sign(start) == Math.Sign(finish))
                return 0f;
            return (plane - start) / (finish - start);
        }
    }
}
