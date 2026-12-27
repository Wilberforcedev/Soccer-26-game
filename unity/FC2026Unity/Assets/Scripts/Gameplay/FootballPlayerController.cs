using System.Collections.Generic;
using UnityEngine;
using FC2026.Core;
using FC2026.World;

namespace FC2026.Gameplay
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class FootballPlayerController : MonoBehaviour
    {
        private static readonly List<FootballPlayerController> Registry = new();
        private static FootballPlayerController previousSwitchSource;
        private static float previousSwitchAt = -99f;
        private const float SwitchCycleWindow = 1.1f;
        private const float MaxTackleBallHeight = 1.55f;
        private const float ShotChargeDuration = 0.9f;
        // Preserve the original release threshold and fill the meter at that point.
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

        public void Configure(PlayerRole role, Vector3 homePosition, int teamDirection, PlayerMatchProfile profile)
        {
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
            {
                mobileMove = Vector2.zero;
                mobileSprint = false;
                mobilePassHeld = false;
                mobileDinkHeld = false;
                mobileCrossHeld = false;
                mobileJockeyHeld = false;
                mobileSecondManPressHeld = false;
                mobileShieldHeld = false;
                mobileShotHeld = false;
                mobileCornerShieldHeld = false;
                mobileCornerAvoidanceHeld = false;
            }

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

            var passHeld = mobilePassHeld || Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.JoystickButton2);
            if (passHeld)
            {
                passHoldTime = Mathf.Min(LobThreshold, passHoldTime + Time.deltaTime);
            }
            else if (passInputHeld)
            {
                if (LobReady)
                    QueueLoftedPass();
                else
                    QueuePass();
                passHoldTime = 0f;
            }
            passInputHeld = passHeld;

            var dinkHeld = mobileDinkHeld || Input.GetKey(KeyCode.T);
            if (dinkHeld)
            {
                dinkHoldTime = Mathf.Min(0.65f, dinkHoldTime + Time.deltaTime);
            }
            else if (dinkInputHeld)
            {
                queuedDinkPower01 = Mathf.Clamp01(dinkHoldTime / 0.65f);
                QueueDinkedPass();
                dinkHoldTime = 0f;
            }
            dinkInputHeld = dinkHeld;

            var crossHeld = mobileCrossHeld || Input.GetKey(KeyCode.F);
            if (crossHeld)
            {
                crossHoldTime = Mathf.Min(CrossChargeDuration, crossHoldTime + Time.deltaTime);
            }
            else if (crossInputHeld)
            {
                queuedCrossPower01 = Mathf.Clamp01(crossHoldTime / CrossChargeDuration);
                QueueCross();
                crossHoldTime = 0f;
            }
            crossInputHeld = crossHeld;
            if (passFollowArmed && !HasBall && !passInputHeld)
                passFollowArmed = false;

            UpdateSecondaryPress();
            var shotHeld = mobileShotHeld || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0);
            if (shotHeld)
            {
                shotChargeTime = Mathf.Min(ShotChargeDuration, shotChargeTime + Time.deltaTime);
            }
            else if (shotChargeInputHeld)
            {
                QueueFinish(OneTouchAction.Shoot, ShotCharge01);
                shotChargeTime = 0f;
            }
            shotChargeInputHeld = shotHeld;

            if (Input.GetKeyDown(KeyCode.R))
                QueueLoftedPass();
            if (Input.GetKeyDown(KeyCode.Q))
            {
                if (Input.GetKey(KeyCode.T) || mobileDinkHeld || dinkInputHeld)
                    dinkedThroughPassQueued = true;
                else
                    QueueThroughBall();
            }
            if (Input.GetKeyDown(KeyCode.B))
                QueueLowDrivenShot();
            if (Input.GetKeyDown(KeyCode.G))
            {
                if (HasBall && (Input.GetKey(KeyCode.E) || passInputHeld))
                    passFollowArmed = true;
                else
                    SimpleFootballAI.TriggerCurvedRun(this);
            }
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.JoystickButton1))
                tackleQueued = true;
            if (Input.GetKeyDown(KeyCode.Tab))
                SwitchToNearestTeammate();
        }

        private void FixedUpdate()
        {
            offBalanceTimer = Mathf.Max(0f, offBalanceTimer - Time.fixedDeltaTime);
            kickLock = Mathf.Max(0f, kickLock - Time.fixedDeltaTime);
            tackleCooldown = Mathf.Max(0f, tackleCooldown - Time.fixedDeltaTime);

            if (!IsUserControlled)
            {
                if (!MatchManager3D.IsLive)
                {
                    UpdateStamina(false, 0f);
                    return;
                }

                var aiSpeed = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude;
                UpdateStamina(aiSpeed > moveSpeed * 1.02f, aiSpeed);
                return;
            }

            var match = MatchManager3D.Instance;
            if (match != null && match.ShouldHoldForSetPiece(this))
            {
                ClearQueuedActions();
                Decelerate(acceleration);
                UpdateStamina(false, 0f);
                return;
            }

            if (MatchManager3D.IsCornerPrep)
            {
                UpdateCornerPrepMovement();
                return;
            }

            if (!MatchManager3D.IsLive)
            {
                ClearQueuedActions();
                Decelerate(acceleration);
                UpdateStamina(false, 0f);
                return;
            }

            var move = ReadMove();
            var setPieceBall = BallController.Instance;
            var cornerTakerWithBall = match != null && match.CornerPrepTaker == this &&
                                      setPieceBall != null && setPieceBall.IsOwnedBy(this);
            if (match != null &&
                (match.IsPenaltyTaker(this) || match.IsFreeKickTaker(this) ||
                 match.IsKickoffTaker(this) || match.IsThrowInTaker(this) || cornerTakerWithBall))
                move = Vector2.zero;
            var shielding = IsShielding;
            var jockeying = IsJockeying;
            var desired = new Vector3(move.x, 0f, move.y);
            if (desired.sqrMagnitude > 1f)
                desired.Normalize();

            if (jockeying)
                passFollowRunActive = false;

            var passFollowRunning = false;
            if (passFollowRunActive)
            {
                if (move.sqrMagnitude > 0.08f)
                {
                    passFollowRunActive = false;
                }
                else
                {
                    var progress = 1f - Mathf.Clamp01(passFollowTime / 2.7f);
                    var curve = Vector3.right * (Mathf.Sin(progress * Mathf.PI) * passFollowSide * 2.6f);
                    var current = Flat(transform.position);
                    var followPoint = Vector3.Lerp(passFollowStart, passFollowTarget, progress) + curve;
                    var followDirection = followPoint - current;
                    var remaining = passFollowTarget - current;
                    if (remaining.sqrMagnitude < 1f || passFollowTime <= 0f)
                    {
                        passFollowRunActive = false;
                    }
                    else
                    {
                        if (followDirection.sqrMagnitude < 0.2f)
                            followDirection = remaining;
                        desired = followDirection.normalized;
                        passFollowRunning = true;
                        passFollowTime = Mathf.Max(0f, passFollowTime - Time.fixedDeltaTime);
                    }
                }
            }

            var sprinting = ReadSprint() && move.sqrMagnitude > 0.02f &&
                            stamina > 0.04f && !shielding && !jockeying && !passFollowRunning;
            var carryFactor = HasBall ? 0.93f : 1f;
            var fatigueFactor = Mathf.Lerp(0.74f, 1f, stamina);
            var shieldingFactor = shielding ? 0.68f : 1f;
            // The selected player's pace rating scales their movement and sprint speed.
            var jockeySpeedFactor = Mathf.Lerp(1.06f, 1.18f, agilityStat);
            var desiredSpeed = (jockeying
                ? moveSpeed * jockeySpeedFactor * paceMultiplier * fatigueFactor
                : passFollowRunning
                    ? moveSpeed * 0.92f * paceMultiplier * fatigueFactor
                    : (sprinting
                        ? sprintSpeed * (playStyles.Has(PlayerPlayStyle.Rapid) ? 1.045f : 1f)
                        : moveSpeed) * paceMultiplier *
                      fatigueFactor * carryFactor * shieldingFactor) *
                               (offBalanceTimer > 0f ? offBalanceSpeedFactor : 1f);

            var horizontal = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            if (desired.sqrMagnitude > 0.01f)
            {
                lastMoveDirection = desired.normalized;
                var targetVelocity = desired * desiredSpeed;
                var agilityFactor = Mathf.Lerp(0.84f, 1.16f, agilityStat);
                var contactAcceleration = (offBalanceTimer > 0f
                    ? acceleration * offBalanceAccelerationFactor
                    : acceleration) * agilityFactor * (jockeying ? 1.12f : 1f);
                var changed = Vector3.MoveTowards(horizontal, targetVelocity, contactAcceleration * Time.fixedDeltaTime);
                body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);

                if (!jockeying)
                {
                    var look = Quaternion.LookRotation(lastMoveDirection, Vector3.up);
                    var turnRate = rotationSpeed * Mathf.Lerp(0.84f, 1.16f, agilityStat);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, turnRate * Time.fixedDeltaTime);
                }
            }
            else
                Decelerate(acceleration * (jockeying ? 1.15f : 0.85f));

            if (jockeying)
            {
                // Track the attacker's hips through small touches, but turn
                // toward the exposed ball as it moves out of their control.
                var ball = BallController.Instance;
                var hips = ball.Owner.transform.position;
                var reach = Flat(ball.Position - hips);
                var focus = hips + reach * Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(0.75f, 1.8f, reach.magnitude));
                var facing = Flat(focus - transform.position);
                if (facing.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing),
                        rotationSpeed * 1.35f * Time.fixedDeltaTime);
            }

            UpdateStamina(sprinting, horizontal.magnitude);

            if (tackleQueued)
            {
                tackleQueued = false;
                AttemptTackle();
            }

            if (passQueued)
            {
                passQueued = false;
                var lofted = loftedPassQueued;
                var dinked = dinkedPassQueued;
                var dinkedThrough = dinked && dinkedThroughPassQueued;
                var dinkPower = queuedDinkPower01;
                loftedPassQueued = false;
                dinkedPassQueued = false;
                dinkedThroughPassQueued = false;
                queuedDinkPower01 = 0f;
                AttemptPass(dinkedThrough, lofted, dinked, dinkPower);
            }

            if (throughBallQueued)
            {
                throughBallQueued = false;
                AttemptPass(true);
            }

            if (crossQueued)
            {
                crossQueued = false;
                var crossPower = queuedCrossPower01;
                queuedCrossPower01 = 0f;
                AttemptCross(crossPower);
            }

            if (queuedShot.HasValue)
            {
                var shot = queuedShot.Value;
                queuedShot = null;
                Finish(shot, queuedShotPower01, null);
                queuedShotPower01 = 0f;
            }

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

        private void UpdateCornerPrepMovement()
        {
            var move = ReadMove();
            var shielding = mobileCornerShieldHeld || Input.GetKey(KeyCode.V);
            var sprinting = ReadSprint() && move.sqrMagnitude > 0.02f && stamina > 0.04f && !shielding;
            var desired = new Vector3(move.x, 0f, move.y);
            if (desired.sqrMagnitude > 1f)
                desired.Normalize();

            var speed = (sprinting ? sprintSpeed : moveSpeed) * paceMultiplier *
                        Mathf.Lerp(0.74f, 1f, stamina) * (shielding ? 0.68f : 1f);
            var horizontal = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            if (desired.sqrMagnitude > 0.01f)
            {
                lastMoveDirection = desired.normalized;
                var targetVelocity = desired * speed;
                var changed = Vector3.MoveTowards(horizontal, targetVelocity, acceleration * Time.fixedDeltaTime);
                var next = body.position + changed * Time.fixedDeltaTime;
                next.x = Mathf.Clamp(next.x, -32.5f, 32.5f);
                next.z = Mathf.Clamp(next.z, -51.5f, 51.5f);
                body.position = next;
                body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);

                var look = Quaternion.LookRotation(lastMoveDirection, Vector3.up);
                var turnRate = rotationSpeed * Mathf.Lerp(0.84f, 1.16f, agilityStat);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, turnRate * Time.fixedDeltaTime);
            }
            else
            {
                Decelerate(acceleration * (shielding ? 1.5f : 0.85f));
            }

            UpdateStamina(sprinting, horizontal.magnitude);
        }

        private void Decelerate(float rate)
        {
            var horizontal = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            var changed = Vector3.MoveTowards(horizontal, Vector3.zero, rate * Time.fixedDeltaTime);
            body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);
        }

        private void UpdateStamina(bool sprinting, float speed)
        {
            var drainFactor = Mathf.Lerp(1.15f, 0.85f, physicalStat);
            var recoveryFactor = Mathf.Lerp(0.85f, 1.15f, physicalStat);
            if (sprinting)
                stamina -= staminaDrain * drainFactor * Time.fixedDeltaTime;
            else
                stamina += (speed < 1.2f ? staminaRecovery : staminaRecovery * 0.55f) * recoveryFactor * Time.fixedDeltaTime;
            stamina = Mathf.Clamp01(stamina);
        }

        private void TryClaimLooseBall()
        {
            var ball = BallController.Instance;
            if (CanControlLooseBall(ball))
                ball.Claim(this);
        }

        public bool CanControlLooseBall(BallController ball)
        {
            if (ball == null || !ball.CanContest(this) || kickLock > 0f || !ball.CanBeControlledBy(this))
                return false;
            if (!IsGoalkeeper && ball.Position.y - transform.position.y >= HeaderContactMinHeight)
                return false;

            var delta = ball.Position - transform.position;
            delta.y = 0f;
            var horizontalSpeed = ball.ReceptionSpeed(this);
            var controlRadiusAtSpeed = controlRadius * Mathf.Lerp(
                1f, 0.55f, Mathf.InverseLerp(8f, 24f, horizontalSpeed));
            if (playStyles.Has(PlayerPlayStyle.Intercept))
                controlRadiusAtSpeed *= 1.07f;

            // AI defenders must get closer to opponent-touched loose balls;
            // manual control keeps full reach for a well-timed interception.
            if (!IsUserControlled && !IsGoalkeeper && ball.LastKicker != null)
            {
                var lastTouch = ball.LastKicker.GetComponent<FootballPlayerController>();
                if (lastTouch != null && lastTouch.TeamId != TeamId)
                    controlRadiusAtSpeed *= 0.82f;
            }

            return delta.sqrMagnitude <= controlRadiusAtSpeed * controlRadiusAtSpeed;
        }

        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);

        private Vector2 ReadMove()
        {
            if (Application.isMobilePlatform) return mobileMove;
            return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
        }

        private bool ReadSprint()
        {
            var keyboardSprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            return keyboardSprint || (Application.isMobilePlatform && mobileSprint);
        }

        public void SetMobileMove(Vector2 direction, bool sprint = false)
        {
            mobileMove = Vector2.ClampMagnitude(direction, 1f);
            mobileSprint = sprint;
        }

        // A dropped or interrupted touch must not run the usual release-to-kick path.
        // Leave unrelated fingers and already queued actions alone.
        internal void CancelInterruptedCharges(MatchTouchControls touches)
        {
            if (touches.Canceled(MatchControl.Shoot))
            {
                shotChargeInputHeld = false;
                shotChargeTime = 0f;
            }
            if (touches.Canceled(MatchControl.Pass))
            {
                passInputHeld = false;
                passHoldTime = 0f;
            }
            if (touches.Canceled(MatchControl.Cross))
            {
                crossInputHeld = false;
                crossHoldTime = 0f;
            }
            if (touches.Canceled(MatchControl.Dink))
            {
                dinkInputHeld = dinkedThroughPassQueued = false;
                dinkHoldTime = 0f;
            }
        }

        public void SetMobileShotHeld(bool held) => mobileShotHeld = held;
        public void SetMobilePassHeld(bool held) => mobilePassHeld = held;
        public void SetMobileDinkHeld(bool held) => mobileDinkHeld = held;
        public void SetMobileCrossHeld(bool held) => mobileCrossHeld = held;
        public void SetMobileJockeyHeld(bool held) => mobileJockeyHeld = held;
        public void SetMobileSecondManPressHeld(bool held) => mobileSecondManPressHeld = held;
        public void SetMobileShieldHeld(bool held) => mobileShieldHeld = held;

        public void SetMobileCornerShieldHeld(bool held) => mobileCornerShieldHeld = held;
        public void TogglePassFollowArm()
        {
            if (HasBall)
                passFollowArmed = !passFollowArmed;
        }

        public void SetMobileCornerAvoidanceHeld(bool held)
        {
            mobileCornerAvoidanceHeld = held;
            SetCornerAvoidanceHeld(held);
        }
        public void SetCornerAvoidanceHeld(bool held)
        {
            if (cornerAvoidanceActive == held)
                return;

            cornerAvoidanceActive = held;
            if (held)
            {
                var ownCollider = GetComponent<Collider>();
                if (ownCollider == null)
                    return;

                foreach (var candidate in Registry)
                {
                    if (candidate == null || candidate.TeamDirection == TeamDirection)
                        continue;

                    var otherCollider = candidate.GetComponent<Collider>();
                    if (otherCollider == null || !ownCollider.enabled || !otherCollider.enabled)
                        continue;

                    Physics.IgnoreCollision(ownCollider, otherCollider, true);
                    cornerIgnoredCollisions.Add((ownCollider, otherCollider));
                }
                return;
            }

            RestoreCornerAvoidance();
        }

        private void RestoreCornerAvoidance()
        {
            foreach (var pair in cornerIgnoredCollisions)
            {
                if (pair.own != null && pair.other != null)
                    Physics.IgnoreCollision(pair.own, pair.other, false);
            }
            cornerIgnoredCollisions.Clear();
            cornerAvoidanceActive = false;
        }

        private void UpdateSecondaryPress()
        {
            SecondaryPressPlayer = null;
            var ball = BallController.Instance;
            var pressHeld = mobileSecondManPressHeld || Input.GetKey(KeyCode.C);
            if (!pressHeld || ball == null || ball.Owner == null || ball.Owner.TeamId == TeamId)
                return;

            var ballCarrier = ball.Owner;
            var bestDistance = 28f * 28f;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate == this || candidate.IsUserControlled ||
                    candidate.IsGoalkeeper || candidate.TeamId != TeamId)
                    continue;

                var separation = candidate.transform.position - ballCarrier.transform.position;
                separation.y = 0f;
                if (separation.sqrMagnitude >= bestDistance)
                    continue;

                bestDistance = separation.sqrMagnitude;
                SecondaryPressPlayer = candidate;
            }
        }

        internal void ContinueInputFrom(FootballPlayerController passer)
        {
            // A press may start before the catch and end after control changes.
            passInputHeld = passer.passInputHeld;
            mobilePassHeld = passer.mobilePassHeld;
            passHoldTime = passer.passHoldTime;
            shotChargeInputHeld = passer.shotChargeInputHeld;
            mobileShotHeld = passer.mobileShotHeld;
            shotChargeTime = passer.shotChargeTime;
        }

        private bool BufferAction(OneTouchAction action, float power = 0f)
        {
            var ball = BallController.Instance;
            return ball != null && ball.IntendedReceiver != null &&
                   ball.QueueOneTouch(this, ReadMove(), action, power);
        }

        public void QueuePass() => QueueStandardPass(false);
        public void QueueLoftedPass() => QueueStandardPass(true);

        private void QueueStandardPass(bool lofted)
        {
            if (BufferAction(lofted ? OneTouchAction.Lob : OneTouchAction.Pass))
                return;
            loftedPassQueued = lofted;
            dinkedPassQueued = false;
            dinkedThroughPassQueued = false;
            queuedDinkPower01 = 0f;
            passQueued = true;
        }

        public void QueueDinkedPass() { loftedPassQueued = false; dinkedPassQueued = true; passQueued = true; }
        public void QueueThroughBall()
        {
            if (mobileDinkHeld || dinkInputHeld)
                dinkedThroughPassQueued = true;
            else if (!BufferAction(OneTouchAction.Through))
                throughBallQueued = true;
        }
        public void QueueCross() => crossQueued = true;
        public void QueueShot() => QueueFinish(OneTouchAction.Shoot);
        public void QueueChipShot() => QueueFinish(OneTouchAction.Chip);
        public void QueueFinesseShot() => QueueFinish(OneTouchAction.Finesse);
        public void QueueLowDrivenShot() => QueueFinish(OneTouchAction.Low);

        private void QueueFinish(OneTouchAction shot, float power = 0f)
        {
            if (BufferAction(shot, power))
                return;
            queuedShot = shot;
            queuedShotPower01 = power;
        }

        internal void PlayFirstTouch(OneTouchAction action, Vector2 aim, float power)
        {
            switch (action)
            {
                case OneTouchAction.Pass:
                case OneTouchAction.Lob:
                case OneTouchAction.Through:
                    AttemptPass(action == OneTouchAction.Through, action == OneTouchAction.Lob, aimOverride: aim);
                    break;
                default:
                    Finish(action, power, ChooseShotTargetX(aim.x));
                    break;
            }
        }

        private void Finish(OneTouchAction shot, float power, float? targetX)
        {
            AttemptShot(shot == OneTouchAction.Chip, shot == OneTouchAction.Finesse,
                targetX, power, shot == OneTouchAction.Low);
        }

        public void QueueTackle() => tackleQueued = true;

        public void ClearQueuedActions()
        {
            passQueued = false;
            loftedPassQueued = false;
            dinkedPassQueued = false;
            dinkedThroughPassQueued = false;
            dinkInputHeld = false;
            mobileDinkHeld = false;
            dinkHoldTime = 0f;
            queuedDinkPower01 = 0f;
            passInputHeld = false;
            mobilePassHeld = false;
            passHoldTime = 0f;
            throughBallQueued = false;
            crossQueued = false;
            crossInputHeld = false;
            mobileCrossHeld = false;
            crossHoldTime = 0f;
            queuedCrossPower01 = 0f;
            queuedShot = null;
            tackleQueued = false;
            mobileShotHeld = false;
            mobileSecondManPressHeld = false;
            mobileShieldHeld = false;
            mobileJockeyHeld = false;
            passFollowArmed = false;
            passFollowRunActive = false;
            passFollowTime = 0f;
            SecondaryPressPlayer = null;
            shotChargeInputHeld = false;
            shotChargeTime = 0f;
            queuedShotPower01 = 0f;
        }

        internal static Vector3 SwitchTarget(BallController ball, int teamId)
        {
            // Look just ahead of a dribbler or a moving loose ball, never beyond the pitch.
            var carrier = ball.Owner;
            if (carrier != null && carrier.TeamId == teamId)
                return ball.Position;
            var velocity = carrier != null ? carrier.Body.linearVelocity : ball.Velocity;
            var lead = Vector3.ClampMagnitude(Flat(velocity) * 0.25f, 4f);
            return InsidePitch(ball.Position + lead, 0f);
        }

        public FootballPlayerController SwitchToNearestTeammate()
        {
            var ball = BallController.Instance;
            var reference = ball != null ? SwitchTarget(ball, TeamId) : transform.position;
            var cyclePrevious = Time.time - previousSwitchAt <= SwitchCycleWindow
                ? previousSwitchSource
                : null;
            FootballPlayerController nearest = null;
            FootballPlayerController previousFallback = null;
            var nearestDistance = float.MaxValue;
            var fallbackDistance = float.MaxValue;

            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate == this || candidate.TeamDirection != TeamDirection ||
                    candidate.IsUserControlled || candidate.IsGoalkeeper)
                    continue;

                var toBall = candidate.transform.position - reference;
                toBall.y = 0f;
                var distance = toBall.sqrMagnitude;

                // Consecutive switch taps cycle past the player we just left,
                // instead of snapping straight back to that same player.
                if (candidate == cyclePrevious)
                {
                    if (distance < fallbackDistance)
                    {
                        fallbackDistance = distance;
                        previousFallback = candidate;
                    }
                    continue;
                }

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = candidate;
                }
            }

            // Keep switching functional in small squads with no alternate outfielder.
            if (nearest == null)
                nearest = previousFallback;
            if (nearest == null)
                return this;

            previousSwitchSource = this;
            previousSwitchAt = Time.time;

            var oldAi = GetComponent<SimpleFootballAI>();
            if (oldAi != null) oldAi.enabled = true;
            SetUserControlled(false);

            var newAi = nearest.GetComponent<SimpleFootballAI>();
            if (newAi != null) newAi.enabled = false;
            nearest.SetUserControlled(true);
            return nearest;
        }

        public float TackleCooldown => tackleCooldown;

        // Measure how much of the path to the ball is blocked by the carrier.
        // The same geometry guides CPU footwork and resolves the challenge.
        internal float TackleCover(FootballPlayerController carrier, Vector3 ballPosition)
        {
            var path = Flat(ballPosition - transform.position);
            var toCarrier = Flat(carrier.transform.position - transform.position);
            var along = Vector3.Dot(toCarrier, path);
            if (along <= 0f || along >= path.sqrMagnitude)
                return 0f;
            var clearance = (toCarrier - path * (along / path.sqrMagnitude)).magnitude;
            return Mathf.InverseLerp(0.65f, 0.18f, clearance);
        }

        public bool AttemptTackle()
        {
            var ball = BallController.Instance;
            var match = MatchManager3D.Instance;
            if (ball == null || ball.IsHeldByKeeper || tackleCooldown > 0f || kickLock > 0f ||
                (match != null && (!MatchManager3D.IsLive || match.ShouldHoldForSetPiece(this))))
                return false;

            var carrier = ball.Owner;
            if ((carrier == null && !ball.IsFree) || (carrier != null && carrier.TeamId == TeamId))
                return false;
            if (carrier != null && match != null && (match.IsCornerRestartTaker(carrier) ||
                match.IsGoalKickTaker(carrier) || match.IsThrowInTaker(carrier) ||
                match.IsIndirectFreeKickTaker(carrier) || match.IsDirectFreeKickTaker(carrier)))
                return false;

            var delta = Flat(ball.Position - transform.position);
            var distance = delta.magnitude;
            var reach = IsUserControlled ? 2.28f : 2.05f;
            var direction = distance > 0.01f ? delta / distance : transform.forward;
            var facingBall = Vector3.Dot(transform.forward, direction);
            // A ball at the player's feet needs no lunge. Farther away, require
            // the tackler to turn toward it before committing to the challenge.
            if (distance > reach || ball.Position.y > MaxTackleBallHeight ||
                (distance > 0.75f && facingBall < -0.15f))
                return false;

            tackleCooldown = 0.58f;
            var lateral = Vector3.Dot(transform.right, delta) / Mathf.Max(0.75f, distance);
            motion?.TriggerTackle(SelectLeftFoot(ball.Position), lateral);
            var lunge = Mathf.InverseLerp(0.6f, reach, distance);
            body.AddForce(direction * (2.1f * lunge), ForceMode.VelocityChange);

            // Recoveries are not dispossessions. A difficult touch can also spill.
            if (carrier == null)
            {
                ball.Claim(this);
                return ball.IsOwnedBy(this);
            }

            var approachBonus = Mathf.Lerp(-0.12f, 0.06f, Mathf.Clamp01((facingBall + 1f) * 0.5f));
            var defenderBonus = Role == PlayerRole.Defender ? 0.12f : Role == PlayerRole.Midfielder ? 0.05f : 0f;
            var skillBonus = (defendingStat - 0.6f) * 0.24f;
            var carrierResistance = (carrier.PhysicalStat - 0.5f) * 0.10f +
                                    (carrier.BalanceStat - 0.5f) * 0.10f +
                                    (carrier.DribblingStat - 0.5f) * 0.08f;

            var cover = TackleCover(carrier, ball.Position);
            var shielded = carrier.IsShielding;
            var protection = cover * (shielded ? 0.48f : 0.22f);
            var chance = Mathf.Clamp(
                Mathf.Lerp(0.36f, 0.78f, stamina) + defenderBonus + skillBonus + approachBonus -
                carrierResistance - protection, 0f, 0.9f);

            if ((shielded && cover >= 1f) || Random.value >= chance)
            {
                var toCarrier = Flat(carrier.transform.position - transform.position);
                var challengeFromBehind = Vector3.Dot(carrier.transform.forward, toCarrier.normalized) > 0.15f;
                var foulChance = Mathf.Lerp(0.2f, 0.08f, defendingStat);
                if (IsUserControlled)
                {
                    foulChance *= 0.75f;
                }
                else
                {
                    var ai = GetComponent<SimpleFootballAI>();
                    if (ai != null && ai.TacticPreset == MatchTacticPreset.HighPress)
                        foulChance *= 1.15f;
                }

                if (challengeFromBehind && Random.value < Mathf.Clamp01(foulChance))
                    MatchManager3D.Instance?.AwardFoul(carrier.TeamDirection, carrier.transform.position);
                return false;
            }

            ball.Steal(this);
            if (!ball.IsOwnedBy(this))
                return false;
            match?.RecordTackleWon(TeamId);
            return true;
        }

        internal void ReceiveTouch(Vector3 contact, Vector3 incoming)
        {
            motion?.TriggerReception(contact, incoming - body.linearVelocity);
        }

        // Use the preferred foot for central contact and the near foot for wider balls.
        private bool SelectLeftFoot(Vector3 ballPosition)
        {
            var localX = transform.InverseTransformPoint(ballPosition).x;
            return Mathf.Abs(localX) < 0.12f ? prefersLeftFoot : localX < 0f;
        }

        public float SelectShotTargetX() => ChooseShotTargetX();

        public bool AttemptShot(bool chip = false, bool finesse = false, float? targetXOverride = null, float powerCharge01 = 0f, bool lowDriven = false)
        {
            var ball = BallController.Instance;
            var header = CanHeaderBall(ball);
            // An unreachable cross cannot fall back to the larger ground kick radius.
            if (!header && ball != null && ball.Owner == null && !IsGoalkeeper &&
                ball.Position.y - transform.position.y >= HeaderContactMinHeight)
                return false;
            if (header && MatchManager3D.Instance != null &&
                MatchManager3D.Instance.CheckOffsideContact(this))
                return false;
            if ((!header && !CanPlayBall(ball)) || kickLock > 0f)
                return false;
            if (MatchManager3D.Instance != null && MatchManager3D.Instance.IsThrowInTaker(this))
                return false;

            var goalZ = TeamDirection * (PitchBoundary.PitchLength * 0.5f + ball.WorldRadius);
            var targetX = targetXOverride ?? ChooseShotTargetX();
            var flat = new Vector3(targetX - ball.Position.x, 0f, goalZ - ball.Position.z);
            var distance = flat.magnitude;
            if (distance > 44f || distance < 0.1f)
                return false;
            flat.Normalize();

            if (header)
                return AttemptHeaderShot(ball, distance, flat, powerCharge01);

            var useLeftFoot = SelectLeftFoot(ball.Position);
            var footAccuracy = useLeftFoot == prefersLeftFoot ? 1f : 0.88f;
            var pressureDistance = NearestOpponentDistance(transform.position);
            // A close marker makes accurate placement harder, even for a skilled shooter.
            var pressureAccuracy = Mathf.Lerp(0.78f, 1f, Mathf.InverseLerp(1.4f, 5f, pressureDistance));
            var accuracy = Mathf.Lerp(0.55f, 0.95f, shootingStat)
                           * Mathf.Clamp01(1.18f - distance * 0.011f)
                           * Mathf.Lerp(0.82f, 1f, stamina)
                           * footAccuracy
                           * pressureAccuracy
                           * Mathf.Lerp(1f, 0.9f, Mathf.Clamp01(powerCharge01))
                           * (finesse && playStyles.Has(PlayerPlayStyle.FinesseShot) ? 1.06f : 1f);
            var error = (1f - Mathf.Min(0.99f, accuracy)) * (0.10f + distance * 0.0035f);
            flat = (flat + Vector3.Cross(Vector3.up, flat) * Random.Range(-error, error)).normalized;

            // Longer shots need more pace; BallController still enforces the global speed limit.
            var distancePower = Mathf.Lerp(1f, 1.4f, Mathf.InverseLerp(20f, 44f, distance));
            var power = Mathf.Lerp(15.5f, 26.5f, shootingStat) *
                        Mathf.Lerp(0.92f, 1.07f, Mathf.Clamp01(distance / 36f)) * distancePower *
                        Mathf.Lerp(1f, 1.2f, Mathf.Clamp01(powerCharge01));
            if (chip) power *= 0.72f;
            else if (finesse) power *= 0.95f;

            var lift = lowDriven ? 0.02f : chip ? 0.5f : finesse ? 0.11f :
                Mathf.Clamp(0.085f + distance * 0.0014f, 0.085f, 0.155f);
            var curve = finesse && !lowDriven
                ? TeamDirection * Mathf.Sign(targetX - ball.Position.x) * (3.5f + shootingStat * 5.5f) *
                  (playStyles.Has(PlayerPlayStyle.FinesseShot) ? 1.14f : 1f)
                : 0f;

            motion?.TriggerShot(useLeftFoot, flat, lift, curve, powerCharge01,
                ball.Position.y - transform.position.y);
            ball.Kick(flat, power, lift, transform, curve);
            MatchManager3D.Instance?.RecordShot(TeamId, IsShotOnTarget(ball));
            kickLock = 0.32f;
            return true;
        }

        private void BeginPassFollowRun(Vector3 receiverPosition)
        {
            passFollowStart = Flat(transform.position);
            var receiver = Flat(receiverPosition);
            var startProgress = passFollowStart.z * TeamDirection;
            var receiverProgress = receiver.z * TeamDirection;
            var targetProgress = Mathf.Min(
                Mathf.Max(startProgress + 5.5f, receiverProgress + 6f),
                Mathf.Min(startProgress + 14f, 48f));
            passFollowSide = Mathf.Abs(receiver.x) > 3f
                ? -Mathf.Sign(receiver.x)
                : Mathf.Abs(passFollowStart.x) > 2f ? -Mathf.Sign(passFollowStart.x) : 1f;
            passFollowTarget = new Vector3(
                Mathf.Clamp(receiver.x + passFollowSide * 3.5f, -27f, 27f),
                0f,
                targetProgress * TeamDirection);
            passFollowTime = 2.7f;
            passFollowRunActive = true;
        }

        internal bool CanHeaderBall(BallController ball)
        {
            if (ball == null || IsGoalkeeper || kickLock > 0f || !ball.CanContest(this))
                return false;

            var delta = ball.Position - transform.position;
            if (delta.y < HeaderContactMinHeight || delta.y > HeaderContactMaxHeight)
                return false;

            delta.y = 0f;
            return delta.sqrMagnitude <= HeaderReach * HeaderReach;
        }

        internal bool AttemptBufferedHeader(float aim, float power) =>
            AttemptShot(targetXOverride: ChooseShotTargetX(aim), powerCharge01: power);

        private bool AttemptHeaderShot(BallController ball, float distance, Vector3 flat, float powerCharge01)
        {
            var pressureDistance = NearestOpponentDistance(transform.position);
            var contact = ball.Position - transform.position;
            var stretch = Mathf.InverseLerp(0.35f, HeaderReach, Flat(contact).magnitude);
            var contactQuality = Mathf.Clamp01(1f - Mathf.Abs(contact.y - 1.8f) * 0.55f - stretch * 0.22f);
            var pressureAccuracy = Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(1.2f, 5f, pressureDistance));
            var accuracy = Mathf.Lerp(0.3f, 0.78f, shootingStat) * contactQuality *
                           pressureAccuracy * Mathf.Lerp(0.82f, 1f, stamina) *
                           Mathf.Lerp(1f, 0.92f, Mathf.Clamp01(powerCharge01)) *
                            (playStyles.Has(PlayerPlayStyle.Aerial) ? 1.06f : 1f);
            var error = (1f - accuracy) * (0.16f + distance * 0.0045f);
            var lateral = Vector3.Cross(Vector3.up, flat).normalized;
            flat = (flat + lateral * Random.Range(-error, error)).normalized;

            var horizontalSpeed = Mathf.Lerp(12.5f, 16f, shootingStat) *
                                  Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(powerCharge01));
            var flightTime = Mathf.Max(0.08f, distance / horizontalSpeed);
            var targetHeight = Mathf.Lerp(0.65f, 1.45f, shootingStat);
            var gravity = Mathf.Max(1f, -Physics.gravity.y);
            var verticalSpeed = (targetHeight - ball.Position.y +
                                 0.5f * gravity * flightTime * flightTime) / flightTime;
            var power = Mathf.Sqrt(horizontalSpeed * horizontalSpeed + verticalSpeed * verticalSpeed);
            var lift = power > 0.01f ? verticalSpeed / power : 0f;

            motion?.TriggerHeader(contact.y, contact, flat);
            ball.Kick(flat, power, lift, transform);
            MatchManager3D.Instance?.RecordShot(TeamId, IsShotOnTarget(ball));
            kickLock = 0.46f;
            return true;
        }

        private bool IsShotOnTarget(BallController ball)
        {
            var position = ball.Position;
            var velocity = ball.Velocity;
            return PitchBoundary.IsShotOnTarget(position.x, position.y, position.z,
                velocity.x, velocity.y, velocity.z, TeamDirection, ball.WorldRadius, Physics.gravity.y);
        }

        private float ChooseShotTargetX(float? aimOverride = null)
        {
            var keeperX = 0f;
            var foundKeeper = false;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate.TeamDirection == TeamDirection || !candidate.IsGoalkeeper)
                    continue;
                keeperX = candidate.transform.position.x;
                foundKeeper = true;
                break;
            }

            var side = foundKeeper && Mathf.Abs(keeperX) > 0.2f
                ? -Mathf.Sign(keeperX)
                : Mathf.Sign(transform.position.x);
            if (side == 0f)
                side = Random.value < 0.5f ? -1f : 1f;

            // Only the user-controlled player reads directional aim input.
            // CPU shot placement must not change with the human player's movement.
            var aimInput = aimOverride ?? (IsUserControlled
                ? (Application.isMobilePlatform ? mobileMove.x : Input.GetAxisRaw("Horizontal"))
                : 0f);
            return PitchBoundary.ShotTargetX(side, aimInput);
        }

        public bool AttemptCross(float power01 = 0.68f)
        {
            var ball = BallController.Instance;
            if (!CanPlayBall(ball) || kickLock > 0f ||
                (MatchManager3D.Instance != null && MatchManager3D.Instance.IsThrowInTaker(this)))
                return false;

            // Crosses are a wide attacking option, aimed into the box rather than at a teammate.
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
            KickDelivery(ball, useLeftFoot, flat, speed, lift, Mathf.Sign(-transform.position.x) * 0.8f);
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
                var body = candidate.Body;
                var predicted = candidatePosition;
                if (body != null)
                    predicted += new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z) * travelTime;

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

        internal void KickDelivery(BallController ball, bool leftFoot, Vector3 direction,
            float speed, float lift, float curve = 0f)
        {
            motion?.TriggerPass(leftFoot, direction, speed, lift, curve, ball.Position.y - transform.position.y);
            ball.Kick(direction, speed, lift, transform, curve);
        }

        public bool AttemptClearance()
        {
            var ball = BallController.Instance;
            if (!CanPlayBall(ball) || kickLock > 0f ||
                (MatchManager3D.Instance != null && MatchManager3D.Instance.IsThrowInTaker(this)))
                return false;

            // Send danger away from the middle and upfield when a defender is pressed near goal.
            var side = Mathf.Abs(transform.position.x) > 2f
                ? Mathf.Sign(transform.position.x)
                : (Random.value < 0.5f ? -1f : 1f);
            var direction = new Vector3(side * 0.48f, 0f, TeamDirection * 0.88f).normalized;
            var useLeftFoot = SelectLeftFoot(ball.Position);
            KickDelivery(ball, useLeftFoot, direction, Mathf.Lerp(19f, 22f, physicalStat), 0.22f);
            
            kickLock = 0.42f;
            return true;
        }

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
            var footErrorFactor = useLeftFoot == prefersLeftFoot ? 1f : 1.25f;
            var pressureDistance = NearestOpponentDistance(transform.position);
            // Nearby defenders add a small directional error while passing skill still shapes the base accuracy.
            var pressureError = Mathf.Lerp(0.025f, 0f, Mathf.InverseLerp(1.25f, 5f, pressureDistance));
            var skillError = (1f - passingStat) * (throughBall ? 0.045f : lofted ? 0.04f : 0.03f);
            if (playStyles.Has(PlayerPlayStyle.PingedPass))
                skillError *= 0.82f;
            // Fatigue affects touch and execution, with passing skill softening the accuracy loss.
            var fatigueError = (1f - stamina) * Mathf.Lerp(0.025f, 0.012f, passingStat);
            var passError = (skillError + pressureError + fatigueError) * footErrorFactor;
            flat = (flat + transform.right * Random.Range(-passError, passError)).normalized;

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
                KickDelivery(ball, useLeftFoot, flat, speed, lift, curve);
            }
            if (!isThrowIn && IsUserControlled && passFollowArmed)
            {
                passFollowArmed = false;
                BeginPassFollowRun(target.transform.position);
            }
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
            var footErrorFactor = useLeftFoot == prefersLeftFoot ? 1f : 1.25f;
            var pressureDistance = NearestOpponentDistance(transform.position);
            var pressureError = Mathf.Lerp(0.025f, 0f, Mathf.InverseLerp(1.25f, 5f, pressureDistance));
            var skillError = (1f - passingStat) * 0.035f;
            var fatigueError = (1f - stamina) * Mathf.Lerp(0.025f, 0.012f, passingStat);
            var passError = (skillError + pressureError + fatigueError) * footErrorFactor;
            direction = (direction + transform.right * Random.Range(-passError, passError)).normalized;

            // A charged manual dink travels farther while keeping a shallow arc.
            var distance = Mathf.Lerp(throughBall ? 10f : 7f, throughBall ? 32f : 26f, chargedPower);
            var targetPoint = ball.Position + direction * distance;
            KickDelivery(ball, useLeftFoot, direction, speed, throughBall ? 0.24f : 0.21f, 0.08f);
            if (IsUserControlled && passFollowArmed)
            {
                passFollowArmed = false;
                BeginPassFollowRun(targetPoint);
            }
            
            kickLock = 0.26f;
            return true;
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
                // Through balls need a runner ahead; regular passes may use the goalkeeper as a safe outlet.
                if (candidate == null || candidate == this || candidate.TeamDirection != TeamDirection ||
                    (throughBall && candidate.IsGoalkeeper) ||
                    (!allowOffsideTarget && IsOffsidePassTarget(candidate, origin)))
                {
                    continue;
                }

                var offset = candidate.transform.position - origin;
                offset.y = 0f;
                var distance = offset.magnitude;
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
                // Keepers should clear rather than force a risky pass across their own goal.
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


        private static Vector3 InsidePitch(Vector3 point, float margin)
        {
            var width = PitchBoundary.PitchWidth * 0.5f - margin;
            var length = PitchBoundary.PitchLength * 0.5f - margin;
            return new Vector3(Mathf.Clamp(point.x, -width, width), point.y,
                Mathf.Clamp(point.z, -length, length));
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

            var lastDefenderProgress = float.NegativeInfinity;
            var secondLastDefenderProgress = float.NegativeInfinity;
            foreach (var opponent in Registry)
            {
                if (opponent == null || opponent.TeamDirection == TeamDirection)
                    continue;

                var progress = opponent.transform.position.z * TeamDirection;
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

            if (float.IsNegativeInfinity(secondLastDefenderProgress))
                return false;

            var offsideLine = Mathf.Max(ballPosition.z * TeamDirection, secondLastDefenderProgress);
            return candidateProgress > offsideLine + 0.05f;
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

        private bool CanPlayBall(BallController ball)
        {
            if (ball == null)
                return false;
            if (ball.Owner == this)
                return true;
            if (ball.Owner != null || !ball.CanBeControlledBy(this))
                return false;

            var delta = ball.Position - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= kickReach * kickReach;
        }
    }
}
