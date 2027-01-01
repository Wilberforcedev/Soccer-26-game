using UnityEngine;

namespace FC2026
{
    public enum ArenaExit { None, HomeGoal, AwayGoal, Out }

    public static class ArenaBoundary
    {
        public const float HalfWidth = 34f;
        public const float HalfLength = 52.5f;
        public const float GroundY = .09f;
        public const float GoalHalfWidth = 3.66f;
        public const float GoalHeight = 2.44f;
        public const float BallRadius = .225f;

        // These limits track the ball's centre. At the painted line the trailing
        // edge is still in play, so the centre must travel another radius.
        private const float SideLimit = HalfWidth + BallRadius;
        private const float EndLimit = HalfLength + BallRadius;

        public static ArenaExit Classify(Vector3 previous, Vector3 current)
        {
            // The line belongs to the pitch. Ignore further motion after an exit.
            if (Mathf.Abs(previous.x) > SideLimit || Mathf.Abs(previous.z) > EndLimit)
                return ArenaExit.None;

            if (Mathf.Abs(current.z) <= EndLimit)
                return Mathf.Abs(current.x) > SideLimit ? ArenaExit.Out : ArenaExit.None;

            // A fast shot can travel past a post or the bar within one physics step.
            // Check the opening where the back of the ball clears the goal line.
            var homeAttacking = current.z > 0f;
            var plane = homeAttacking ? EndLimit : -EndLimit;
            var fraction = (plane - previous.z) / (current.z - previous.z);
            var crossing = previous + (current - previous) * fraction;
            if (Mathf.Abs(crossing.x) > GoalHalfWidth - BallRadius ||
                crossing.y < GroundY || crossing.y > GroundY + GoalHeight - BallRadius)
                return ArenaExit.Out;

            return homeAttacking ? ArenaExit.HomeGoal : ArenaExit.AwayGoal;
        }
    }
}
