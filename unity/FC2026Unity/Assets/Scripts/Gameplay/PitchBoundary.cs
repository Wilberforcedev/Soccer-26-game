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

        // Intercept at keeper depth, falling back to the line when already beaten.
        internal static float KeeperInterceptTime(float ballZ, float velocityZ, float keeperZ, float lineTime)
        {
            if (Math.Abs(velocityZ) < 0.01f)
                return lineTime;
            var time = (keeperZ - ballZ) / velocityZ;
            return time > 0f && time < lineTime ? time : lineTime;
        }

        // Estimate an unobstructed shot at release, using the same plane as Classify.
        internal static bool IsShotOnTarget(float x, float y, float z,
            float vx, float vy, float vz, int attackDirection, float radius, float gravityY) =>
            TryProjectShotOnTarget(x, y, z, vx, vy, vz, attackDirection, radius, gravityY, out _, out _);

        // Share the scoring plane and ground constraint with the goalkeeper.
        internal static bool TryProjectShotOnTarget(float x, float y, float z,
            float vx, float vy, float vz, int attackDirection, float radius, float gravityY,
            out float time, out float crossingX)
        {
            time = 0f;
            crossingX = x;
            if (vz * attackDirection < 0.01f || y < 0f)
                return false;

            var goalPlane = attackDirection * (PitchLength / 2 + radius);
            time = (goalPlane - z) / vz;
            if (time <= 0f)
                return false;

            // Once the shot lands, the pitch supports the ball as it rolls.
            var height = Math.Max(radius, y + vy * time + 0.5f * gravityY * time * time);
            crossingX = x + vx * time;
            return FitsGoal(crossingX, height, radius);
        }

        private static bool FitsGoal(float x, float height, float radius)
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
