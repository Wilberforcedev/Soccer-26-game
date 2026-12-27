using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    internal enum OneTouchAction { Pass, Lob, Through, Shoot, Chip, Finesse, Low }

    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class BallController : MonoBehaviour
    {
        private const float GroundY = 0.115f;
        private const float MaxOutfieldControlHeight = 1.9f;
        private const float MaxGoalkeeperControlHeight = 2.65f;
        private const float MaxSpeed = 38f;
        private const float DribbleDistance = 0.72f;
        private const float MaxCarryDistance = 2.6f;
        private const float ReclaimDelay = 0.24f;
        private const float PassReleaseDelay = 0.06f;

        [SerializeField] private float magnusCoefficient = 0.026f;
        [SerializeField] private float rollingFriction = 0.85f;

        private Rigidbody body;
        private SphereCollider sphere;
        private TrailRenderer trail;
        private Material trailMaterial;
        private MatchBallVisual visual;
        private FootballPlayerController owner;
        private readonly GoalAttribution<FootballPlayerController> attribution =
            new(player => player != null ? player.TeamId : 0);
        private FootballPlayerController restartSecondTouchPlayer;
        private FootballPlayerController collisionTarget;
        private Collider[] collisionTargetColliders;
        private bool collisionsIgnored;
        private float collisionRestoreAt;
        private float cooldownUntil;
        private float lastTouchTime = -99f;

        public static BallController Instance { get; private set; }

        internal (FootballPlayerController scorer, FootballPlayerController assist, string detail) GoalCredit(int teamId)
        {
            var last = LastKicker != null ? LastKicker.GetComponent<FootballPlayerController>() : null;
            return attribution.Credit(teamId, last);
        }

        public Rigidbody Body => body;
        public Transform LastKicker { get; private set; }
        public FootballPlayerController Owner => owner;
        internal float? ShieldPressure { get; private set; }
        public bool IsHeldByKeeper { get; private set; }
        internal float KeeperDropProgress { get; private set; }
        private Vector3 dropStart;
        private float dropDuration;
        public bool IsDirectThrowInDelivery { get; private set; }
        public bool IsIndirectFreeKickDelivery { get; private set; }
        public bool IsDirectFreeKickDelivery { get; private set; }
        public bool IsDirectGoalKickDelivery { get; private set; }
        public bool IsDirectCornerDelivery { get; private set; }
        public bool IsDirectKickoffDelivery { get; private set; }
        private FootballPlayerController intendedReceiver;
        private FootballPlayerController keeperOutletUser;
        private (float expires, Vector2 aim, OneTouchAction action, float power)? nextAction;
        public FootballPlayerController IntendedReceiver
        {
            get => intendedReceiver;
            private set
            {
                intendedReceiver = value;
                keeperOutletUser = null;
                nextAction = null;
            }
        }

        internal OneTouchAction? PendingAction =>
            nextAction.HasValue && Time.time <= nextAction.Value.expires ? nextAction.Value.action : (OneTouchAction?)null;

        internal bool HasPendingShot => PendingAction is OneTouchAction.Shoot or OneTouchAction.Chip
            or OneTouchAction.Finesse or OneTouchAction.Low;

        internal void CancelOneTouchAction()
        {
            nextAction = null;
            keeperOutletUser = null;
        }

        internal bool CanQueueOneTouch(FootballPlayerController passer)
        {
            return MatchManager3D.IsLive && passer.IsUserControlled && !passer.IsFollowingPass &&
                   owner == null && (LastKicker == passer.transform || keeperOutletUser == passer) &&
                   IntendedReceiver != null &&
                   !IntendedReceiver.IsGoalkeeper && IntendedReceiver.TeamId == passer.TeamId;
        }

        internal bool QueueOneTouch(FootballPlayerController passer, Vector2 aim, OneTouchAction action, float power)
        {
            if (!CanQueueOneTouch(passer))
                return false;

            // Passes and shots share one slot so changing your mind replaces the first command.
            nextAction = (Time.time + 0.35f, aim, action, power);
            return true;
        }

        public Vector3 Position => transform.position;
        public Vector3 Velocity => body != null ? body.linearVelocity : Vector3.zero;
        public float Speed => body != null ? body.linearVelocity.magnitude : 0f;
        public float WorldRadius => sphere != null ? Mathf.Max(sphere.bounds.extents.x, sphere.bounds.extents.z) : 0.11f;
        public float LastTouchTime => lastTouchTime;
        public float PossessionCooldownUntil => cooldownUntil;
        public bool IsFree => owner == null && Time.time >= cooldownUntil;
        // Give the kick time to leave the foot. A short pass can reach another
        // player before the kicker is allowed to reclaim it.
        internal bool CanContest(FootballPlayerController player) => IsFree ||
            (owner == null && IntendedReceiver != null && LastKicker != null &&
             player.transform != LastKicker && Time.time >= lastTouchTime + PassReleaseDelay);

        internal float ReceptionSpeed(FootballPlayerController player)
        {
            var horizontal = Velocity;
            horizontal.y = 0f;
            if (player != IntendedReceiver || player.IsGoalkeeper)
                return horizontal.magnitude;

            // Running with the pass reduces the speed the receiver needs to absorb.
            var relative = horizontal - player.Body.linearVelocity;
            relative.y = 0f;
            return Mathf.Min(horizontal.magnitude, relative.magnitude);
        }

        public bool IsOwnedBy(FootballPlayerController player) => owner == player;
        // Goalkeepers can claim higher balls than outfield players, while lofted balls stay uncontested.
        public bool CanBeControlledBy(FootballPlayerController player) => player != null &&
            transform.position.y <= (CanHandleAsKeeper(player) ? MaxGoalkeeperControlHeight : MaxOutfieldControlHeight);

        private bool CanHandleAsKeeper(FootballPlayerController player)
        {
            if (!player.IsGoalkeeper)
                return false;

            // A deliberate pass from a teammate must be controlled with the feet.
            if (IntendedReceiver == player && LastKicker != null &&
                LastKicker.TryGetComponent<FootballPlayerController>(out var sender) &&
                sender.TeamId == player.TeamId)
                return false;

            // The ball can overlap the penalty-area line even when its centre is outside.
            const float depth = 16.5f;
            var halfWidth = PitchBoundary.GoalWidth * 0.5f + depth;
            var position = transform.position;
            var fromGoal = PitchBoundary.PitchLength * 0.5f + player.TeamDirection * position.z;
            var dx = Mathf.Max(0f, Mathf.Abs(position.x) - halfWidth);
            var dz = fromGoal - Mathf.Clamp(fromGoal, 0f, depth);
            var radius = WorldRadius;
            return dx * dx + dz * dz <= radius * radius;
        }

        private void Awake()
        {
            Instance = this;
            body = GetComponent<Rigidbody>();
            body.mass = 0.43f;
            body.linearDamping = 0.12f;
            body.angularDamping = 0.35f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            sphere = GetComponent<SphereCollider>();
            visual = GetComponentInChildren<MatchBallVisual>();
            EnsureTrail();
        }

        private void OnDestroy()
        {
            if (trailMaterial != null)
                Destroy(trailMaterial);
            if (Instance == this)
                Instance = null;
        }

        private void OnCollisionEnter(Collision collision)
        {
            var player = collision.collider.GetComponentInParent<FootballPlayerController>();
            var match = MatchManager3D.Instance;
            // A block or frame rebound ends the planned pass. A turf bounce does not.
            // Only player contacts change last touch and restart eligibility.
            var frame = player == null && match != null && match.IsGoalFrame(collision.collider);
            if (frame) attribution.FrameContact();
            if (player != null || frame)
                IntendedReceiver = null;

            if (player == null || CheckRestartDoubleTouch(player))
                return;

            match?.RegisterKickoffTouch(player);
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            if (match != null && match.CheckOffsideContact(player))
                return;

            // Deflections count as a touch, so throw-ins and corners go to the right team.
            attribution.Contact(player);
            LastKicker = player.transform;
            lastTouchTime = Time.time;
        }

        private bool CheckRestartDoubleTouch(FootballPlayerController player)
        {
            if (restartSecondTouchPlayer == null)
                return false;

            var taker = restartSecondTouchPlayer;
            restartSecondTouchPlayer = null;
            if (player != taker || MatchManager3D.Instance == null)
                return false;

            return MatchManager3D.Instance.HandleRestartDoubleTouch(taker);
        }

        private void FixedUpdate()
        {
            if (body == null)
                return;

            // While the ball is carried, its collider must stay ignored so the
            // carrier's own capsule cannot knock it loose during sharp turns.
            if (collisionsIgnored && owner == null && Time.time >= collisionRestoreAt)
                RestoreCollisions();

            if (owner != null)
            {
                if (!IsHeldByKeeper)
                    UpdateDribble();
                return;
            }

            if (!TryBufferedHeader())
                UpdateFreeBall();
        }

        private bool TryBufferedHeader()
        {
            var receiver = IntendedReceiver;
            if (receiver == null || !HasPendingShot)
                return false;

            var command = nextAction.Value;
            var active = FootballPlayerController.ActiveUserPlayer;
            if (active == null || !CanQueueOneTouch(active) || !receiver.CanHeaderBall(this))
                return false;

            // Kick clears the receiver and buffered input. Save the handoff context first.
            var passer = LastKicker;
            var outlet = keeperOutletUser;
            if (!receiver.AttemptBufferedHeader(command.aim.x, command.power))
                return false;

            MatchManager3D.Instance.OnPassReceived(receiver, passer, outlet);
            return true;
        }

        private void UpdateDribble()
        {
            ShieldPressure = null;
            if (owner == null)
            {
                ReleasePossession(false);
                return;
            }

            var match = MatchManager3D.Instance;
            if (match != null && match.IsKickoffTaker(owner))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = Vector3.up * GroundY;
                return;
            }
            if (match != null && match.IsThrowInTaker(owner))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = owner.ThrowInOrigin(Vector3.zero);
                return;
            }

            if (match != null && (match.IsPenaltyTaker(owner) || match.IsFreeKickTaker(owner) ||
                                  match.IsIndirectFreeKickTaker(owner) || match.IsDirectFreeKickTaker(owner) ||
                                  match.IsGoalKickTaker(owner) || match.IsCornerRestartTaker(owner)))
            {
                // Keep the restart on its mark even if the taker aims or holds Shield.
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                return;
            }

            var separation = body.position - owner.Body.position;
            separation.y = 0f;
            if (separation.sqrMagnitude > MaxCarryDistance * MaxCarryDistance)
            {
                // Preserve the actual last touch and momentum of a deflected ball.
                var lastTouch = LastKicker;
                ReleasePossession(false);
                LastKicker = lastTouch;
                return;
            }

            var ownerVelocity = owner.Body.linearVelocity;
            ownerVelocity.y = 0f;
            var speed = ownerVelocity.magnitude;
            var forward = owner.transform.forward;
            var touchControl = TouchControl(owner);
            var shielding = owner.IsShielding && !owner.IsGoalkeeper;
            var alignment = speed > 0.1f ? Vector3.Dot(forward, ownerVelocity / speed) : 1f;
            var turning = Mathf.InverseLerp(1f, 0.35f, alignment) * Mathf.InverseLerp(1f, 4f, speed);
            var stride = Mathf.InverseLerp(6.5f, 9.5f, speed) * (1f - turning);
            var lead = DribbleDistance + stride * Mathf.Lerp(0.46f, 0.24f, touchControl) - turning * 0.16f;
            var offset = shielding ? ShieldOffset(forward) : forward * lead;
            var toTarget = offset - separation;
            var closeControl = shielding ? 1f : turning;
            var springResponse = Mathf.Lerp(6.5f, 9.5f, touchControl) + 2f * closeControl;
            var desired = ownerVelocity + toTarget * springResponse;
            var maxDribbleSpeed = Mathf.Max(
                Mathf.Lerp(8f, 10f, touchControl),
                speed + Mathf.Lerp(1.8f, 2.8f, touchControl));
            if (desired.sqrMagnitude > maxDribbleSpeed * maxDribbleSpeed)
                desired = desired.normalized * maxDribbleSpeed;

            var currentHorizontal = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            var turnResponse = (Mathf.Lerp(32f, 22f, stride) + 10f * closeControl) *
                               Mathf.Lerp(0.78f, 1.12f, touchControl);
            var controlledHorizontal = Vector3.MoveTowards(
                currentHorizontal, desired, turnResponse * Time.fixedDeltaTime);
            var vertical = Mathf.Min(body.linearVelocity.y, 0f);
            body.linearVelocity = new Vector3(controlledHorizontal.x, vertical, controlledHorizontal.z);

            var travel = controlledHorizontal;
            body.angularVelocity = travel.sqrMagnitude > 0.04f
                ? Vector3.Cross(Vector3.up, travel) * (3.2f / 0.11f) * 0.35f
                : Vector3.zero;

            if (trail != null)
                trail.emitting = false;
        }

        private static float TouchControl(FootballPlayerController player) =>
            Mathf.Clamp01(player.DribblingStat * 0.5f + player.AgilityStat * 0.3f +
                player.BalanceStat * 0.2f + (player.PlayStyles.Has(PlayerPlayStyle.Technical) ? 0.06f : 0f));

        private Vector3 ShieldOffset(Vector3 forward)
        {
            // Blend nearby pressure so equally close markers don't flip the ball
            // from foot to foot. Keep it in front when both sides are blocked.
            var pressure = Vector3.zero;
            var position = owner.Body.position;
            var players = FootballPlayerController.All;
            for (var i = 0; i < players.Count; i++)
            {
                var opponent = players[i];
                if (opponent == null || opponent.TeamId == owner.TeamId)
                    continue;
                var delta = opponent.Body.position - position;
                delta.y = 0f;
                if (delta.sqrMagnitude >= 16f || delta.sqrMagnitude < 0.001f)
                    continue;
                var distance = delta.magnitude;
                pressure += delta / distance * Mathf.InverseLerp(4f, 1f, distance);
            }

            var right = owner.transform.right;
            var side = Mathf.Clamp(Vector3.Dot(pressure, right), -1f, 1f);
            ShieldPressure = side;
            var offset = (forward * 0.65f - right * side).normalized * 0.58f;

            // Limit only the automatic sidestep. A deliberate run across the
            // touchline and a moving ball's momentum still count as normal.
            const float safeX = PitchBoundary.PitchWidth * 0.5f - 0.18f;
            var straight = forward * 0.58f;
            var edge = Mathf.Max(safeX, Mathf.Abs(position.x + straight.x));
            var targetX = position.x + offset.x;
            if (Mathf.Abs(targetX) > edge)
            {
                var available = Mathf.Sign(targetX) * edge - position.x;
                var fraction = Mathf.InverseLerp(straight.x, offset.x, available);
                offset = Vector3.Lerp(straight, offset, fraction);
            }
            return offset;
        }

        private void CushionReception(FootballPlayerController player, bool keeperSave)
        {
            // Absorb the incoming pace in the runner's frame. A successful trap
            // should not carry the full pass velocity into the next physics step.
            var runner = player.Body.linearVelocity;
            runner.y = 0f;
            var incoming = body.linearVelocity;
            var relative = new Vector3(incoming.x, 0f, incoming.z) - runner;
            var limit = keeperSave ? 0f : Mathf.Lerp(3.2f, 1.4f, TouchControl(player));
            var carried = runner + Vector3.ClampMagnitude(relative, limit);
            body.linearVelocity = new Vector3(carried.x, Mathf.Clamp(incoming.y, -2f, 0f), carried.z);
        }

        private void UpdateFreeBall()
        {
            var velocity = body.linearVelocity;
            var spin = body.angularVelocity;

            if (velocity.sqrMagnitude > MaxSpeed * MaxSpeed)
                velocity = velocity.normalized * MaxSpeed;

            var grounded = transform.position.y <= GroundY + 0.07f && velocity.y <= 0.6f;
            if (grounded)
            {
                var horizontal = new Vector3(velocity.x, 0f, velocity.z);
                var speed = horizontal.magnitude;
                if (speed > 0.02f)
                {
                    var drop = (rollingFriction + speed * 0.06f) * Time.fixedDeltaTime;
                    horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, drop);
                }

                // A rolling ball curves gently, like a real ground pass with spin.
                if (Mathf.Abs(spin.y) > 0.4f && speed > 1.2f)
                {
                    var side = Vector3.Cross(Vector3.up, horizontal).normalized;
                    horizontal += side * (spin.y * 0.055f * Time.fixedDeltaTime);
                }

                velocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
                body.angularVelocity = new Vector3(spin.x, spin.y * 0.985f, spin.z);
            }
            else
            {
                var magnus = Vector3.Cross(spin, velocity) * magnusCoefficient;
                velocity += magnus * Time.fixedDeltaTime;
            }

            if (transform.position.y < -0.5f)
            {
                ResetBall(new Vector3(transform.position.x, GroundY, transform.position.z));
                return;
            }

            body.linearVelocity = velocity;

            if (trail != null)
                trail.emitting = velocity.sqrMagnitude > 14f * 14f;
        }

        public void ThrowIn(Vector3 direction, float power, float lift, Transform thrower)
        {
            var player = thrower != null ? thrower.GetComponent<FootballPlayerController>() : null;
            var side = player != null ? Mathf.Sign(player.transform.position.x) : 0f;
            // Aim the hands along the same inward line as the ball.
            direction.y = 0f;
            if (player != null)
                direction.x = -side * Mathf.Max(0.05f, -side * direction.x);
            var origin = player != null
                ? player.ThrowInOrigin(direction)
                : transform.position + Vector3.up * 1.5f;
            transform.position = origin;
            body.position = origin;
            Kick(direction, power, lift, thrower);
            IsDirectThrowInDelivery = true;
        }

        public void Claim(FootballPlayerController player)
        {
            if (IsHeldByKeeper || !CanBeControlledBy(player) || owner == player)
                return;

            var match = MatchManager3D.Instance;
            if (match != null &&
                (!MatchManager3D.IsLive || match.CheckOffsideContact(player)))
                return;

            if (CheckRestartDoubleTouch(player))
                return;

            match?.RegisterKickoffTouch(player);
            if (owner != null)
                ReleasePossession(false);

            var completedPass = IntendedReceiver == player;
            var pending = nextAction;
            var outletUser = keeperOutletUser;
            var keeperSave = CanHandleAsKeeper(player);
            var passer = LastKicker;
            var receptionSpeed = ReceptionSpeed(player);
            IntendedReceiver = null;
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            if (TryApplyHeavyFirstTouch(player, keeperSave, receptionSpeed))
            {
                attribution.Contact(player);
                // A goalkeeper parry is a save, so the previous offside phase remains active.
                // An outfield miscontrol is a deliberate attempt to play the ball and resets it.
                if (!keeperSave && match != null)
                    match.CheckOffsideContact(player, true);
                return;
            }

            if (match != null && match.CheckOffsideContact(player, true))
                return;

            if (!player.IsGoalkeeper)
                player.ReceiveTouch(Position, body.linearVelocity);
            CushionReception(player, keeperSave);
            attribution.Control(player);
            ShieldPressure = null;
            owner = player;
            if (keeperSave)
            {
                IsHeldByKeeper = true;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                body.useGravity = body.detectCollisions = false;
                body.interpolation = RigidbodyInterpolation.None;
                if (trail != null)
                    trail.emitting = false;
                visual?.ResetPose(Position);
            }
            LastKicker = player.transform;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + 0.1f;
            IgnoreCollisionsWith(player, 0.4f);
            if (completedPass)
            {
                match?.OnPassReceived(player, passer, outletUser);
                if (player.IsUserControlled && pending.HasValue && Time.time <= pending.Value.expires)
                {
                    var command = pending.Value;
                    player.PlayFirstTouch(command.action, command.aim, command.power);
                }
            }
        }

        private bool TryApplyHeavyFirstTouch(FootballPlayerController player, bool keeperSave, float receptionSpeed)
        {
            var incoming = body.linearVelocity;
            var horizontal = new Vector3(incoming.x, 0f, incoming.z);
            var horizontalSpeed = horizontal.magnitude;
            if (receptionSpeed <= 8f || transform.position.y > 0.65f || incoming.y > 3.2f)
                return false;

            if (keeperSave)
            {
                // Fast, low shots are harder to hold cleanly. Strong keepers
                // catch more often and direct spills away from the center.
                var catchChance = Mathf.Lerp(0.42f, 0.82f, player.DefendingStat) *
                                  Mathf.InverseLerp(24f, 12f, horizontalSpeed);
                if (Random.value >= catchChance)
                {
                    // Push wide saves toward the near flank. At the centre, carry
                    // the shot's sideways momentum instead of reversing it.
                    var side = Mathf.Abs(transform.position.x) > 0.25f
                        ? Mathf.Sign(transform.position.x)
                        : Mathf.Abs(incoming.x) > 0.4f
                            ? Mathf.Sign(incoming.x)
                            : Random.value < 0.5f ? -1f : 1f;
                    var parryDirection = (Vector3.right * (side * 0.72f) +
                                          Vector3.forward * (player.TeamDirection * 0.7f)).normalized;
                    var keeperSkill = Mathf.Clamp01(player.DefendingStat);
                    var parrySpeed = horizontalSpeed * Mathf.Lerp(0.58f, 0.42f, keeperSkill);
                    body.linearVelocity = parryDirection * parrySpeed +
                                          Vector3.up * Mathf.Lerp(2f, 3.8f, keeperSkill);
                    body.angularVelocity *= 0.65f;
                    LastKicker = player.transform;
                    lastTouchTime = Time.time;
                    cooldownUntil = Time.time + 0.26f;
                    return true;
                }

                return false;
            }

            var controlSkill = Mathf.Clamp01(player.DribblingStat * 0.65f +
                                             player.PassingStat * 0.2f +
                                             player.BalanceStat * 0.15f);
            var nearestOpponent = float.PositiveInfinity;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == player || candidate.TeamId == player.TeamId)
                    continue;

                var separation = candidate.transform.position - player.transform.position;
                separation.y = 0f;
                nearestOpponent = Mathf.Min(nearestOpponent, separation.magnitude);
            }

            var pressure = float.IsPositiveInfinity(nearestOpponent)
                ? 0f
                : 1f - Mathf.InverseLerp(1.25f, 5.5f, nearestOpponent);
            var speedSeverity = Mathf.InverseLerp(8f, 20f, receptionSpeed);
            var miscontrolChance = (1f - controlSkill) * 0.2f * speedSeverity +
                                   pressure * speedSeverity * Mathf.Lerp(0.36f, 0.12f, controlSkill);
            if (Random.value >= miscontrolChance)
                return false;

            var incomingDirection = horizontal.normalized;
            var facing = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            var deflection = Mathf.Lerp(0.4f, 0.08f, controlSkill);
            var looseDirection = Vector3.Slerp(incomingDirection, facing, deflection).normalized;
            var retainedSpeed = horizontalSpeed * Mathf.Lerp(0.74f, 0.48f, controlSkill);
            body.linearVelocity = looseDirection * retainedSpeed + Vector3.up * incoming.y;
            body.angularVelocity *= 0.82f;

            LastKicker = player.transform;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + 0.14f;
            return true;
        }

        internal void RecordDelivery(FootballPlayerController sender) => attribution.Pass(sender);

        public void SetIntendedReceiver(FootballPlayerController receiver)
        {
            IntendedReceiver = receiver != null && receiver != owner ? receiver : null;
            if (LastKicker == null || !LastKicker.TryGetComponent<FootballPlayerController>(out var sender))
                return;

            // A cross can be aimed at space, with no pre-selected receiver.
            if (owner == null) RecordDelivery(sender);
            var active = FootballPlayerController.ActiveUserPlayer;
            if (IntendedReceiver != null && active != null && receiver.TeamId == active.TeamId &&
                sender.IsGoalkeeper && sender.TeamId == active.TeamId)
                keeperOutletUser = active;
        }

        public void ForcePossession(FootballPlayerController player)
        {
            if (player == null)
                return;

            if (owner != null)
                ReleasePossession(false);

            attribution.Reset();
            IntendedReceiver = null;
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            restartSecondTouchPlayer = null;
            ShieldPressure = null;
            owner = player;
            LastKicker = player.transform;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + 0.1f;
            IgnoreCollisionsWith(player, 0.4f);
        }

        // Called after the rig finishes posing so the ball follows the gloves through landing.
        internal void FollowGloves(Vector3 centre)
        {
            var depth = PitchBoundary.PitchLength * 0.5f;
            var width = PitchBoundary.GoalWidth * 0.5f + 16.5f;
            centre.x = Mathf.Clamp(centre.x, -width, width);
            centre.z = owner.TeamDirection * Mathf.Clamp(centre.z * owner.TeamDirection, -depth, -depth + 16.5f);
            centre.y = Mathf.Max(GroundY, centre.y);
            body.position = centre;
        }

        // Keep the drop on the physics clock. The outlet is selected at contact so
        // a teammate moving into cover during the wind-up can still be avoided.
        internal bool PrepareKeeperKick(float dt)
        {
            if (!IsHeldByKeeper)
                return true;

            if (KeeperDropProgress == 0f)
            {
                dropStart = body.position;
                var fall = Mathf.Max(0.01f, dropStart.y - GroundY);
                dropDuration = Mathf.Sqrt(2f * fall / Mathf.Max(0.01f, -Physics.gravity.y));
            }

            KeeperDropProgress = Mathf.Clamp01(KeeperDropProgress + dt / dropDuration);
            var t = KeeperDropProgress;
            var contact = owner.transform.position + owner.transform.forward * 0.62f;
            var centre = Vector3.Lerp(dropStart, contact, t);
            centre.y = Mathf.Lerp(dropStart.y, GroundY, t * t);
            body.position = centre;
            return t >= 1f;
        }

        private void EndKeeperHold()
        {
            if (!IsHeldByKeeper)
                return;
            IsHeldByKeeper = false;
            KeeperDropProgress = 0f;
            body.useGravity = body.detectCollisions = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Steal(FootballPlayerController player)
        {
            if (player == null || IsHeldByKeeper)
                return;

            var match = MatchManager3D.Instance;
            if (match != null &&
                (!MatchManager3D.IsLive || match.CheckOffsideContact(player, true)))
                return;

            if (CheckRestartDoubleTouch(player))
                return;

            match?.RegisterKickoffTouch(player);
            attribution.Reset();
            IntendedReceiver = null;
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            LastKicker = player.transform;
            lastTouchTime = Time.time;
            ShieldPressure = null;
            owner = player;
            cooldownUntil = Time.time + 0.1f;
            IgnoreCollisionsWith(player, 0.4f);
            // Carry the defender's momentum into the first touch after a clean win.
            CushionReception(player, false);
        }

        public void ReleasePossession(bool touched = true)
        {
            EndKeeperHold();
            if (owner != null)
            {
                if (touched)
                    lastTouchTime = Time.time;
                LastKicker = owner.transform;
            }

            owner = null;
            IntendedReceiver = null;
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            cooldownUntil = Time.time + ReclaimDelay;
            RestoreCollisions();
        }

        public void Kick(Vector3 direction, float power, float lift = 0.08f, Transform kicker = null, float curve = 0f) =>
            Launch(direction, power, lift, kicker, curve, false, false);

        internal void Shoot(Vector3 direction, float power, float lift, Transform kicker, float curve, bool header = false) =>
            Launch(direction, power, lift, kicker, curve, true, header);

        private void Launch(Vector3 direction, float power, float lift, Transform kicker, float curve, bool shot, bool header)
        {
            var flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude < 0.001f)
                flat = transform.forward;
            flat.Normalize();

            var kickerController = kicker != null ? kicker.GetComponent<FootballPlayerController>() : null;
            var match = MatchManager3D.Instance;
            var isIndirectFreeKick = kickerController != null && match != null &&
                                     match.IsIndirectFreeKickTaker(kickerController);
            var isDirectFreeKick = kickerController != null && match != null &&
                                   match.IsDirectFreeKickTaker(kickerController);
            var isGoalKick = kickerController != null && match != null &&
                             match.IsGoalKickTaker(kickerController);
            var isCornerRestart = kickerController != null && match != null &&
                                  match.IsCornerRestartTaker(kickerController);
            var isThrowIn = kickerController != null && match != null &&
                            match.IsThrowInTaker(kickerController);
            var isPenalty = kickerController != null && match != null &&
                            match.IsPenaltyTaker(kickerController);
            var isKickoff = kickerController != null && match != null &&
                            match.IsKickoffTaker(kickerController);
            IntendedReceiver = null;
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            if (IsHeldByKeeper)
            {
                // Start the outlet at boot height so the existing pass trajectory still applies.
                var release = KeeperDropProgress >= 1f
                    ? body.position
                    : owner.transform.position + flat * DribbleDistance;
                release.y = GroundY;
                body.position = release;
                visual?.ResetPose(release);
            }
            if (kickerController != null || IsHeldByKeeper)
                ReleasePossession(false);
            else
                owner = null;

            IsIndirectFreeKickDelivery = isIndirectFreeKick;
            IsDirectFreeKickDelivery = isDirectFreeKick;
            IsDirectGoalKickDelivery = isGoalKick;
            IsDirectCornerDelivery = isCornerRestart;
            IsDirectKickoffDelivery = isKickoff;
            restartSecondTouchPlayer = (isIndirectFreeKick || isDirectFreeKick || isGoalKick ||
                                        isCornerRestart || isThrowIn || isPenalty || isKickoff)
                ? kickerController
                : null;
            if (isIndirectFreeKick)
                match.CompleteIndirectFreeKick(kickerController);
            if (isDirectFreeKick)
                match.CompleteDirectFreeKick(kickerController);
            if (isGoalKick)
                match.CompleteGoalKick(kickerController);
            if (isCornerRestart)
                match.CompleteCornerRestart(kickerController);
            if (isThrowIn)
                match.CompleteThrowIn(kickerController);
            if (isPenalty)
                match.CompletePenalty(kickerController);
            if (isKickoff)
                match.CompleteKickoff(kickerController);

            if (kickerController != null)
                match?.RegisterPassForOffside(kickerController);

            LastKicker = kicker;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + ReclaimDelay;

            var speed = Mathf.Clamp(power, 2.5f, MaxSpeed);
            var lift01 = Mathf.Clamp(lift, -0.35f, 0.92f);
            var verticalSpeed = speed * lift01;
            var horizontalSpeed = Mathf.Sqrt(Mathf.Max(0.04f, speed * speed - verticalSpeed * verticalSpeed));

            body.linearVelocity = flat * horizontalSpeed + Vector3.up * verticalSpeed;
            body.angularVelocity = Vector3.up * Mathf.Clamp(curve, -14f, 14f);
            visual?.Launch(flat, speed, lift01);

            if (shot && kickerController != null)
            {
                var position = Position;
                var velocity = Velocity;
                var onTarget = PitchBoundary.IsShotOnTarget(position.x, position.y, position.z,
                    velocity.x, velocity.y, velocity.z, kickerController.TeamDirection, WorldRadius, Physics.gravity.y);
                var detail = isPenalty ? "Penalty" : isDirectFreeKick ? "Free kick" : header ? "Header" : "";
                attribution.Shot(kickerController, onTarget, detail);
                match?.RecordShot(kickerController.TeamId, onTarget);
            }
            else
                attribution.Reset();

            if (kickerController != null)
                IgnoreCollisionsWith(kickerController, 0.22f);
        }

        public void ResetBall(Vector3 position)
        {
            attribution.Reset();
            EndKeeperHold();
            owner = null;
            IntendedReceiver = null;
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
            restartSecondTouchPlayer = null;
            LastKicker = null;
            cooldownUntil = 0f;
            lastTouchTime = -99f;
            RestoreCollisions();
            body.position = position;
            transform.position = position;
            transform.rotation = Quaternion.identity;
            visual?.ResetPose(position);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            if (trail != null)
            {
                trail.Clear();
                trail.emitting = false;
            }
        }

        private void IgnoreCollisionsWith(FootballPlayerController player, float duration)
        {
            RestoreCollisions();
            collisionTarget = player;
            collisionTargetColliders = player.GetComponentsInChildren<Collider>(true);
            foreach (var candidate in collisionTargetColliders)
            {
                if (candidate != null && candidate != sphere)
                    Physics.IgnoreCollision(candidate, sphere, true);
            }

            collisionsIgnored = true;
            collisionRestoreAt = Time.time + duration;
        }

        private void RestoreCollisions()
        {
            if (!collisionsIgnored)
                return;

            if (collisionTargetColliders != null)
            {
                foreach (var candidate in collisionTargetColliders)
                {
                    if (candidate != null && sphere != null)
                        Physics.IgnoreCollision(candidate, sphere, false);
                }
            }

            collisionsIgnored = false;
            collisionTarget = null;
            collisionTargetColliders = null;
        }

        private void EnsureTrail()
        {
            trail = GetComponent<TrailRenderer>();
            if (trail == null)
                trail = gameObject.AddComponent<TrailRenderer>();

            // Keep a short streak behind driven shots without drawing through a passing lane.
            trail.time = 0.085f;
            trail.minVertexDistance = 0.06f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.startWidth = 0.075f;
            trail.endWidth = 0f;
            trail.numCapVertices = 2;
            trail.emitting = false;
            trail.startColor = new Color(0.88f, 0.97f, 1f, 0.38f);
            trail.endColor = new Color(1f, 1f, 1f, 0f);

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if (shader != null)
            {
                trailMaterial = new Material(shader) { color = Color.white };
                trail.sharedMaterial = trailMaterial;
            }
        }
    }
}
