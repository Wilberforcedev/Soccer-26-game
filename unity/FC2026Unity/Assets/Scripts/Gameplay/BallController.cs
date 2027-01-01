using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    internal enum OneTouchAction { Pass, Lob, Through, Shoot, Chip, Finesse, Low }

    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed partial class BallController : MonoBehaviour
    {
        private const float GroundY = 0.115f;
        private const float MaxOutfieldControlHeight = 1.9f;
        private const float MaxGoalkeeperControlHeight = 2.65f;
        private const float MaxSpeed = 38f;
        private const float DribbleDistance = 0.72f;
        private const float MaxCarryDistance = 2.6f;
        private const float ReclaimDelay = 0.24f;
        private const float PassReleaseDelay = 0.06f;

        [SerializeField] private float magnusCoefficient = ShotFlight.AirCurve;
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
                // A buffered command belongs to one delivery. Even clearing the receiver cancels it.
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
            body.angularDamping = ShotFlight.SpinDamping;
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
            if (frame)
                attribution.FrameContact();
            if (player != null || frame)
                IntendedReceiver = null;

            if (player == null || CheckRestartDoubleTouch(player))
                return;

            match?.RegisterKickoffTouch(player);
            ClearRestartFlags();
            if (match != null && match.CheckOffsideContact(player))
                return;

            // Deflections count as a touch, so throw-ins and corners go to the right team.
            attribution.Contact(player);
            LastKicker = player.transform;
            lastTouchTime = Time.time;
        }

        // These flags describe the flight of the ball. The double-touch rule
        // keeps its own record of the taker until another player touches it.
        private void ClearRestartFlags()
        {
            IsDirectThrowInDelivery = false;
            IsIndirectFreeKickDelivery = false;
            IsDirectFreeKickDelivery = false;
            IsDirectGoalKickDelivery = false;
            IsDirectCornerDelivery = false;
            IsDirectKickoffDelivery = false;
        }

        internal bool TryBeginKick(FootballPlayerController player)
        {
            // A first-time kick skips Claim. Rule on the incoming pass before
            // Launch replaces its offside snapshot and restart taker.
            if (owner != null)
                return owner == player;

            return CanContest(player) && TryRegisterControlledTouch(player);
        }

        private bool TryRegisterControlledTouch(FootballPlayerController player)
        {
            var match = MatchManager3D.Instance;
            if (match != null && (!MatchManager3D.IsLive || match.CheckOffsideContact(player, true)))
                return false;
            if (CheckRestartDoubleTouch(player))
                return false;

            match?.RegisterKickoffTouch(player);
            return true;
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

            // A successful header has already launched the shot on this tick. Its first free-flight update can wait.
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

        public void ResetBall(Vector3 position)
        {
            attribution.Reset();
            EndKeeperHold();
            owner = null;
            IntendedReceiver = null;
            ClearRestartFlags();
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
