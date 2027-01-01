using FC2026.Core;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class FootballPlayerController
    {
        // Read-only selection for the radar. Re-evaluate at release so a moving
        // defender can close a lane or play a teammate offside during the hold.
        public FootballPlayerController PreviewPassTarget(bool lofted, Vector2? aimOverride = null)
        {
            if (!IsUserControlled || !HasBall || kickLock > 0f)
                return null;

            var match = MatchManager3D.Instance;
            var isThrowIn = match != null && match.IsThrowInTaker(this);
            return FindPassTarget(false, lofted || isThrowIn, isThrowIn, aimOverride);
        }

        public bool AttemptPass(bool throughBall, bool lofted = false, bool dinked = false,
            float dinkPower01 = 0f, Vector2? aimOverride = null)
        {
            var ball = BallController.Instance;
            if (!CanPlayBall(ball) || kickLock > 0f)
                return false;

            var match = MatchManager3D.Instance;
            var isThrowIn = match != null && match.IsThrowInTaker(this);
            if (match != null && match.IsKickoffTaker(this))
                throughBall = false;
            if (isThrowIn)
            {
                throughBall = false;
                lofted = true;
                dinked = false;
            }

            if (dinked)
                return AttemptManualDinkedPass(ball, dinkPower01, throughBall);

            var target = FindPassTarget(throughBall, lofted, isThrowIn, aimOverride);
            if (target == null)
                return false;

            var flatDistance = Flat(target.transform.position - ball.Position).magnitude;
            var speed = EstimatePassSpeed(flatDistance, throughBall, lofted);
            var aimPoint = PassDestination(target, flatDistance, speed, throughBall);

            var flat = new Vector3(aimPoint.x - ball.Position.x, 0f, aimPoint.z - ball.Position.z);
            if (flat.sqrMagnitude < 0.01f)
                return false;
            flat.Normalize();

            var useLeftFoot = ball.IsHeldByKeeper ? prefersLeftFoot : SelectLeftFoot(ball.Position);
            var skillError = (1f - passingStat) * (throughBall ? 0.045f : lofted ? 0.04f : 0.03f);
            if (playStyles.Has(PlayerPlayStyle.PingedPass))
                skillError *= 0.82f;
            flat = ApplyPassError(flat, useLeftFoot, skillError);

            var lift = isThrowIn
                ? Mathf.Lerp(0.28f, 0.4f, Mathf.InverseLerp(8f, 24f, flatDistance))
                : throughBall ? 0.17f : lofted ? 0.25f : 0.025f;
            if (isThrowIn)
            {
                ball.ThrowIn(flat, speed, lift, transform);
            }
            else
            {
                var curve = throughBall ? 1.5f : lofted ? 0.45f : 0f;
                if (!KickDelivery(ball, useLeftFoot, flat, speed, lift, curve))
                    return false;
            }
            if (!isThrowIn && IsUserControlled && passFollowArmed)
            {
                passFollowArmed = false;
                BeginPassFollowRun(target.transform.position);
            }
            // Launch clears the previous delivery. Set the new receiver only after the ball leaves the foot.
            ball.SetIntendedReceiver(target);

            kickLock = 0.26f;
            return true;
        }

        private bool AttemptManualDinkedPass(BallController ball, float power01, bool throughBall)
        {
            var aim = ReadMove();
            var direction = aim.sqrMagnitude > 0.04f
                ? new Vector3(aim.x, 0f, aim.y).normalized
                : lastMoveDirection;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
                direction = new Vector3(0f, 0f, TeamDirection);
            direction.Normalize();

            var chargedPower = Mathf.Clamp01(power01);
            var speed = Mathf.Lerp(8.5f, 22f, chargedPower) *
                        Mathf.Lerp(0.9f, 1.05f, passingStat) * (throughBall ? 1.08f : 1f);
            var useLeftFoot = SelectLeftFoot(ball.Position);
            direction = ApplyPassError(direction, useLeftFoot, (1f - passingStat) * 0.035f);

            // A charged manual dink travels farther while keeping a shallow arc.
            var distance = Mathf.Lerp(throughBall ? 10f : 7f, throughBall ? 32f : 26f, chargedPower);
            var targetPoint = ball.Position + direction * distance;
            if (!KickDelivery(ball, useLeftFoot, direction, speed, throughBall ? 0.24f : 0.21f, 0.08f))
                return false;
            ball.RecordDelivery(this);
            if (IsUserControlled && passFollowArmed)
            {
                passFollowArmed = false;
                BeginPassFollowRun(targetPoint);
            }

            kickLock = 0.26f;
            return true;
        }

        private Vector3 ApplyPassError(Vector3 direction, bool useLeftFoot, float skillError)
        {
            var footErrorFactor = useLeftFoot == prefersLeftFoot ? 1f : 1.25f;
            var pressureDistance = NearestOpponentDistance(transform.position);
            var pressureError = Mathf.Lerp(0.025f, 0f, Mathf.InverseLerp(1.25f, 5f, pressureDistance));
            var fatigueError = (1f - stamina) * Mathf.Lerp(0.025f, 0.012f, passingStat);
            var passError = (skillError + pressureError + fatigueError) * footErrorFactor;
            return (direction + transform.right * Random.Range(-passError, passError)).normalized;
        }

        private FootballPlayerController FindPassTarget(bool throughBall, bool lofted, bool isThrowIn,
            Vector2? aimOverride)
        {
            var ball = BallController.Instance;
            var origin = ball != null ? ball.Position : transform.position;
            var forward = lastMoveDirection.sqrMagnitude > 0.01f
                ? lastMoveDirection.normalized
                : new Vector3(0f, 0f, TeamDirection);

            FootballPlayerController best = null;
            var bestScore = float.MinValue;
            FootballPlayerController nearestOutlet = null;
            var nearestDistance = float.MaxValue;
            var match = MatchManager3D.Instance;
            var kickoff = match != null && match.IsKickoffTaker(this);
            var allowOffsideTarget = match != null && match.HasOffsideRestartExemption(this);
            var aim = IsUserControlled ? (aimOverride ?? ReadMove()) : Vector2.zero;
            var directed = !isThrowIn && !kickoff && aim.sqrMagnitude > 0.04f;
            if (directed)
                forward = new Vector3(aim.x, 0f, aim.y).normalized;
            else if (aimOverride.HasValue)
                forward = Vector3.forward * TeamDirection;
            if (isThrowIn || kickoff)
            {
                forward = aim.sqrMagnitude > 0.04f
                    ? new Vector3(aim.x, 0f, aim.y).normalized
                    : kickoff ? Vector3.back * TeamDirection : Vector3.left * Mathf.Sign(origin.x);
            }
            var keeperOutlet = IsGoalkeeper && !IsUserControlled && !kickoff && !isThrowIn;
            if (keeperOutlet)
                forward = Vector3.forward * TeamDirection;
            var maxRange = throughBall || lofted ? 32f :
                playStyles.Has(PlayerPlayStyle.PingedPass) ? 30f : 26f;

            foreach (var candidate in Registry)
            {
                // Through balls need a runner ahead. A regular pass can use the keeper as a safe outlet.
                if (candidate == null || candidate == this || candidate.TeamDirection != TeamDirection ||
                    (throughBall && candidate.IsGoalkeeper) ||
                    (!allowOffsideTarget && IsOffsidePassTarget(candidate, origin)))
                {
                    continue;
                }

                var offset = candidate.transform.position - origin;
                offset.y = 0f;
                var distance = offset.magnitude;
                // Save an inward throw before the usual range and angle filters can reject all the outlets.
                if (isThrowIn && distance >= 1f && distance < nearestDistance &&
                    offset.x * Mathf.Sign(origin.x) < 0f)
                {
                    nearestOutlet = candidate;
                    nearestDistance = distance;
                }
                if (distance < (isThrowIn ? 1.5f : 3.5f) || distance > maxRange)
                    continue;
                var forwardAmount = Vector3.Dot(offset.normalized, forward);
                // A deliberate back pass can reach a deep defender or keeper.
                var aimedBackPass = directed && !throughBall && forwardAmount > 0.8f;
                if (!kickoff && !isThrowIn && !aimedBackPass &&
                    (candidate.transform.position.z - transform.position.z) * TeamDirection < -12f)
                    continue;
                if (!kickoff && forwardAmount < (throughBall ? 0.2f : -0.25f))
                    continue;

                var estimatedSpeed = EstimatePassSpeed(distance, throughBall, lofted);
                var passLaneTarget = PassDestination(candidate, distance, estimatedSpeed, throughBall);
                var openness = NearestOpponentDistance(passLaneTarget);
                var laneDistance = Vector2.Distance(new Vector2(origin.x, origin.z),
                    new Vector2(passLaneTarget.x, passLaneTarget.z));
                var laneRisk = LaneRisk(origin, passLaneTarget, laneDistance, estimatedSpeed);
                // Reject unsafe keeper outlets so the keeper can clear the ball instead.
                if (keeperOutlet && ((passLaneTarget.z - origin.z) * TeamDirection < 2f ||
                    openness < 3f || laneRisk > (lofted ? 0.85f : 0.45f)))
                    continue;
                // Lofted passes can clear a tight ground lane, but close marking still lowers the target's score.
                var laneRiskPenalty = lofted
                    ? Mathf.Lerp(4.5f, 2.5f, passingStat)
                    : Mathf.Lerp(9f, 5f, passingStat);
                var score = forwardAmount * (directed ? 17f : 9f) + Mathf.Clamp(openness, 0f, 12f) * 0.85f
                            - Mathf.Abs(offset.x) * 0.07f - distance * 0.08f - laneRisk * laneRiskPenalty;
                if (isThrowIn || kickoff)
                    score -= distance * 0.4f;
                else if (playStyles.Has(PlayerPlayStyle.PingedPass) && distance >= 12f)
                    score += Mathf.Min(distance - 12f, 10f) * 0.06f;

                if (throughBall)
                    score += offset.z * TeamDirection * 0.12f;
                if (candidate.IsGoalkeeper)
                    score -= 1.5f;
                if (candidate.Role == PlayerRole.Forward)
                    score += throughBall ? 3f : 1.2f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best != null ? best : nearestOutlet;
        }

        // Score the same destination we actually kick toward. Short passes need less lead.
        private Vector3 PassDestination(FootballPlayerController receiver, float distance,
            float speed, bool throughBall)
        {
            var target = receiver.transform.position;
            if (throughBall)
                target.z += TeamDirection * ThroughBallLead(distance);
            var travel = distance / Mathf.Max(speed, 1f);
            var leadTime = Mathf.Min(travel * 0.85f, throughBall ? 0.55f : 0.85f);
            if (receiver.Body != null)
                target += Flat(receiver.Body.linearVelocity) * leadTime;
            return InsidePitch(target, 1f);
        }

        private float EstimatePassSpeed(float distance, bool throughBall, bool lofted)
        {
            var speed = Mathf.Clamp(7f + distance * 0.95f, 8.5f, 22f) *
                        Mathf.Lerp(0.9f, 1.05f, passingStat);
            if (playStyles.Has(PlayerPlayStyle.PingedPass) && distance >= 12f)
                speed *= 1.04f;
            if (throughBall)
                speed *= 1.12f;
            else if (lofted)
                speed *= 1.16f;
            return speed;
        }

        private static float ThroughBallLead(float distance) =>
            Mathf.Clamp(2.5f + distance * 0.12f, 2.5f, 6.5f);

        private bool IsOffsidePassTarget(FootballPlayerController candidate, Vector3 ballPosition)
        {
            var candidateProgress = candidate.transform.position.z * TeamDirection;
            if (candidateProgress <= 0f)
                return false;

            return candidateProgress > OffsideLine(ballPosition, TeamDirection) + 0.05f;
        }

        // Both pass selection and attacking runs measure progress toward the opponent's goal.
        internal static float OffsideLine(Vector3 ballPosition, int attackDirection)
        {
            var lastDefenderProgress = float.NegativeInfinity;
            var secondLastDefenderProgress = float.NegativeInfinity;
            // Count the keeper like any other opponent. A defender can be the last player back.
            foreach (var opponent in Registry)
            {
                if (opponent == null || opponent.TeamDirection == attackDirection)
                    continue;

                var progress = opponent.transform.position.z * attackDirection;
                if (progress > lastDefenderProgress)
                {
                    secondLastDefenderProgress = lastDefenderProgress;
                    lastDefenderProgress = progress;
                }
                else if (progress > secondLastDefenderProgress)
                {
                    secondLastDefenderProgress = progress;
                }
            }

            return float.IsNegativeInfinity(secondLastDefenderProgress)
                ? float.PositiveInfinity
                : Mathf.Max(ballPosition.z * attackDirection, secondLastDefenderProgress);
        }

        private float LaneRisk(Vector3 from, Vector3 to, float passDistance, float passSpeed)
        {
            var start = new Vector2(from.x, from.z);
            var end = new Vector2(to.x, to.z);
            var segment = end - start;
            var length = segment.magnitude;
            if (length < 0.5f)
                return 0f;

            var travelTime = Mathf.Clamp(passDistance / Mathf.Max(passSpeed, 1f), 0.18f, 1.4f);
            var risk = 0f;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate.TeamDirection == TeamDirection)
                    continue;

                var currentPosition = new Vector2(candidate.transform.position.x, candidate.transform.position.z);
                var velocity = candidate.Body != null
                    ? new Vector2(candidate.Body.linearVelocity.x, candidate.Body.linearVelocity.z)
                    : Vector2.zero;

                // Estimate where the defender can reach the pass segment during ball travel.
                var initialT = Mathf.Clamp01(Vector2.Dot(currentPosition - start, segment) / (length * length));
                var predictedPosition = currentPosition + velocity * (initialT * travelTime);
                var laneT = Mathf.Clamp01(Vector2.Dot(predictedPosition - start, segment) / (length * length));
                var defenderAtLane = currentPosition + velocity * (laneT * travelTime);
                var distance = Vector2.Distance(defenderAtLane, Vector2.Lerp(start, end, laneT));
                if (distance < 2.4f)
                    risk += Mathf.Lerp(1f, 0.25f, laneT) * (1f - distance / 2.4f);
            }
            return risk;
        }

        private bool CannotCrossOrClear(BallController ball) =>
            !CanPlayBall(ball) || kickLock > 0f ||
            (MatchManager3D.Instance != null && MatchManager3D.Instance.IsThrowInTaker(this));

        public bool AttemptCross(float power01 = 0.68f)
        {
            var ball = BallController.Instance;
            if (CannotCrossOrClear(ball))
                return false;

            // Aim the cross into the box and let an onside runner attack it.
            var attackingProgress = transform.position.z * TeamDirection;
            if (Mathf.Abs(transform.position.x) < 14f || attackingProgress < 8f)
                return false;

            var aimX = IsUserControlled
                ? Application.isMobilePlatform ? mobileMove.x : Input.GetAxisRaw("Horizontal")
                : 0f;
            var forwardAim = IsUserControlled
                ? (Application.isMobilePlatform ? mobileMove.y : Input.GetAxisRaw("Vertical")) * TeamDirection
                : 0f;
            var targetX = Mathf.Clamp(-Mathf.Sign(transform.position.x) * 3.3f + aimX * 3.2f, -6.5f, 6.5f);
            var targetProgress = IsUserControlled
                ? Mathf.Clamp(44f + forwardAim * 2.5f, 39f, 49f)
                : attackingProgress > 42f
                    ? Mathf.Lerp(33f, 37f, passingStat)
                    : Mathf.Clamp(attackingProgress + 9f, 40f, 49f);
            var target = new Vector3(targetX, 0f, targetProgress * TeamDirection);
            var allowOffsideTarget = MatchManager3D.Instance != null &&
                                     MatchManager3D.Instance.HasOffsideRestartExemption(this);
            FootballPlayerController crossReceiver = null;
            // Keep the user's chosen landing point but let an onside runner attack it.
            if (TryFindCrossReceiver(ball.Position, target, allowOffsideTarget,
                    out crossReceiver, out var receiverTarget) && !IsUserControlled)
                target = receiverTarget;
            var flat = new Vector3(target.x - ball.Position.x, 0f, target.z - ball.Position.z);
            if (flat.sqrMagnitude < 0.01f)
                return false;
            var distance = flat.magnitude;
            flat.Normalize();

            var pressureDistance = NearestOpponentDistance(transform.position);
            var crossError = (1f - passingStat) * 1.8f +
                             Mathf.Lerp(1.1f, 0f, Mathf.InverseLerp(1.5f, 6f, pressureDistance)) +
                             (1f - stamina) * 0.6f;
            flat = (flat + transform.right * Random.Range(-crossError * 0.035f, crossError * 0.035f)).normalized;

            var speed = Mathf.Lerp(13.5f, 22.5f, Mathf.Clamp01(power01)) *
                        Mathf.Lerp(0.92f, 1.04f, passingStat);
            var lift = Mathf.Lerp(0.32f, 0.43f, Mathf.InverseLerp(12f, 28f, distance));
            if (crossReceiver != null)
            {
                // With linear drag, horizontal travel per unit of launch speed is
                // (1 - exp(-drag * time)) / drag. Use it to meet the runner at head height.
                var horizontal = speed * 0.92f;
                var travel = distance / horizontal;
                var drag = ball.Body.linearDamping;
                var gravity = Mathf.Abs(Physics.gravity.y);
                var drop = drag < 0.001f
                    ? 0.5f * gravity * travel * travel
                    : gravity * (-Mathf.Log(Mathf.Max(0.01f, 1f - drag * travel)) / drag - travel) / drag;
                var vertical = Mathf.Clamp((1.8f - ball.Position.y + drop) / travel, 0f, horizontal * 0.85f);
                speed = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
                lift = vertical / speed;
            }
            var useLeftFoot = SelectLeftFoot(ball.Position);
            if (!KickDelivery(ball, useLeftFoot, flat, speed, lift, Mathf.Sign(-transform.position.x) * 0.8f))
                return false;
            ball.SetIntendedReceiver(crossReceiver);

            kickLock = 0.34f;
            return true;
        }

        private bool TryFindCrossReceiver(Vector3 ballPosition, Vector3 preferredTarget,
            bool allowOffsideTarget, out FootballPlayerController receiver, out Vector3 target)
        {
            receiver = null;
            target = preferredTarget;
            FootballPlayerController bestReceiver = null;
            var bestScore = float.MaxValue;
            var ballProgress = ballPosition.z * TeamDirection;

            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate == this || candidate.TeamDirection != TeamDirection ||
                    candidate.IsGoalkeeper ||
                    (!allowOffsideTarget && IsOffsidePassTarget(candidate, ballPosition)))
                    continue;

                var candidatePosition = candidate.transform.position;
                var receiverProgress = candidatePosition.z * TeamDirection;
                if (Mathf.Abs(candidatePosition.x) > 20.16f ||
                    receiverProgress < 34f || receiverProgress > 49.5f ||
                    (!IsUserControlled && receiverProgress < ballProgress - 2f))
                    continue;

                var distance = Vector2.Distance(
                    new Vector2(ballPosition.x, ballPosition.z),
                    new Vector2(candidatePosition.x, candidatePosition.z));
                var travelTime = Mathf.Clamp(distance / 19f, 0.3f, 1.1f);
                var receiverBody = candidate.Body;
                var predicted = candidatePosition;
                if (receiverBody != null)
                    predicted += Flat(receiverBody.linearVelocity) * travelTime;

                predicted.x = Mathf.Clamp(predicted.x, -19.5f, 19.5f);
                predicted.z = Mathf.Clamp(predicted.z * TeamDirection, 34f, 49.5f) * TeamDirection;
                var targetDistance = Vector2.Distance(
                    new Vector2(predicted.x, predicted.z),
                    new Vector2(preferredTarget.x, preferredTarget.z));
                if (IsUserControlled && targetDistance > 6f)
                    continue;
                var openness = NearestOpponentDistance(candidatePosition);
                var score = targetDistance - Mathf.Min(openness, 8f) * 0.28f -
                            physicalStat * 0.65f;
                if (score >= bestScore)
                    continue;

                bestScore = score;
                bestReceiver = candidate;
                target = predicted;
            }

            receiver = bestReceiver;
            return bestReceiver != null;
        }

        internal Vector3 ThrowInOrigin(Vector3 direction)
        {
            if (motion != null)
                return motion.ThrowInOrigin(direction);
            return transform.position + Vector3.up * 2.05f + transform.forward * 0.12f;
        }

        internal bool KickDelivery(BallController ball, bool leftFoot, Vector3 direction,
            float speed, float lift, float curve = 0f)
        {
            // A whistle cancels the animation, pass credit and follow-up run.
            if (!ball.TryBeginKick(this))
                return false;
            motion?.TriggerPass(leftFoot, direction, speed, lift, curve, ball.Position.y - transform.position.y);
            ball.Kick(direction, speed, lift, transform, curve);
            return true;
        }

        public bool AttemptClearance()
        {
            var ball = BallController.Instance;
            if (CannotCrossOrClear(ball))
                return false;

            // Send danger away from the middle and upfield when a defender is pressed near goal.
            var side = Mathf.Abs(transform.position.x) > 2f
                ? Mathf.Sign(transform.position.x)
                : (Random.value < 0.5f ? -1f : 1f);
            var direction = new Vector3(side * 0.48f, 0f, TeamDirection * 0.88f).normalized;
            var useLeftFoot = SelectLeftFoot(ball.Position);
            if (!KickDelivery(ball, useLeftFoot, direction, Mathf.Lerp(19f, 22f, physicalStat), 0.22f))
                return false;

            kickLock = 0.42f;
            return true;
        }
    }
}
