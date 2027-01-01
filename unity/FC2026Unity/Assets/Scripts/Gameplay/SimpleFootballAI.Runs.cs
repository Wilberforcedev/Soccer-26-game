using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class SimpleFootballAI
    {
        public static bool TriggerCurvedRun(FootballPlayerController carrier)
        {
            var ball = BallController.Instance;
            if (carrier == null || ball == null || ball.Owner == null ||
                ball.Owner.TeamId != carrier.TeamId)
                return false;

            var ballFlat = Flat(ball.Position);
            SimpleFootballAI runner = null;
            var bestScore = float.MaxValue;

            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == carrier ||
                    candidate.TeamDirection != carrier.TeamDirection ||
                    candidate.IsGoalkeeper || candidate.IsUserControlled)
                    continue;

                var candidateAi = candidate.GetComponent<SimpleFootballAI>();
                if (candidateAi == null)
                    continue;

                var position = Flat(candidate.transform.position);
                var forwardGap = (position.z - ballFlat.z) * carrier.TeamDirection;
                var distance = Vector3.Distance(position, ballFlat);
                if (distance > 24f || forwardGap < -8f || forwardGap > 22f)
                    continue;

                var score = distance + Mathf.Abs(forwardGap - 6f) * 0.12f;
                score += candidate.Role switch
                {
                    PlayerRole.Forward => -4f,
                    PlayerRole.Defender => 3f,
                    _ => 0f
                };
                if (score < bestScore)
                {
                    bestScore = score;
                    runner = candidateAi;
                }
            }

            if (runner == null)
                return false;

            var start = Flat(runner.transform.position);
            var startProgress = start.z * carrier.TeamDirection;
            var targetProgress = Mathf.Min(startProgress + 16f, 48f);
            targetProgress = Mathf.Min(targetProgress, runner.SafeRunLimit(ballFlat));
            // A teammate can win the selection but have too little onside space to start a run.
            if (targetProgress - startProgress < 2.5f)
                return false;

            var chosenSide = 1f;
            var bestSpace = float.NegativeInfinity;
            for (var side = -1; side <= 1; side += 2)
            {
                var targetX = Mathf.Clamp(start.x + side * 5.5f, -27f, 27f);
                var nearestOpponent = float.MaxValue;
                foreach (var opponent in FootballPlayerController.All)
                {
                    if (opponent == null || opponent.TeamDirection == carrier.TeamDirection)
                        continue;

                    var opponentPosition = Flat(opponent.transform.position);
                    nearestOpponent = Mathf.Min(nearestOpponent,
                        Vector2.Distance(new Vector2(targetX, targetProgress * carrier.TeamDirection),
                            new Vector2(opponentPosition.x, opponentPosition.z)));
                }

                if (nearestOpponent > bestSpace)
                {
                    bestSpace = nearestOpponent;
                    chosenSide = side;
                }
            }

            runner.BeginCurvedRun(new Vector3(
                Mathf.Clamp(start.x + chosenSide * 5.5f, -27f, 27f),
                0f,
                targetProgress * carrier.TeamDirection), chosenSide);
            return true;
        }

        private void BeginCurvedRun(Vector3 target, float side)
        {
            triggeredRunStart = Flat(transform.position);
            triggeredRunTarget = target;
            triggeredRunSide = side;
            triggeredRunTime = 4.5f;
        }

        internal void OfferReturnPass(FootballPlayerController carrier)
        {
            returnCarrier = null;
            if (goalkeeper || carrier == null)
                return;

            var origin = Flat(carrier.transform.position);
            var offset = Flat(transform.position) - origin;
            if (offset.sqrMagnitude > 16f * 16f)
                return;

            // Choose once so two similarly open lanes don't cause a zigzag.
            var left = ReturnTarget(origin, -1f);
            var right = ReturnTarget(origin, 1f);
            returnSide = ReturnScore(origin, left) > ReturnScore(origin, right) ? -1f : 1f;
            returnCarrier = carrier;
            returnUntil = Time.time + 2.2f;
        }

        private Vector3 ReturnTarget(Vector3 origin, float side)
        {
            var depth = role == PlayerRole.Defender ? -5f : 3f;
            return new Vector3(Mathf.Clamp(origin.x + side * 7f, -29f, 29f), 0f,
                origin.z + depth * attackDirection);
        }

        private float ReturnScore(Vector3 origin, Vector3 target)
        {
            if ((target - origin).sqrMagnitude < 25f)
                return float.NegativeInfinity;
            NearestOpponent(target, out var space);
            NearestOpponent((origin + target) * 0.5f, out var lane);
            return Mathf.Min(space, 6f) + Mathf.Min(lane, 4f) -
                   Vector3.Distance(Flat(transform.position), target) * 0.45f;
        }

        private void UpdateAttackingRun(Vector3 ballFlat, float distToBall)
        {
            var push = role switch
            {
                PlayerRole.Forward => 11.5f,
                PlayerRole.Midfielder => 6.5f,
                PlayerRole.Defender => 2.5f,
                _ => 0f
            };

            if (trailingLate)
                push *= 1.28f;
            else if (protectingLateLead)
                push *= 0.68f;

            var ballProgress = Mathf.InverseLerp(-48f, 38f, ballFlat.z * attackDirection);
            var runDepth = Mathf.Lerp(0.65f, 1.05f, ballProgress);
            var target = anchor + new Vector3(0f, 0f, attackDirection * push * runDepth);

            // Wide players hold the far side. Central attackers drift away from the ball.
            var ballSide = Mathf.Clamp(ballFlat.x / 24f, -1f, 1f);
            var homeSide = Mathf.Abs(anchor.x) > 7f
                ? Mathf.Sign(anchor.x)
                : Mathf.Abs(ballSide) > 0.1f
                    ? -Mathf.Sign(ballSide)
                    : decisionOffset < 5f ? -1f : 1f;
            var laneWidth = role switch
            {
                PlayerRole.Forward => 2f,
                PlayerRole.Midfielder => 3.8f,
                PlayerRole.Defender => 1.4f,
                _ => 0f
            };
            var laneShift = homeSide * Mathf.Abs(ballSide) * laneWidth;
            var ballSupport = role == PlayerRole.Midfielder ? 0.14f : 0.08f;
            target.x = Mathf.Lerp(anchor.x + laneShift, ballFlat.x, ballSupport);
            target.x += Mathf.Sin(Time.time * 0.42f + decisionOffset) *
                        (role == PlayerRole.Midfielder ? 1.8f : 1.2f);

            if (role == PlayerRole.Forward)
                target.z = Mathf.Lerp(target.z, ballFlat.z + attackDirection * 8f, 0.28f);
            else if (role == PlayerRole.Midfielder)
                target.z = Mathf.Lerp(target.z, ballFlat.z + attackDirection * 3.5f, 0.12f);

            if (triggeredRunTime > 0f)
            {
                var runProgress = 1f - triggeredRunTime / 4.5f;
                var curveOffset = Mathf.Sin(runProgress * Mathf.PI) * triggeredRunSide * 3.2f;
                var runTarget = Vector3.Lerp(triggeredRunStart, triggeredRunTarget, runProgress);
                target.x = runTarget.x + curveOffset;
                target.z = runTarget.z;
            }
            else if (returnCarrier != null)
            {
                target = ReturnTarget(ballFlat, returnSide);
            }
            else if (TryGetAutomaticWideRunTarget(ballFlat, out var wideRunTarget))
            {
                target = wideRunTarget;
            }

            target.x = Mathf.Clamp(target.x, -27f, 27f);
            target.z = Mathf.Clamp(target.z, -48f, 48f);

            // Leave room for the ball carrier and make a supporting angle.
            if (distToBall < 5f)
            {
                var away = Flat(transform.position) - ballFlat;
                if (away.sqrMagnitude > 0.01f)
                    target += away.normalized * 3f;
            }

            var speed = role == PlayerRole.Forward ? moveSpeed * sprintMultiplier : moveSpeed;
            var finalTarget = AvoidCrowding(target);

            // Apply the offside limit after spacing and crowd avoidance so neither
            // adjustment can send a support runner beyond the defensive line.
            finalTarget.z = Mathf.Min(finalTarget.z * attackDirection, SafeRunLimit(ballFlat)) * attackDirection;

            MoveTowards(finalTarget, speed, 18f);
        }

        private bool TryGetAutomaticWideRunTarget(Vector3 ballFlat, out Vector3 target)
        {
            target = Vector3.zero;
            var ball = BallController.Instance;
            var wideSide = Mathf.Sign(ballFlat.x);
            var ballProgress = ballFlat.z * attackDirection;
            if (ball == null || ball.Owner == null ||
                ball.Owner.TeamDirection != attackDirection ||
                Mathf.Abs(ballFlat.x) < 12f || ballProgress < -3f)
                return false;

            SimpleFootballAI runner = null;
            var bestScore = float.MaxValue;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate.IsUserControlled ||
                    candidate.TeamDirection != attackDirection ||
                    candidate.IsGoalkeeper ||
                    (candidate.Role != PlayerRole.Defender && candidate.Role != PlayerRole.Midfielder) ||
                    Mathf.Sign(candidate.HomePosition.x) != wideSide ||
                    Mathf.Abs(candidate.HomePosition.x) < 7f)
                    continue;

                var position = Flat(candidate.transform.position);
                var distance = Vector3.Distance(position, ballFlat);
                var forwardGap = (position.z - ballFlat.z) * attackDirection;
                if (distance > 23f || forwardGap < -16f || forwardGap > 14f)
                    continue;

                // Prefer the nearest wide support player, with a slight preference
                // for defenders to overlap and midfielders to underlap.
                var score = distance + Mathf.Abs(forwardGap - 2f) * 0.08f;
                if (candidate.Role == PlayerRole.Defender)
                    score -= 0.35f;

                var candidateAi = candidate.GetComponent<SimpleFootballAI>();
                if (candidateAi != null && score < bestScore)
                {
                    bestScore = score;
                    runner = candidateAi;
                }
            }

            // Each teammate ranks the same candidates. Only the winner leaves the normal support pattern.
            if (runner != this)
                return false;

            var overlap = role == PlayerRole.Defender;
            var forwardDistance = overlap ? 9f : 7f;
            var targetProgress = Mathf.Min(ballProgress + forwardDistance, 47f);
            targetProgress = Mathf.Min(targetProgress, SafeRunLimit(ballFlat));
            if (targetProgress - transform.position.z * attackDirection < 2f)
                return false;

            var targetX = ballFlat.x + wideSide * (overlap ? 6.5f : -5.5f);
            targetX = Mathf.Clamp(targetX, -25.5f, 25.5f);
            foreach (var opponent in FootballPlayerController.All)
            {
                if (opponent == null || opponent.TeamDirection == attackDirection)
                    continue;

                var opponentPosition = Flat(opponent.transform.position);
                if (Vector2.Distance(new Vector2(targetX, targetProgress * attackDirection),
                        new Vector2(opponentPosition.x, opponentPosition.z)) < 3.25f)
                    return false;
            }

            target = new Vector3(targetX, 0f, targetProgress * attackDirection);
            return true;
        }

        // Runners may always advance to halfway, even against a very high line.
        private float SafeRunLimit(Vector3 ballFlat) =>
            Mathf.Max(0f, FindOnsideAttackLimit(ballFlat) - 0.75f);

        private void ClearOffsideLane(BallController ball, Vector3 ballFlat, Vector3 self)
        {
            var laneX = ballFlat.x + ball.Velocity.x * 0.2f;
            var offset = self.x - laneX;
            var side = Mathf.Abs(offset) < 0.1f ? -Mathf.Sign(laneX) : Mathf.Sign(offset);
            var targetX = Mathf.Abs(offset) < 2.5f ? laneX + side * 2.5f : self.x;
            var targetZ = Mathf.Min(self.z * attackDirection, FindOnsideAttackLimit(ballFlat) - 1f);
            MoveTowards(new Vector3(Mathf.Clamp(targetX, -33.5f, 33.5f), 0f, targetZ * attackDirection),
                moveSpeed, 18f);
        }

        private float FindOnsideAttackLimit(Vector3 ballFlat) =>
            FootballPlayerController.OffsideLine(ballFlat, attackDirection);
    }
}
