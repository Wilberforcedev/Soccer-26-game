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
            if (side <= end)
            {
                crossing = fromZ + (z - fromZ) * side;
                return PitchExit.Touchline;
            }

            crossing = fromX + (x - fromX) * end;
            var height = fromY + (y - fromY) * end;
            return Math.Abs(crossing) <= GoalWidth / 2 - radius &&
                   height >= 0f && height <= GoalHeight - radius
                ? PitchExit.Goal : PitchExit.GoalLine;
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
