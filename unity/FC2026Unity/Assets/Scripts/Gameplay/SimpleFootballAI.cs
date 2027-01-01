using FC2026.Core;
using UnityEngine;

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
    public sealed partial class SimpleFootballAI : MonoBehaviour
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

            // These timers pause while the AI is disabled, including when the user takes over mid-run.
            actionTimer = Mathf.Max(0f, actionTimer - Time.fixedDeltaTime);
            triggeredRunTime = Mathf.Max(0f, triggeredRunTime - Time.fixedDeltaTime);
            diveTimer = Mathf.Max(0f, diveTimer - Time.fixedDeltaTime);
            situationRefreshTimer -= Time.fixedDeltaTime;
            if (situationRefreshTimer <= 0f)
            {
                situationRefreshTimer = 1.5f;
                RefreshMatchSituation(match);
            }

            // FootballPlayerController handles movement and actions for the selected player.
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
                ClearOffsideLane(ball, ballFlat, self);
                return;
            }

            if (owner != null && owner.TeamDirection == attackDirection)
            {
                UpdateAttackingRun(ballFlat, distToBall);
                return;
            }

            // Check the shared plan first when a defender drops back. Only the chosen chaser goes straight to the ball.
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

        private float TacticalSpeedMultiplier()
        {
            var ball = BallController.Instance;
            if (goalkeeper || ball == null || controller == null)
                return 1f;

            var defending = ball.Owner == null || ball.Owner.TeamId != controller.TeamId;
            if (tacticPreset == MatchTacticPreset.HighPress && defending)
                return 1.16f;
            if (tacticPreset == MatchTacticPreset.CounterAttack && !defending)
                return 1.12f;
            return 1f;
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

            var tacticalMultiplier = TacticalSpeedMultiplier();

            var playerSpeedMultiplier = controller != null ? controller.PaceMultiplier : 1f;
            if (controller != null && speed > moveSpeed * 1.05f &&
                controller.PlayStyles.Has(PlayerPlayStyle.Rapid))
                playerSpeedMultiplier *= 1.045f;

            speed *= configuredSpeedMultiplier * difficultySpeedMultiplier * playerSpeedMultiplier *
                     Mathf.Lerp(0.74f, 1f, stamina) * tacticalMultiplier *
                     (controller != null ? controller.ContactSpeedFactor : 1f);

            faceUpfield |= goalkeeper && motion != null && motion.IsDiving;
            if (faceUpfield)
                FaceUpfield();

            var self = Flat(transform.position);
            var direction = target - self;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.09f)
            {
                direction.Normalize();
                var targetVelocity = direction * speed;
                var current = Flat(body.linearVelocity);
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

        private void FaceUpfield()
        {
            var facing = Quaternion.LookRotation(Vector3.forward * attackDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, facing, 12f * Time.fixedDeltaTime);
        }

        private void Brake(float acceleration = 18f)
        {
            if (body == null)
                return;
            var current = Flat(body.linearVelocity);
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
