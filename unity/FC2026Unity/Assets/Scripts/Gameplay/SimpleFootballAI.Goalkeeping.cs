using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class SimpleFootballAI
    {
        private void UpdateGoalkeeper(BallController ball)
        {
            // attackDirection points at the opponent goal, so the keeper guards the opposite goal.
            var goalZ = -attackDirection * (PitchBoundary.PitchLength * 0.5f);
            var ballFlat = Flat(ball.Position);
            var selfFlat = Flat(transform.position);
            var distToBall = Vector3.Distance(selfFlat, ballFlat);
            var distanceToGoal = Mathf.Abs(ball.Position.z - goalZ);

            // Stay between the posts and shift toward the ball while keeping the
            // goalkeeper a little farther off the line when play is nearby.
            var setDepth = Mathf.Lerp(3.3f, 0.8f, Mathf.Clamp01(distanceToGoal / 36f));
            var baseTarget = new Vector3(
                Mathf.Clamp(ball.Position.x * 0.58f, -3.1f, 3.1f),
                0f,
                goalZ + attackDirection * setDepth);

            if (ball.Owner == controller)
            {
                // Settle facing upfield after the save.
                Brake(26f);
                FaceUpfield();
                if (actionTimer <= 0f && (motion == null || !motion.IsDiving))
                    DistributeFromGoal(ball);
                return;
            }

            if (distToBall <= 1.9f)
            {
                // A dive delays distribution and tackles, but must still allow a save.
                if ((actionTimer <= 0f || diveTimer > 0f) && ball.CanContest(controller) && ball.CanBeControlledBy(controller))
                {
                    ball.Claim(controller);
                    actionTimer = 0.5f;
                    return;
                }

                if (actionTimer <= 0f && ball.Owner != null && ball.Owner.TeamDirection != attackDirection)
                {
                    actionTimer = 0.5f;
                    if (controller.AttemptTackle())
                        return;
                }
            }

            var velocity = ball.Velocity;
            var towardGoalSpeed = -attackDirection * velocity.z;
            var position = ball.Position;
            // Use the same projection as the shot counter, looking toward the goal this keeper defends.
            if (ball.Owner == null && towardGoalSpeed > 2.5f && distanceToGoal < 18f &&
                PitchBoundary.TryProjectShotOnTarget(position.x, position.y, position.z,
                    velocity.x, velocity.y, velocity.z, -attackDirection, ball.WorldRadius, Physics.gravity.y,
                    out var timeToGoalLine, out var predictedX) &&
                timeToGoalLine > 0.05f && timeToGoalLine < 1.85f)
            {
                InterceptShot(position, velocity, selfFlat.z, goalZ, timeToGoalLine, predictedX);
                return;
            }

            NearestOpponent(ballFlat, out var opponentDistanceToBall);
            var isSafeLooseBall = ball.Owner == null &&
                                  ball.Position.y <= 1.4f &&
                                  velocity.y <= 1.5f &&
                                  distanceToGoal <= 16.5f &&
                                  Mathf.Abs(ball.Position.x) <= 20.16f &&
                                  opponentDistanceToBall > 5f;
            if (isSafeLooseBall)
            {
                var intercept = ballFlat + Flat(velocity) * 0.18f;
                MoveTowards(intercept, moveSpeed * 1.08f, 24f);
                return;
            }

            MoveTowards(baseTarget, moveSpeed * 0.85f, 20f, faceUpfield: true);
        }

        private void InterceptShot(Vector3 position, Vector3 velocity, float keeperZ, float goalZ,
            float timeToGoalLine, float predictedX)
        {
            var interceptTime = PitchBoundary.KeeperInterceptTime(
                position.z, velocity.z, keeperZ, timeToGoalLine);
            var inFront = interceptTime < timeToGoalLine;
            if (inFront)
                predictedX = position.x + velocity.x * interceptTime;
            var interceptTarget = new Vector3(Mathf.Clamp(predictedX, -4.5f, 4.5f),
                0f, inFront ? keeperZ : goalZ);
            MoveTowards(interceptTarget, moveSpeed * 1.12f, 28f, faceUpfield: true);

            var lateralReach = Mathf.Abs(predictedX - transform.position.x);
            var keeperSkill = controller.DefendingStat;
            var maximumDiveReach = Mathf.Lerp(3.25f, 4.15f, keeperSkill);
            // Shuffle while there is time. Launch close enough to the interception
            // that the hands are still extended when the shot arrives.
            var reactionWindow = Mathf.Lerp(0.32f, 0.44f, keeperSkill);
            var needsDive = lateralReach > 1.05f && lateralReach < maximumDiveReach;

            // Stronger goalkeepers react sooner and can reach farther across the goal.
            if (needsDive && diveTimer <= 0f && interceptTime < reactionWindow)
            {
                var side = Mathf.Sign(predictedX - transform.position.x);
                diveTimer = 1.1f;
                actionTimer = 0.65f;
                var contactHeight = position.y + velocity.y * interceptTime +
                                    0.5f * Physics.gravity.y * interceptTime * interceptTime;
                transform.rotation = Quaternion.LookRotation(Vector3.forward * attackDirection);
                motion?.TriggerGoalkeeperDive(side * attackDirection, contactHeight, interceptTime);
                body.AddForce(new Vector3(side * 3.1f, 0f, -attackDirection * 0.45f), ForceMode.VelocityChange);
            }
        }

        private void DistributeFromGoal(BallController ball)
        {
            // A held ball takes several ticks to drop. Start the next action delay only when the boot can meet it.
            if (!ball.PrepareKeeperKick(Time.fixedDeltaTime))
                return;

            NearestOpponent(transform.position, out var pressureDistance);
            var preferLob = pressureDistance < 5f;
            actionTimer = 1.2f;
            if (controller.AttemptPass(false, lofted: preferLob) ||
                controller.AttemptPass(false, lofted: !preferLob))
                return;

            // Clear toward the less crowded flank when neither pass is safe.
            var ahead = Flat(ball.Position) + Vector3.forward * (attackDirection * 18f);
            NearestOpponent(ahead + Vector3.left * 11f, out var leftSpace);
            NearestOpponent(ahead + Vector3.right * 11f, out var rightSpace);
            var side = Mathf.Abs(leftSpace - rightSpace) < 0.5f
                ? (ahead.x < 0f ? -1f : 1f)
                : (leftSpace > rightSpace ? -1f : 1f);
            var clearance = new Vector3(side * 0.55f, 0f, attackDirection).normalized;
            controller.KickDelivery(ball, ball.IsHeldByKeeper ? controller.PrefersLeftFoot : side < 0f,
                clearance, 25f, 0.42f);
        }
    }
}
