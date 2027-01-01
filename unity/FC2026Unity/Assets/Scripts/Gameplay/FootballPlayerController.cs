using System.Collections.Generic;
using FC2026.Core;
using FC2026.World;
using UnityEngine;

namespace FC2026.Gameplay
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed partial class FootballPlayerController : MonoBehaviour
    {
        private static readonly List<FootballPlayerController> Registry = new();
        private static FootballPlayerController previousSwitchSource;
        private static float previousSwitchAt = -99f;
        private const float SwitchCycleWindow = 1.1f;

        private const float MaxTackleBallHeight = 1.55f;
        private const float ShotChargeDuration = 0.9f;

        // A full pass meter marks the threshold for a lob.
        private const float LobThreshold = 0.28f * 0.85f;
        private const float CrossChargeDuration = 0.75f;
        internal const float HeaderContactMinHeight = 1.25f;
        internal const float HeaderContactMaxHeight = 2.35f;
        internal const float HeaderReach = 0.85f;

        [SerializeField] private float moveSpeed = 7.1f;
        [SerializeField] private float sprintSpeed = 9.7f;
        [SerializeField] private float acceleration = 21f;
        [SerializeField] private float rotationSpeed = 12f;
        [SerializeField] private float controlRadius = 0.95f;
        [SerializeField] private float kickReach = 2.15f;
        [SerializeField] private float staminaDrain = 0.09f;
        [SerializeField] private float staminaRecovery = 0.05f;

        private Rigidbody body;
        private FootballMotionAnimator motion;

        private bool passQueued;
        private bool loftedPassQueued;
        private bool dinkedPassQueued;
        private bool dinkedThroughPassQueued;
        private bool dinkInputHeld;
        private bool mobileDinkHeld;
        private float dinkHoldTime;
        private float queuedDinkPower01;

        private bool passInputHeld;
        private bool mobilePassHeld;
        private float passHoldTime;
        private bool throughBallQueued;

        private bool crossQueued;
        private bool crossInputHeld;
        private bool mobileCrossHeld;
        private float crossHoldTime;
        private float queuedCrossPower01;
        private OneTouchAction? queuedShot;
        private bool tackleQueued;

        private bool mobileSecondManPressHeld;
        private bool mobileShieldHeld;
        private bool mobileJockeyHeld;
        private bool mobileCornerShieldHeld;
        private bool mobileCornerAvoidanceHeld;

        private bool passFollowArmed;
        private bool passFollowRunActive;
        private Vector3 passFollowStart;
        private Vector3 passFollowTarget;
        private float passFollowSide;
        private float passFollowTime;
        private bool cornerAvoidanceActive;
        private readonly List<(Collider own, Collider other)> cornerIgnoredCollisions = new();

        private bool mobileShotHeld;
        private bool shotChargeInputHeld;
        private float shotChargeTime;
        private float queuedShotPower01;

        private Vector3 lastMoveDirection = Vector3.forward;
        private Vector2 mobileMove;
        private bool mobileSprint;

        private float stamina = 1f;
        private float staminaLimit = 1f;
        private float offBalanceTimer;
        private float offBalanceSpeedFactor = 1f;
        private float offBalanceAccelerationFactor = 1f;
        private float kickLock;
        private float tackleCooldown;

        private float shootingStat = 0.6f;
        private float passingStat = 0.6f;
        private float defendingStat = 0.6f;
        private float physicalStat = 0.5f;
        private float balanceStat = 0.6f;
        private float agilityStat = 0.6f;
        private float dribblingStat = 0.6f;
        private float paceMultiplier = 1f;
        private PlayerPlayStyle playStyles;
        private bool prefersLeftFoot;
        internal bool PrefersLeftFoot => prefersLeftFoot;

        private int skinTone = -1;
        private int hairColor = -1;
        private int hairStyle = -1;
        private int faceVariant = -1;

        public int ShirtNumber { get; private set; }
        public int FaceVariant => faceVariant;
        public int SkinTone => skinTone;
        public bool IsUserControlled { get; set; } = true;
        public int TeamDirection { get; set; } = 1;
        public int TeamId { get; private set; } = 1;
        public PlayerRole Role { get; private set; } = PlayerRole.Midfielder;
        public Vector3 HomePosition { get; private set; }

        public float Stamina01 => stamina;
        public float ShootingStat => shootingStat;
        public float PassingStat => passingStat;
        public float DefendingStat => defendingStat;
        public float PhysicalStat => physicalStat;
        public float BalanceStat => balanceStat;
        public float AgilityStat => agilityStat;
        public float DribblingStat => dribblingStat;
        public float PaceMultiplier => paceMultiplier;
        public PlayerPlayStyle PlayStyles => playStyles;
        public string PlayStyleNames => playStyles.ToDisplayNames();

        public float ShotCharge01 => Mathf.Clamp01(shotChargeTime / ShotChargeDuration);
        public float PassHold01 => Mathf.Clamp01(passHoldTime / LobThreshold);
        public bool LobReady => passHoldTime >= LobThreshold;
        public float DinkHold01 => Mathf.Clamp01(dinkHoldTime / 0.65f);
        public float CrossHold01 => Mathf.Clamp01(crossHoldTime / CrossChargeDuration);
        public float ContactSpeedFactor => offBalanceTimer > 0f ? offBalanceSpeedFactor : 1f;
        public float ContactAccelerationFactor => offBalanceTimer > 0f ? offBalanceAccelerationFactor : 1f;
        internal bool IsFollowingPass => passFollowRunActive;
        public bool PassFollowArmed => passFollowArmed;

        public bool IsShielding => IsUserControlled && HasBall &&
                                   (mobileShieldHeld || Input.GetKey(KeyCode.V));
        public bool IsJockeying
        {
            get
            {
                var ball = BallController.Instance;
                return IsUserControlled && ball != null && ball.Owner != null &&
                       ball.Owner.TeamId != TeamId &&
                       (mobileJockeyHeld || Input.GetKey(KeyCode.LeftAlt));
            }
        }

        public bool IsGoalkeeper => Role == PlayerRole.Goalkeeper;
        public bool HasBall => BallController.Instance != null && BallController.Instance.IsOwnedBy(this);
        public Vector3 LastMoveDirection => lastMoveDirection;
        public Rigidbody Body => body;
        public static FootballPlayerController ActiveUserPlayer { get; private set; }
        public static FootballPlayerController SecondaryPressPlayer { get; private set; }

        public static IReadOnlyList<FootballPlayerController> All => Registry;

        public static FootballPlayerController FindNearestTo(Vector3 position, int teamDirection, bool excludeGoalkeeper = false)
        {
            FootballPlayerController nearest = null;
            var best = float.MaxValue;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate.TeamDirection != teamDirection)
                    continue;
                if (excludeGoalkeeper && candidate.IsGoalkeeper)
                    continue;
                var delta = candidate.transform.position - position;
                delta.y = 0f;
                if (delta.sqrMagnitude < best)
                {
                    best = delta.sqrMagnitude;
                    nearest = candidate;
                }
            }
            return nearest;
        }

        public void Configure(PlayerRole role, Vector3 homePosition, int teamDirection, PlayerMatchProfile profile,
            int staminaPercent = 100)
        {
            // Recovery during stoppages and half time respects the player's pre-match fitness.
            staminaLimit = Mathf.Clamp01(staminaPercent / 100f);
            stamina = staminaLimit;
            Role = role;
            HomePosition = homePosition;
            TeamDirection = teamDirection >= 0 ? 1 : -1;
            TeamId = TeamDirection;
            shootingStat = Mathf.Clamp01(profile.Shooting);
            passingStat = Mathf.Clamp01(profile.Passing);
            defendingStat = Mathf.Clamp01(profile.Defending);
            physicalStat = Mathf.Clamp01(profile.Physical);
            balanceStat = Mathf.Clamp01(profile.Balance);
            agilityStat = Mathf.Clamp01(profile.Agility);
            dribblingStat = Mathf.Clamp01(profile.Dribbling);
            paceMultiplier = Mathf.Clamp(profile.Pace, 0.88f, 1.14f);
            playStyles = PlayerPlayStyles.FromRatings(profile.HeightScale, shootingStat, passingStat,
                defendingStat, physicalStat, agilityStat, dribblingStat, profile.Pace);
            ShirtNumber = profile.ShirtNumber;
            prefersLeftFoot = profile.LeftFooted;
            skinTone = profile.SkinTone;
            hairColor = profile.HairColor;
            hairStyle = profile.HairStyle;
            faceVariant = profile.FaceVariant;
            lastMoveDirection = new Vector3(0f, 0f, TeamDirection);
        }

        public void FlipSides()
        {
            // TeamId stays fixed for scoring and stats. Only the direction and formation change at half time.
            TeamDirection = -TeamDirection;
            HomePosition = new Vector3(-HomePosition.x, HomePosition.y, -HomePosition.z);
            lastMoveDirection = new Vector3(0f, 0f, TeamDirection);
        }

        public void SetUserControlled(bool active)
        {
            if (!active)
            {
                if (IsUserControlled)
                    BallController.Instance?.CancelOneTouchAction();
                SetCornerAvoidanceHeld(false);
                mobileCornerShieldHeld = false;
                mobileCornerAvoidanceHeld = false;
                passFollowArmed = false;
                passFollowRunActive = false;
            }

            IsUserControlled = active;
            if (active)
            {
                ActiveUserPlayer = this;
                ClearQueuedActions();
            }
            else if (ActiveUserPlayer == this)
            {
                ActiveUserPlayer = null;
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void OnEnable()
        {
            if (!Registry.Contains(this))
                Registry.Add(this);
        }

        private void OnDisable()
        {
            RestoreCornerAvoidance();
            Registry.Remove(this);
            if (ActiveUserPlayer == this)
                ActiveUserPlayer = null;
            if (SecondaryPressPlayer == this)
                SecondaryPressPlayer = null;
        }

        private void Start()
        {
            var styleSeed = (WorldHash.Combine(gameObject.name) & 0xFFFFFFu) / 16777216f;
            motion = FootballVisualFactory.EnsureAnimatedRig(gameObject, IsGoalkeeper, styleSeed,
                false, skinTone, hairColor, faceVariant, ShirtNumber, hairStyle);
        }

        private void Update()
        {
            if (!IsUserControlled || (!MatchManager3D.IsLive && !MatchManager3D.IsCornerPrep))
                return;

            if (Application.isMobilePlatform && Input.touchCount == 0)
                ResetMobileInput();

            if (MatchManager3D.IsCornerPrep)
            {
                mobileJockeyHeld = false;
                mobileCrossHeld = false;
                SetCornerAvoidanceHeld(Input.GetKey(KeyCode.Z) || mobileCornerAvoidanceHeld);
                return;
            }

            SetCornerAvoidanceHeld(false);
            mobileCornerShieldHeld = false;
            mobileCornerAvoidanceHeld = false;

            UpdatePassCharges();
            UpdateSecondaryPress();
            UpdateShotCharge();
            ReadActionButtons();
        }

        private void FixedUpdate()
        {
            offBalanceTimer = Mathf.Max(0f, offBalanceTimer - Time.fixedDeltaTime);
            kickLock = Mathf.Max(0f, kickLock - Time.fixedDeltaTime);
            tackleCooldown = Mathf.Max(0f, tackleCooldown - Time.fixedDeltaTime);

            // SimpleFootballAI steers teammates. Their actual speed here decides whether sprinting drains stamina.
            if (!IsUserControlled)
            {
                if (!MatchManager3D.IsLive)
                {
                    UpdateStamina(false, 0f);
                    return;
                }

                var aiSpeed = Flat(body.linearVelocity).magnitude;
                UpdateStamina(aiSpeed > moveSpeed * 1.02f, aiSpeed);
                return;
            }

            var match = MatchManager3D.Instance;
            if (match != null && match.ShouldHoldForSetPiece(this))
            {
                HoldPosition();
                return;
            }

            if (MatchManager3D.IsCornerPrep)
            {
                UpdateCornerPrepMovement();
                return;
            }

            if (!MatchManager3D.IsLive)
            {
                HoldPosition();
                return;
            }

            UpdateMovement(match);
            ExecuteQueuedActions();
            TryClaimLooseBall();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!HasBall || !MatchManager3D.IsLive || collision == null || collision.contactCount == 0)
                return;

            var opponent = collision.collider.GetComponentInParent<FootballPlayerController>();
            if (opponent == null || opponent.TeamId == TeamId)
                return;

            var impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < 1.15f)
                return;

            var contactStrength = Mathf.InverseLerp(1.15f, 3.8f, impactSpeed);
            var contactResilience = balanceStat * 0.5f + agilityStat * 0.25f + dribblingStat * 0.25f;
            var movementCoordination = (agilityStat + dribblingStat) * 0.5f;
            var recoveryTime = Mathf.Lerp(0.52f, 0.17f, contactResilience) *
                               Mathf.Lerp(0.65f, 1f, contactStrength);

            offBalanceTimer = Mathf.Max(offBalanceTimer, recoveryTime);
            offBalanceSpeedFactor = Mathf.Lerp(0.58f, 0.92f, contactResilience);
            offBalanceAccelerationFactor = Mathf.Lerp(0.55f, 0.92f, movementCoordination);
            var impactSide = Vector3.Dot(transform.right, collision.relativeVelocity);
            motion?.TriggerOffBalance(recoveryTime, impactSide);
        }

        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);

        private static Vector3 InsidePitch(Vector3 point, float margin)
        {
            var width = PitchBoundary.PitchWidth * 0.5f - margin;
            var length = PitchBoundary.PitchLength * 0.5f - margin;
            return new Vector3(Mathf.Clamp(point.x, -width, width), point.y,
                Mathf.Clamp(point.z, -length, length));
        }

        private float NearestOpponentDistance(Vector3 position)
        {
            var nearest = 20f;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate.TeamDirection == TeamDirection)
                    continue;
                var delta = candidate.transform.position - position;
                delta.y = 0f;
                nearest = Mathf.Min(nearest, delta.magnitude);
            }
            return nearest;
        }
    }
}
