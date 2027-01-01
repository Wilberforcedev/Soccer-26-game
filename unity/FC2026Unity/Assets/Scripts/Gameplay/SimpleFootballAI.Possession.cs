using FC2026.Core;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class SimpleFootballAI
    {
        private void UpdateOnBall(BallController ball, Vector3 ballFlat)
        {
            var goalZ = attackDirection * 52.5f;
            var distanceToGoal = Mathf.Abs(goalZ - ballFlat.z);
            var opponent = NearestOpponent(ballFlat, out var opponentDistance);

            var goal = new Vector3(0f, 0f, goalZ);
            var toGoal = goal - ballFlat;
            toGoal.y = 0f;
            var direction = toGoal.sqrMagnitude > 0.01f ? toGoal.normalized : new Vector3(0f, 0f, attackDirection);

            if (opponentDistance < 3.4f && opponent != null)
            {
                var away = ballFlat - Flat(opponent.transform.position);
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                    direction = (direction + away.normalized * 1.15f).normalized;
            }

            if (HandleSetPiece(ballFlat, goal))
                return;

            // The action timer delays the next decision while the dribble continues.
            MoveTowards(AvoidCrowding(ballFlat + direction * 6f), moveSpeed * 0.96f, 20f);
            if (actionTimer > 0f)
                return;

            ChooseAttack(ballFlat, goal, distanceToGoal, opponentDistance);
        }

        // A taker waiting for the action timer must also stay out of the open-play decision.
        private bool HandleSetPiece(Vector3 ballFlat, Vector3 goal)
        {
            var match = MatchManager3D.Instance;
            if (match == null)
                return false;

            if (match.IsKickoffTaker(controller))
            {
                Brake();
                if (actionTimer <= 0f)
                {
                    if (!controller.AttemptPass(false))
                        controller.AttemptClearance();
                    actionTimer = 0.35f;
                }
                return true;
            }

            if (controller.IsUserControlled)
                return false;

            if (match.IsThrowInTaker(controller))
            {
                if (actionTimer > 0f)
                {
                    Brake();
                    return true;
                }

                actionTimer = Random.Range(0.3f, 0.45f);
                if (controller.AttemptPass(false))
                    return true;

                actionTimer = 0.2f;
                Brake();
                return true;
            }

            if (match.IsFreeKickTaker(controller))
            {
                if (actionTimer > 0f)
                {
                    Brake();
                    return true;
                }

                var kickDistance = Vector3.Distance(ballFlat, goal);
                var viableKickAngle = HasShootingAngle(ballFlat, goal.z);
                if (kickDistance <= 32f && viableKickAngle &&
                    controller.AttemptShot(false, false))
                {
                    actionTimer = 1.1f;
                    return true;
                }

                if (controller.AttemptPass(false, lofted: true) ||
                    controller.AttemptPass(false) ||
                    controller.AttemptClearance())
                {
                    actionTimer = 1.1f;
                    return true;
                }

                actionTimer = 0.25f;
                Brake();
                return true;
            }

            if (match.IsPenaltyTaker(controller))
            {
                if (controller.AttemptShot(false, false))
                {
                    actionTimer = 1.2f;
                    return true;
                }

                Brake();
                return true;
            }

            return false;
        }

        private void ChooseAttack(Vector3 ballFlat, Vector3 goal, float distanceToGoal, float opponentDistance)
        {
            var goalZ = goal.z;

            var pressured = opponentDistance < 3.2f;
            var shotTargetX = controller.SelectShotTargetX();
            var shotTarget = new Vector3(shotTargetX, 0f, goalZ);
            var clearShootingLane = opponentDistance > 2.4f &&
                                    HasClearShootingLane(ballFlat, shotTarget);
            // Near the corner, the ball can be close to the goal line but still a long way from the goalmouth.
            var shootingDistance = Vector3.Distance(ballFlat, goal);
            var viableShotAngle = HasShootingAngle(ballFlat, goalZ);
            var closeRange = shootingDistance < 18f;
            var longRangeOpportunity = shootingDistance < 27f && opponentDistance > 5.5f;
            var finesseShotChance = 0.22f +
                                    (controller.PlayStyles.Has(PlayerPlayStyle.FinesseShot) ? 0.3f : 0f) +
                                    (Mathf.Abs(ballFlat.x) > 10f ? 0.12f : 0f);
            finesseShotChance = Mathf.Clamp01(finesseShotChance);
            var shotChance = Mathf.Clamp01(
                Mathf.Lerp(0.28f, 0.72f, controller.ShootingStat) + difficultyDecisionBonus +
                (trailingLate ? 0.12f : 0f));
            var passPreference = Mathf.Clamp01(
                Mathf.Lerp(0.62f, 0.82f, controller.PassingStat) + difficultyDecisionBonus -
                (trailingLate ? 0.12f : 0f) + (protectingLateLead ? 0.06f : 0f));
            var throughBallChance = tacticPreset == MatchTacticPreset.CounterAttack ? 0.42f : 0.24f;
            throughBallChance = Mathf.Clamp01(throughBallChance +
                (trailingLate ? 0.12f : 0f) - (protectingLateLead ? 0.12f : 0f));

            var underImmediatePressure = opponentDistance < 3.1f;
            var deepDefensiveThird = ballFlat.z * attackDirection < -24f;
            if (role == PlayerRole.Defender && deepDefensiveThird &&
                underImmediatePressure && Random.value < 0.55f)
            {
                actionTimer = Random.Range(0.55f, 0.85f);
                if (controller.AttemptClearance())
                    return;
            }

            // Counter-attacking sides look earlier for a runner in behind. If no
            // runner is available, try a safer pass before delaying the next decision.
            if (pressured && Random.value < passPreference)
            {
                actionTimer = Random.Range(0.35f, 0.65f);
                if (TryPass(throughBallChance))
                    return;
            }

            // Take routine close chances, but only attempt longer shots when
            // there is room and the player's shooting skill supports it.
            if (viableShotAngle && clearShootingLane &&
                (closeRange || (longRangeOpportunity && Random.value < shotChance)))
            {
                actionTimer = Random.Range(0.45f, 0.8f);
                if (controller.AttemptShot(false, Random.value < finesseShotChance, shotTargetX))
                    return;
            }

            var inCrossingArea = Mathf.Abs(ballFlat.x) > 16f &&
                                 distanceToGoal > 8f && distanceToGoal < 27f;
            if (inCrossingArea && HasAttackingRunnerInBox(ballFlat) &&
                Random.value < Mathf.Lerp(0.48f, 0.78f, controller.PassingStat))
            {
                actionTimer = Random.Range(0.55f, 0.9f);
                if (controller.AttemptCross())
                    return;
            }

            var shouldPass = pressured || distanceToGoal > 34f ||
                             Random.value < Mathf.Clamp01(
                                 Mathf.Lerp(0.22f, 0.42f, controller.PassingStat) +
                                 difficultyDecisionBonus * 0.5f);
            if (shouldPass)
            {
                actionTimer = Random.Range(0.4f, 0.75f);
                TryPass(throughBallChance);
            }
        }

        private bool TryPass(float throughBallChance)
        {
            var tryThroughBall = Random.value < throughBallChance;
            return controller.AttemptPass(tryThroughBall) ||
                   (tryThroughBall && controller.AttemptPass(false));
        }

        private static bool HasShootingAngle(Vector3 ballFlat, float goalZ) =>
            Mathf.Abs(ballFlat.x) <= 3.66f || GoalAngleDegrees(ballFlat, goalZ) >= 8f;

        private static float GoalAngleDegrees(Vector3 from, float goalZ)
        {
            const float halfGoalWidth = 3.66f;
            var leftPost = new Vector2(-halfGoalWidth - from.x, goalZ - from.z);
            var rightPost = new Vector2(halfGoalWidth - from.x, goalZ - from.z);
            if (leftPost.sqrMagnitude < 0.0001f || rightPost.sqrMagnitude < 0.0001f)
                return 180f;

            return Vector2.Angle(leftPost, rightPost);
        }

        private bool HasAttackingRunnerInBox(Vector3 ballFlat)
        {
            var onsideLimit = FindOnsideAttackLimit(ballFlat);
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == controller ||
                    candidate.TeamDirection != attackDirection || candidate.IsGoalkeeper)
                    continue;

                var position = Flat(candidate.transform.position);
                if (!float.IsPositiveInfinity(onsideLimit) &&
                    position.z * attackDirection > onsideLimit + 0.05f)
                    continue;

                var distanceToGoal = Mathf.Abs(attackDirection * 52.5f - position.z);
                if (distanceToGoal < 18f && Mathf.Abs(position.x) < 19f)
                    return true;
            }

            return false;
        }

        private bool HasClearShootingLane(Vector3 ballFlat, Vector3 goal)
        {
            var shot = goal - ballFlat;
            shot.y = 0f;
            var shotLengthSquared = shot.sqrMagnitude;
            if (shotLengthSquared < 0.01f)
                return false;

            foreach (var opponent in FootballPlayerController.All)
            {
                if (opponent == null || opponent.TeamDirection == attackDirection || opponent.IsGoalkeeper)
                    continue;

                var position = Flat(opponent.transform.position);
                var alongShot = Vector3.Dot(position - ballFlat, shot) / shotLengthSquared;
                // The shot decision checks close pressure and the goalkeeper separately.
                if (alongShot <= 0.05f || alongShot >= 0.92f)
                    continue;

                var nearestPoint = ballFlat + shot * alongShot;
                if ((position - nearestPoint).sqrMagnitude < 1.44f)
                    return false;
            }

            return true;
        }
    }
}
