using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    public sealed class GoalTrigger : MonoBehaviour
    {
        public bool HomeGoal { get; set; }
        public MatchManager3D Match { get; set; }

        private float lastGoalAt = -99f;

        private void OnTriggerEnter(Collider other)
        {
            if (Match == null || !Match.Live || Time.time - lastGoalAt < 2f)
                return;

            var ball = other.GetComponent<BallController>();
            if (ball == null)
                return;

            lastGoalAt = Time.time;
            var scorer = ball.LastKicker;
            var scorerController = scorer != null ? scorer.GetComponent<FootballPlayerController>() : null;
            var scoringDirection = HomeGoal ? -1 : 1;
            var isGoalKick = ball.IsDirectGoalKickDelivery;
            if ((isGoalKick || ball.IsDirectCornerDelivery) && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                Match.HandleGoalKickOrCornerOwnGoal(HomeGoal, scorerController, isGoalKick);
                return;
            }

            if (ball.IsDirectKickoffDelivery && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                Match.HandleKickoffOwnGoal(HomeGoal, scorerController);
                return;
            }

            if (ball.IsDirectFreeKickDelivery && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                Match.HandleDirectFreeKickOwnGoal(HomeGoal, scorerController);
                return;
            }

            var isThrowIn = ball.IsDirectThrowInDelivery;
            if ((isThrowIn || ball.IsIndirectFreeKickDelivery) && scorerController != null)
            {
                Match.HandleDirectRestartGoal(HomeGoal, scorerController, isThrowIn);
                return;
            }
            if (scorerController != null && scorerController.TeamDirection == scoringDirection)
            {
                // Only celebrate when the last touch belongs to the team awarded the goal.
                scorer.GetComponent<FootballMotionAnimator>()?.TriggerCelebration();
                FindFirstObjectByType<BroadcastCameraController>()?.FocusCelebration(scorer);
            }

            Match.RegisterGoal(HomeGoal);
        }
    }
}
