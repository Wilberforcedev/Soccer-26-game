using FC2026.Core;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class SimpleFootballAI
    {
        private TeamPlan GetTeamPlan(BallController ball, Vector3 origin, MatchManager3D match)
        {
            ref var plan = ref Plans[attackDirection > 0 ? 0 : 1];
            var owner = ball.Owner;
            var receiver = ball.IntendedReceiver;
            var press = FootballPlayerController.SecondaryPressPlayer;
            var user = FootballPlayerController.ActiveUserPlayer;
            // A pass or a control switch can invalidate the plan within the same physics tick.
            if (Time.inFixedTimeStep && plan.Ball == ball && plan.Tick == Time.fixedTimeAsDouble &&
                plan.Owner == owner && plan.Receiver == receiver && plan.Press == press && plan.User == user)
                return plan;

            plan = new TeamPlan
            {
                Tick = Time.fixedTimeAsDouble,
                Ball = ball,
                Owner = owner,
                Receiver = receiver,
                Press = press,
                User = user,
                Target = origin
            };

            var liveReceiver = owner == null && receiver != null && !receiver.IsGoalkeeper &&
                               (match == null || !match.IsPendingOffside(receiver)) &&
                               Vector3.Dot(Flat(receiver.transform.position) - origin, Flat(ball.Velocity)) > 0f;
            if (liveReceiver && receiver.TeamDirection == attackDirection)
            {
                plan.Chaser = receiver;
                return plan;
            }

            if (owner != null && press != null && press.TeamDirection == attackDirection)
                plan.Chaser = press;
            else
                SelectChaser(ref plan, origin, match);

            var marking = liveReceiver && receiver.TeamDirection != attackDirection;
            if (!marking && owner == null)
                return plan;

            plan.CoverTarget = origin;
            if (marking)
            {
                var target = Flat(receiver.transform.position);
                var travel = Mathf.Clamp(Vector3.Distance(target, origin) / Mathf.Max(1f, ball.Speed), 0.1f, 0.65f);
                if (receiver.Body != null)
                    target += Flat(receiver.Body.linearVelocity) * travel;
                target.z -= attackDirection * 1.8f;
                target.x = Mathf.Clamp(target.x, -32f, 32f);
                target.z = Mathf.Clamp(target.z, -51f, 51f);
                plan.CoverTarget = target;
            }

            plan.Cover = SelectCover(in plan, marking, match);
            return plan;
        }

        private FootballPlayerController SelectCover(in TeamPlan plan, bool marking, MatchManager3D match)
        {
            FootballPlayerController cover = null;
            var earliestArrival = float.PositiveInfinity;
            foreach (var mate in FootballPlayerController.All)
            {
                if (mate == null || mate.TeamDirection != attackDirection || mate == plan.Chaser ||
                    mate.IsUserControlled || mate.IsGoalkeeper || (mate.Role == PlayerRole.Defender) != marking)
                    continue;
                if (marking && match != null && match.IsPendingOffside(mate))
                    continue;
                var arrival = EstimateArrivalTime(plan.CoverTarget - Flat(mate.transform.position),
                    Flat(mate.Body.linearVelocity), ChaseSpeed(mate));
                if (arrival >= earliestArrival)
                    continue;
                earliestArrival = arrival;
                cover = mate;
            }
            return cover;
        }

        private void SelectChaser(ref TeamPlan plan, Vector3 origin, MatchManager3D match)
        {
            var loose = plan.Owner == null;
            var velocity = loose ? Flat(plan.Ball.Velocity) : Flat(plan.Owner.Body.linearVelocity);
            var steps = loose && velocity.sqrMagnitude > 1f ? 10 : 0;
            var earliest = loose ? Mathf.Clamp(plan.Ball.PossessionCooldownUntil - Time.time, 0f, 1f) : 0.12f;
            var best = float.PositiveInfinity;
            foreach (var mate in FootballPlayerController.All)
            {
                if (mate == null || mate.TeamDirection != attackDirection || mate.IsGoalkeeper ||
                    (loose && match != null && match.IsPendingOffside(mate)))
                    continue;

                // Compare arrival at the moving ball, using the very same point
                // for the eventual chase. Registry order settles exact ties.
                var speed = ChaseSpeed(mate);
                var position = Flat(mate.transform.position);
                var momentum = mate.Body != null ? Flat(mate.Body.linearVelocity) : Vector3.zero;
                for (var step = 0; step <= steps; step++)
                {
                    var time = earliest + step * 0.1f;
                    if (time > 1f)
                        break;
                    var target = origin + velocity * time;
                    if (Mathf.Abs(target.x) > PitchBoundary.PitchWidth / 2f ||
                        Mathf.Abs(target.z) > PitchBoundary.PitchLength / 2f)
                    {
                        if (step > 0)
                            break;
                        target = origin;
                    }
                    var arrival = EstimateArrivalTime(target - position, momentum, speed);
                    // Prefer an early reachable interception, then the smallest
                    // time deficit when everyone is late to the ball.
                    var score = !loose ? arrival : arrival <= time ? time : 1f + arrival - time;
                    if (score < best)
                    {
                        best = score;
                        plan.Chaser = mate;
                        plan.Target = target;
                    }
                    if (arrival <= time)
                        break;
                }
            }
        }

        private static float ChaseSpeed(FootballPlayerController player)
        {
            var ai = player.GetComponent<SimpleFootballAI>();
            var baseSpeed = ai != null
                ? ai.moveSpeed * ai.sprintMultiplier * ai.configuredSpeedMultiplier * ai.difficultySpeedMultiplier
                : 10f;
            var stamina = Mathf.Lerp(0.74f, 1f, player.Stamina01);
            return Mathf.Max(1f, baseSpeed * player.PaceMultiplier * stamina * player.ContactSpeedFactor);
        }

        private static float EstimateArrivalTime(Vector3 offset, Vector3 currentVelocity, float maxSpeed)
        {
            var distance = offset.magnitude;
            if (distance < 0.05f)
                return 0f;

            var closingSpeed = Mathf.Max(0f, Vector3.Dot(currentVelocity, offset / distance));
            var momentumDistance = Mathf.Min(distance, closingSpeed * 0.2f);
            return (distance - momentumDistance) / maxSpeed;
        }

        private void UpdateDefensiveShape(Vector3 ballFlat)
        {
            var retreat = protectingLateLead ? 3.5f : 0f;
            var target = anchor + (ballFlat - anchor) * 0.16f +
                         new Vector3(0f, 0f, -attackDirection * (6.5f + retreat));

            if (role == PlayerRole.Defender)
            {
                var mark = NearestOpponent(anchor, out var markDistance);
                if (mark != null && markDistance < 11f)
                {
                    // Stay between the opponent and our goal to deny a run in behind.
                    var goalSideMark = Flat(mark.transform.position) +
                                       new Vector3(0f, 0f, -attackDirection * 2.2f);
                    target = Vector3.Lerp(target, goalSideMark, 0.34f);
                }
            }

            target.z = Mathf.Clamp(target.z, -49f, 49f);
            target.x = Mathf.Clamp(target.x, -30f, 30f);
            MoveTowards(AvoidCrowding(target), moveSpeed * 0.95f, 18f);
        }

        private Vector3 ReceptionPoint(BallController ball, Vector3 ballFlat)
        {
            var velocity = Flat(ball.Velocity);
            var self = Flat(transform.position);
            var running = Flat(body.linearVelocity);
            var relative = velocity - running;
            var earliest = Mathf.Clamp(ball.PossessionCooldownUntil - Time.time, 0f, 1.4f);

            // A runner facing upfield should meet a pass from behind in stride.
            // For a ball arriving head-on, use the first reachable point instead.
            if (Vector3.Dot(running, velocity) > 0f && Vector3.Dot(self - ballFlat, velocity) > 0f)
            {
                var meetingTime = Vector3.Dot(self - ballFlat, relative) /
                                  Mathf.Max(0.01f, relative.sqrMagnitude);
                earliest = Mathf.Max(earliest, Mathf.Clamp(meetingTime, 0f, 1.4f));
            }

            var speed = moveSpeed * sprintMultiplier * configuredSpeedMultiplier *
                        difficultySpeedMultiplier * controller.PaceMultiplier *
                        Mathf.Lerp(0.74f, 1f, controller.Stamina01) * controller.ContactSpeedFactor;
            var best = ballFlat;
            var smallestGap = float.PositiveInfinity;
            // If none of the samples is reachable, the smallest gap still gives the runner a useful target.
            for (var step = 0; step <= 28; step++)
            {
                var time = step * 0.05f;
                if (time < earliest)
                    continue;
                var point = ballFlat + velocity * time;
                // Allow for the time needed to turn and accelerate from current momentum.
                var coast = Mathf.Min(time, 0.2f);
                var gap = (point - self - running * coast).magnitude - speed * (time - coast);
                if (gap < smallestGap)
                {
                    best = point;
                    smallestGap = gap;
                }
                if (gap <= 0.65f)
                    break;
            }
            const float halfWidth = PitchBoundary.PitchWidth * 0.5f - 0.2f;
            const float halfLength = PitchBoundary.PitchLength * 0.5f - 0.2f;
            best.x = Mathf.Clamp(best.x, -halfWidth, halfWidth);
            best.z = Mathf.Clamp(best.z, -halfLength, halfLength);
            return best;
        }

        private void ChaseLooseBall(BallController ball, Vector3 ballFlat, float distToBall, Vector3 target)
        {
            if (actionTimer <= 0f && controller.CanHeaderBall(ball) &&
                (ball.IntendedReceiver != controller || !ball.PendingAction.HasValue) &&
                Mathf.Abs(attackDirection * 52.5f - ballFlat.z) < 25f &&
                controller.AttemptShot())
            {
                actionTimer = 0.72f;
                return;
            }

            var intercept = ball.IntendedReceiver == controller
                ? ReceptionPoint(ball, ballFlat)
                : target;
            MoveTowards(intercept, moveSpeed * sprintMultiplier, 21f);

            if (controller.CanControlLooseBall(ball))
            {
                ball.Claim(controller);
                actionTimer = 0.25f;
            }
        }

        private void PressBall(FootballPlayerController owner, Vector3 ballFlat, float distToBall)
        {
            var activeUser = FootballPlayerController.ActiveUserPlayer;
            var isUserTeamSupport = activeUser != null &&
                                    controller.TeamId == activeUser.TeamId &&
                                    !controller.IsUserControlled;

            if (isUserTeamSupport)
            {
                // Support defenders contain from a short distance, leaving the user to switch in
                // and choose the moment to jockey or tackle.
                var goalSide = new Vector3(0f, 0f, -attackDirection);
                var defenderSide = Flat(transform.position - ballFlat);
                if (defenderSide.sqrMagnitude > 0.01f)
                    goalSide = Vector3.Slerp(goalSide, defenderSide.normalized, 0.45f).normalized;

                var markTarget = ballFlat + goalSide * 2.65f;
                MoveTowards(AvoidCrowding(markTarget), moveSpeed * 0.92f, 18f);
                return;
            }

            var target = ballFlat + Flat(owner.Body != null ? owner.Body.linearVelocity : Vector3.zero) * 0.12f;
            var urgency = trailingLate ? 1.08f : 1f;
            if (distToBall < 3.5f && owner.IsShielding && controller.TackleCover(owner, ballFlat) > 0.55f)
            {
                // Step around the near shoulder to reach the ball.
                var right = owner.transform.right;
                var lateral = Vector3.Dot(right, Flat(transform.position - owner.transform.position));
                var side = Mathf.Abs(lateral) > 0.1f ? Mathf.Sign(lateral) : decisionOffset < 5f ? -1f : 1f;
                var shoulder = right * (1.25f * side);
                target = Flat(owner.transform.position) + shoulder;
                if (Mathf.Abs(target.x) > PitchBoundary.PitchWidth * 0.5f ||
                    Mathf.Abs(target.z) > PitchBoundary.PitchLength * 0.5f)
                    target = Flat(owner.transform.position) - shoulder;
                MoveTowards(target, moveSpeed * urgency, 22f);
                return;
            }

            MoveTowards(target, moveSpeed * pressSpeedMultiplier * urgency, 22f);
            if (distToBall <= 1.9f && controller.TackleCooldown <= 0f)
                controller.AttemptTackle();
        }

        private void CoverPassingLane(Vector3 ballFlat)
        {
            var target = new Vector3(
                Mathf.Clamp(Mathf.Lerp(ballFlat.x, 0f, 0.35f), -18f, 18f),
                0f,
                Mathf.Clamp(ballFlat.z - attackDirection * 4.5f, -49f, 49f));

            var owner = BallController.Instance != null ? BallController.Instance.Owner : null;
            if (owner != null && owner.TeamDirection != attackDirection)
            {
                FootballPlayerController receiver = null;
                var bestLaneScore = float.MaxValue;
                foreach (var candidate in FootballPlayerController.All)
                {
                    if (candidate == null || candidate == owner || candidate.TeamDirection != owner.TeamDirection ||
                        candidate.IsGoalkeeper)
                        continue;

                    var receiverPosition = Flat(candidate.transform.position);
                    var offset = receiverPosition - ballFlat;
                    var distance = offset.magnitude;
                    var forwardRun = offset.z * owner.TeamDirection;
                    if (distance > 24f || forwardRun < 2.5f || forwardRun > 22f)
                        continue;

                    // Favor a reachable runner who has made progress beyond the ball.
                    var laneScore = distance - Mathf.Min(forwardRun, 14f) * 0.3f;
                    if (laneScore >= bestLaneScore)
                        continue;

                    bestLaneScore = laneScore;
                    receiver = candidate;
                }

                if (receiver != null)
                {
                    var receiverPosition = Flat(receiver.transform.position);
                    target = Vector3.Lerp(ballFlat, receiverPosition, 0.58f);
                    target.z -= attackDirection * 1.25f;
                    target.x = Mathf.Clamp(target.x, -26f, 26f);
                    target.z = Mathf.Clamp(target.z, -49f, 49f);
                }
            }

            MoveTowards(AvoidCrowding(target), moveSpeed * 0.9f, 18f);
        }
    }
}
