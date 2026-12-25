using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    public enum MatchTacticPreset
    {
        Balanced,
        HighPress,
        CounterAttack
    }

    public enum MatchDifficultyPreset
    {
        Easy,
        Standard,
        Hard
    }

    [RequireComponent(typeof(FootballPlayerController))]
    public sealed class SimpleFootballAI : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 6.9f;
        [SerializeField] private float sprintMultiplier = 1.2f;
        [SerializeField] private float pressSpeedMultiplier = 1.1f;

        private FootballPlayerController controller;
        private FootballMotionAnimator motion;
        private Rigidbody body;
        private Vector3 anchor;
        private int attackDirection = 1;
        private PlayerRole role = PlayerRole.Midfielder;
        private bool goalkeeper;
        private float configuredSpeedMultiplier = 1f;
        private float difficultySpeedMultiplier = 1f;
        private float difficultyDecisionBonus;
        private float decisionOffset;
        private float actionTimer;
        private float situationRefreshTimer;
        private bool trailingLate;
        private bool protectingLateLead;
        private float diveTimer;
        private MatchTacticPreset tacticPreset = MatchTacticPreset.Balanced;
        private Vector3 triggeredRunStart;
        private Vector3 triggeredRunTarget;
        private float triggeredRunSide;
        private float triggeredRunTime;
        private FootballPlayerController returnCarrier;
        private float returnUntil;
        private float returnSide;


        public int TeamDirection => attackDirection;
        public MatchTacticPreset TacticPreset => tacticPreset;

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

        public void SetTacticPreset(MatchTacticPreset preset) => tacticPreset = preset;

        public void SetDifficultyPreset(MatchDifficultyPreset preset)
        {
            switch (preset)
            {
                case MatchDifficultyPreset.Easy:
                    difficultySpeedMultiplier = 0.88f;
                    difficultyDecisionBonus = -0.12f;
                    break;
                case MatchDifficultyPreset.Hard:
                    difficultySpeedMultiplier = 1.08f;
                    difficultyDecisionBonus = 0.08f;
                    break;
                default:
                    difficultySpeedMultiplier = 1f;
                    difficultyDecisionBonus = 0f;
                    break;
            }
        }

        public void FlipSides()
        {
            attackDirection = -attackDirection;
            anchor = new Vector3(-anchor.x, anchor.y, -anchor.z);
        }

        public void Configure(Vector3 homePosition, int direction, PlayerRole assignedRole, float speedMultiplier = 1f)
        {
            anchor = homePosition;
            attackDirection = direction >= 0 ? 1 : -1;
            role = assignedRole;
            goalkeeper = assignedRole == PlayerRole.Goalkeeper;
            configuredSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.82f, 1.18f);
            decisionOffset = Random.Range(0f, 10f);
            actionTimer = Random.Range(0.1f, 0.45f);
        }

        private void Awake()
        {
            controller = GetComponent<FootballPlayerController>();
            body = GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void Start()
        {
            if (anchor == Vector3.zero)
                anchor = transform.position;
            motion = GetComponent<FootballMotionAnimator>();
        }

        private void FixedUpdate()
        {
            var ball = BallController.Instance;
            if (ball == null || controller == null)
                return;

            if (MatchManager3D.IsCornerPrep)
            {
                if (controller.IsUserControlled)
                    return;
                if (controller == MatchManager3D.Instance?.CornerPrepTaker)
                {
                    Brake();
                    return;
                }

                PositionForCorner();
                return;
            }

            var match = MatchManager3D.Instance;
            if (!MatchManager3D.IsCornerPrep && match != null &&
                match.CornerPlayersPositioning && !controller.IsUserControlled &&
                controller != match.CornerPrepTaker)
            {
                PositionForCorner();
                return;
            }

            if (match != null && match.ShouldHoldForSetPiece(controller))
            {
                Brake();
                return;
            }

            if (!MatchManager3D.IsLive)
            {
                Brake();
                return;
            }

            if (motion == null)
                motion = GetComponent<FootballMotionAnimator>();

            actionTimer = Mathf.Max(0f, actionTimer - Time.fixedDeltaTime);
            triggeredRunTime = Mathf.Max(0f, triggeredRunTime - Time.fixedDeltaTime);
            diveTimer = Mathf.Max(0f, diveTimer - Time.fixedDeltaTime);
            situationRefreshTimer -= Time.fixedDeltaTime;
            if (situationRefreshTimer <= 0f)
            {
                situationRefreshTimer = 1.5f;
                RefreshMatchSituation(match);
            }

            // The selected player is moved and acted by FootballPlayerController.
            if (controller.IsUserControlled)
                return;

            if (goalkeeper)
                UpdateGoalkeeper(ball);
            else
                UpdateOutfield(ball);
        }

        private void PositionForCorner()
        {
            var match = MatchManager3D.Instance;
            if (match == null || controller == null)
            {
                Brake();
                return;
            }

            var direction = match.CornerPrepDirection;
            var slot = Mathf.FloorToInt(decisionOffset * 2.3f);
            var lane = slot % 7 - 3;
            Vector3 target;
            if (attackDirection == direction)
            {
                var depth = 4f + (slot % 4) * 2.7f;
                target = new Vector3(lane * 3.8f, 0f, direction * (52.5f - depth));
            }
            else
            {
                var goalZ = -direction * 52.5f;
                var depth = 1.5f + (slot % 4) * 2.4f;
                target = new Vector3(lane * 3.2f, 0f, goalZ + direction * depth);
            }

            target.x = Mathf.Clamp(target.x, -16f, 16f);
            MoveTowards(target, moveSpeed * 0.78f, 18f);
        }

        private void RefreshMatchSituation(MatchManager3D match)
        {
            trailingLate = false;
            protectingLateLead = false;
            if (match == null || controller == null || controller.TeamId == 1)
                return;

            var goalDifference = match.GetGoalDifferenceForTeam(controller.TeamId);
            var timeRemaining = match.RemainingMatchFraction;
            trailingLate = goalDifference < 0 && timeRemaining <= 0.35f;
            protectingLateLead = goalDifference > 0 && timeRemaining <= 0.2f;
        }

        private void UpdateOutfield(BallController ball)
        {
            var self = Flat(transform.position);
            var ballFlat = Flat(ball.Position);
            var distToBall = Vector3.Distance(self, ballFlat);
            var owner = ball.Owner;
            if (returnCarrier != null && (owner != returnCarrier || Time.time >= returnUntil || distToBall >= 18f))
                returnCarrier = null;

            if (owner == controller)
            {
                UpdateOnBall(ball, ballFlat);
                return;
            }

            // A save or deflection does not put a flagged runner back onside.
            // Leave the lane before considering a pass, header or rebound.
            var match = MatchManager3D.Instance;
            if (owner == null && match != null && match.IsPendingOffside(controller))
            {
                var laneX = ballFlat.x + ball.Velocity.x * 0.2f;
                var offset = self.x - laneX;
                var side = Mathf.Abs(offset) < 0.1f ? -Mathf.Sign(laneX) : Mathf.Sign(offset);
                var targetX = Mathf.Abs(offset) < 2.5f ? laneX + side * 2.5f : self.x;
                var targetZ = Mathf.Min(self.z * attackDirection, FindOnsideAttackLimit(ballFlat) - 1f);
                MoveTowards(new Vector3(Mathf.Clamp(targetX, -33.5f, 33.5f), 0f, targetZ * attackDirection),
                    moveSpeed, 18f);
                return;
            }

            if (owner != null && owner.TeamDirection == attackDirection)
            {
                UpdateAttackingRun(ballFlat, distToBall);
                return;
            }

            var plan = GetTeamPlan(ball, ballFlat, match);
            if (plan.Chaser == controller)
            {
                if (owner == null)
                    ChaseLooseBall(ball, ballFlat, distToBall, plan.Target);
                else
                    PressBall(owner, ballFlat, distToBall);
                return;
            }

            if (plan.Cover == controller)
            {
                if (owner == null)
                    MoveTowards(AvoidCrowding(plan.CoverTarget), moveSpeed * 0.94f, 19f);
                else
                    CoverPassingLane(ballFlat);
                return;
            }

            UpdateDefensiveShape(ballFlat);
        }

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

            var match = MatchManager3D.Instance;
            if (match != null && match.IsKickoffTaker(controller))
            {
                Brake();
                if (actionTimer <= 0f)
                {
                    if (!controller.AttemptPass(false))
                        controller.AttemptClearance();
                    actionTimer = 0.35f;
                }
                return;
            }

            if (!controller.IsUserControlled && match != null && match.IsThrowInTaker(controller))
            {
                if (actionTimer > 0f)
                {
                    Brake();
                    return;
                }

                actionTimer = Random.Range(0.3f, 0.45f);
                if (controller.AttemptPass(false))
                    return;

                actionTimer = 0.2f;
                Brake();
                return;
            }

            if (!controller.IsUserControlled && match != null && match.IsFreeKickTaker(controller))
            {
                if (actionTimer > 0f)
                {
                    Brake();
                    return;
                }

                var kickDistance = Vector3.Distance(ballFlat, goal);
                var viableKickAngle = Mathf.Abs(ballFlat.x) <= 3.66f ||
                                      GoalAngleDegrees(ballFlat, goalZ) >= 8f;
                if (kickDistance <= 32f && viableKickAngle &&
                    controller.AttemptShot(false, false))
                {
                    actionTimer = 1.1f;
                    return;
                }

                if (controller.AttemptPass(false, lofted: true) ||
                    controller.AttemptPass(false) ||
                    controller.AttemptClearance())
                {
                    actionTimer = 1.1f;
                    return;
                }

                actionTimer = 0.25f;
                Brake();
                return;
            }

            if (!controller.IsUserControlled && match != null && match.IsPenaltyTaker(controller))
            {
                if (controller.AttemptShot(false, false))
                {
                    actionTimer = 1.2f;
                    return;
                }

                Brake();
                return;
            }

            MoveTowards(AvoidCrowding(ballFlat + direction * 6f), moveSpeed * 0.96f, 20f);

            if (actionTimer > 0f)
                return;

            var pressured = opponentDistance < 3.2f;
            var shotTargetX = controller.SelectShotTargetX();
            var shotTarget = new Vector3(shotTargetX, 0f, goalZ);
            var clearShootingLane = opponentDistance > 2.4f &&
                                    HasClearShootingLane(ballFlat, shotTarget);
            var shootingDistance = Vector3.Distance(ballFlat, goal);
            var viableShotAngle = Mathf.Abs(ballFlat.x) <= 3.66f ||
                                  GoalAngleDegrees(ballFlat, goalZ) >= 8f;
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
                var tryThroughBall = Random.value < throughBallChance;
                if (controller.AttemptPass(tryThroughBall) ||
                    (tryThroughBall && controller.AttemptPass(false)))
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
                var tryThroughBall = Random.value < throughBallChance;
                if (controller.AttemptPass(tryThroughBall) ||
                    (tryThroughBall && controller.AttemptPass(false)))
                    return;
            }
        }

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
                // Ignore players beside the ball or on the goal line; pressure and the
                // goalkeeper are handled separately by the shot decision.
                if (alongShot <= 0.05f || alongShot >= 0.92f)
                    continue;

                var nearestPoint = ballFlat + shot * alongShot;
                if ((position - nearestPoint).sqrMagnitude < 1.44f)
                    return false;
            }

            return true;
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

            // Keep teammates in useful lanes: wide players hold the far side,
            // while central attackers can drift into the channel away from the ball.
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

        private float FindOnsideAttackLimit(Vector3 ballFlat)
        {
            var lastDefender = float.NegativeInfinity;
            var secondLastDefender = float.NegativeInfinity;

            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate.TeamDirection == attackDirection)
                    continue;

                var goalSidePosition = candidate.transform.position.z * attackDirection;
                if (goalSidePosition > lastDefender)
                {
                    secondLastDefender = lastDefender;
                    lastDefender = goalSidePosition;
                }
                else if (goalSidePosition > secondLastDefender)
                {
                    secondLastDefender = goalSidePosition;
                }
            }

            return float.IsNegativeInfinity(secondLastDefender)
                ? float.PositiveInfinity
                : Mathf.Max(ballFlat.z * attackDirection, secondLastDefender);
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
                    // Stay between the opponent and our own goal instead of
                    // running directly toward the opponent and opening space behind.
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
                // Step around the near shoulder instead of lunging through the carrier.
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

        private void DistributeFromGoal(BallController ball)
        {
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
            motion?.TriggerPass(ball.IsHeldByKeeper ? controller.PrefersLeftFoot : side < 0f);
            ball.Kick(clearance, 25f, 0.42f, transform);
        }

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
                // Settle facing upfield instead of carrying a save back towards the line.
                Brake(26f);
                var upfield = Quaternion.LookRotation(Vector3.forward * attackDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, upfield, 12f * Time.fixedDeltaTime);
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
            if (ball.Owner == null && towardGoalSpeed > 2.5f && distanceToGoal < 18f &&
                PitchBoundary.TryProjectShotOnTarget(position.x, position.y, position.z,
                    velocity.x, velocity.y, velocity.z, -attackDirection, ball.WorldRadius, Physics.gravity.y,
                    out var timeToGoalLine, out var predictedX) &&
                timeToGoalLine > 0.05f && timeToGoalLine < 1.85f)
            {
                var interceptTime = PitchBoundary.KeeperInterceptTime(
                    position.z, velocity.z, selfFlat.z, timeToGoalLine);
                var inFront = interceptTime < timeToGoalLine;
                if (inFront)
                    predictedX = position.x + velocity.x * interceptTime;
                var interceptTarget = new Vector3(Mathf.Clamp(predictedX, -4.5f, 4.5f),
                    0f, inFront ? selfFlat.z : goalZ);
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

        private struct TeamPlan
        {
            public double Tick;
            public BallController Ball;
            public FootballPlayerController Owner, Receiver, Press, User, Chaser, Cover;
            public Vector3 Target, CoverTarget;
        }

        // Decide before the first teammate moves. Later players must not see a
        // different winner just because that player's velocity has changed.
        private static readonly TeamPlan[] Plans = new TeamPlan[2];

        private TeamPlan GetTeamPlan(BallController ball, Vector3 origin, MatchManager3D match)
        {
            ref var plan = ref Plans[attackDirection > 0 ? 0 : 1];
            var owner = ball.Owner;
            var receiver = ball.IntendedReceiver;
            var press = FootballPlayerController.SecondaryPressPlayer;
            var user = FootballPlayerController.ActiveUserPlayer;
            if (Time.inFixedTimeStep && plan.Ball == ball && plan.Tick == Time.fixedTimeAsDouble &&
                plan.Owner == owner && plan.Receiver == receiver && plan.Press == press && plan.User == user)
                return plan;

            plan = new TeamPlan
            {
                Tick = Time.fixedTimeAsDouble, Ball = ball, Owner = owner,
                Receiver = receiver, Press = press, User = user, Target = origin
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

            var best = float.PositiveInfinity;
            foreach (var mate in FootballPlayerController.All)
            {
                if (mate == null || mate.TeamDirection != attackDirection || mate == plan.Chaser ||
                    mate.IsUserControlled || mate.IsGoalkeeper || (mate.Role == PlayerRole.Defender) != marking)
                    continue;
                if (marking && match != null && match.IsPendingOffside(mate))
                    continue;
                var arrival = EstimateArrivalTime(plan.CoverTarget - Flat(mate.transform.position),
                    Flat(mate.Body.linearVelocity), ChaseSpeed(mate));
                if (arrival >= best)
                    continue;
                best = arrival;
                plan.Cover = mate;
            }
            return plan;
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

        private FootballPlayerController NearestOpponent(Vector3 position, out float distance)
        {
            FootballPlayerController nearest = null;
            distance = 30f;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate.TeamDirection == attackDirection)
                    continue;

                var delta = Flat(candidate.transform.position) - position;
                var candidateDistance = delta.magnitude;
                if (candidateDistance < distance)
                {
                    distance = candidateDistance;
                    nearest = candidate;
                }
            }
            return nearest;
        }

        private Vector3 AvoidCrowding(Vector3 target)
        {
            var self = Flat(transform.position);
            foreach (var mate in FootballPlayerController.All)
            {
                if (mate == null || mate == controller || mate.TeamDirection != attackDirection || mate.IsGoalkeeper)
                    continue;

                var delta = self - Flat(mate.transform.position);
                var sqr = delta.sqrMagnitude;
                if (sqr > 0.01f && sqr < 6.25f)
                    target += delta / sqr * 1.1f;
            }
            return target;
        }

        private void MoveTowards(Vector3 target, float speed, float acceleration, bool faceUpfield = false)
        {
            if (body == null)
                return;

            // AI players lose pace as stamina falls, matching user-controlled movement.
            var stamina = controller != null ? controller.Stamina01 : 1f;
            // Agility affects how quickly CPU players turn and accelerate toward a target.
            if (controller != null)
                acceleration *= Mathf.Lerp(0.84f, 1.16f, controller.AgilityStat);

            // Apply match tuning without changing the serialized base speed across configurations.
            var tacticalMultiplier = 1f;
            var ball = BallController.Instance;
            if (!goalkeeper && ball != null && controller != null)
            {
                var defending = ball.Owner == null || ball.Owner.TeamId != controller.TeamId;
                if (tacticPreset == MatchTacticPreset.HighPress && defending)
                    tacticalMultiplier = 1.16f;
                else if (tacticPreset == MatchTacticPreset.CounterAttack && !defending)
                    tacticalMultiplier = 1.12f;
            }

            var playerSpeedMultiplier = controller != null ? controller.PaceMultiplier : 1f;
            if (controller != null && speed > moveSpeed * 1.05f &&
                controller.PlayStyles.Has(PlayerPlayStyle.Rapid))
                playerSpeedMultiplier *= 1.045f;

            speed *= configuredSpeedMultiplier * difficultySpeedMultiplier * playerSpeedMultiplier *
                     Mathf.Lerp(0.74f, 1f, stamina) * tacticalMultiplier *
                     (controller != null ? controller.ContactSpeedFactor : 1f);

            faceUpfield |= goalkeeper && motion != null && motion.IsDiving;
            if (faceUpfield)
            {
                var facing = Quaternion.LookRotation(Vector3.forward * attackDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, facing, 12f * Time.fixedDeltaTime);
            }
            var self = Flat(transform.position);
            var direction = target - self;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.09f)
            {
                direction.Normalize();
                var targetVelocity = direction * speed;
                var current = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
                var contactAcceleration = acceleration *
                                          (controller != null ? controller.ContactAccelerationFactor : 1f);
                var changed = Vector3.MoveTowards(current, targetVelocity, contactAcceleration * Time.fixedDeltaTime);
                body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);
                if (!faceUpfield)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 9f * Time.fixedDeltaTime);
            }
            else
            {
                Brake(acceleration);
            }
        }

        private void Brake(float acceleration = 18f)
        {
            if (body == null)
                return;
            var current = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            var changed = Vector3.MoveTowards(current, Vector3.zero, acceleration * Time.fixedDeltaTime);
            body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);
        }

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0f;
            return value;
        }
    }
}
