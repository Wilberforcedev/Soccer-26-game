using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    [RequireComponent(typeof(Rigidbody), typeof(ProceduralHumanoidRig))]
    public sealed partial class FootballMotionAnimator : MonoBehaviour
    {
        private const float ReceptionDuration = 0.32f;
        private const float KickDuration = 0.48f;
        private const float TackleDuration = 0.72f;
        internal const float CelebrationDuration = 2.6f;
        private const float DiveRecovery = 0.55f;
        private const float HeaderDuration = 0.56f;
        private const float OffBalanceDuration = 0.48f;
        private const float ThrowInDuration = 0.54f;

        private Rigidbody body;
        private ProceduralHumanoidRig rig;
        private FootballPlayerController playerController;
        private float locomotionPhase;
        private Quaternion ballGaze = Quaternion.identity;
        private float jockeyWeight;
        private float tackleLateral;
        private bool tackleLeft;
        private float shieldWeight;
        private float shieldSide;
        private float kickTimer;
        private float receptionTimer;
        private Vector3 receptionTarget;
        private float receptionSide;
        private float kneeLift;
        private float cushion;
        private float tackleTimer;
        private float celebrationTimer;
        private float diveTimer;
        private float headerTimer;
        private float headerHeight;
        private float headerYaw;
        private float headerTurn;
        private Vector3 headerAim;
        private float offBalanceTimer;
        private float throwInTimer;
        private Vector3 throwDirection;
        private float offBalanceSide = 1f;
        private float kickIntensity = 1f;
        private Vector3 kickDirection;
        private float kickYaw;
        private float kickLift;
        private float kickCurl;
        private float kickContactHeight;
        private bool backheel;
        private float bootOpening;
        private float diveSide = 1f;
        private float diveHeight;
        private float diveReachTime;
        private float cadence = 1f;
        private float strideScale = 1f;
        private float forwardLean = 1f;
        private int celebrationStyle;
        private Quaternion celebrationFacing;
        private bool kickWithLeftFoot;
        private bool goalkeeper;

        public bool IsCelebrating => celebrationTimer > 0f;
        public bool IsDiving => diveTimer > 0f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            rig = GetComponent<ProceduralHumanoidRig>();
            playerController = GetComponent<FootballPlayerController>();
        }

        public void Configure(bool isGoalkeeper, float styleSeed = 0.5f)
        {
            goalkeeper = isGoalkeeper;
            var seed = Mathf.Repeat(styleSeed, 1f);
            cadence = Mathf.Lerp(0.92f, 1.12f, seed);
            strideScale = Mathf.Lerp(0.92f, 1.12f, 1f - seed * 0.55f);
            forwardLean = Mathf.Lerp(0.82f, 1.16f, seed);
            celebrationStyle = Mathf.FloorToInt(seed * 4f) % 4;
        }

        private void LateUpdate() => UpdatePose(Time.deltaTime);

        private void UpdatePose(float dt)
        {
            if (rig == null)
                rig = GetComponent<ProceduralHumanoidRig>();

            if (body == null)
                body = GetComponent<Rigidbody>();

            if (rig == null || !rig.IsReady || body == null)
                return;

            if (receptionTimer > 0f)
                receptionTimer = playerController != null && playerController.HasBall
                    ? Mathf.Max(0f, receptionTimer - dt) : 0f;
            kickTimer = Mathf.Max(0f, kickTimer - dt);
            tackleTimer = Mathf.Max(0f, tackleTimer - dt);
            celebrationTimer = Mathf.Max(0f, celebrationTimer - dt);
            diveTimer = Mathf.Max(0f, diveTimer - dt);
            headerTimer = Mathf.Max(0f, headerTimer - dt);
            offBalanceTimer = Mathf.Max(0f, offBalanceTimer - dt);
            throwInTimer = Mathf.Max(0f, throwInTimer - dt);

            var horizontalVelocity = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            var speed = horizontalVelocity.magnitude;
            var speed01 = Mathf.Clamp01(speed / 9.5f);
            var localVelocity = transform.InverseTransformDirection(horizontalVelocity);
            var turnLean = Mathf.Clamp(localVelocity.x / Mathf.Max(3.5f, speed), -1f, 1f);
            var frequency = Mathf.Lerp(0.85f, 2.24f, Mathf.Sqrt(speed01)) * cadence;
            var jockey = playerController != null && playerController.IsJockeying && !goalkeeper;
            jockeyWeight = Mathf.MoveTowards(jockeyWeight, jockey ? 1f : 0f, dt * 8f);
            frequency *= 1f + 0.22f * jockeyWeight;
            if (speed01 >= 0.035f)
                locomotionPhase = Mathf.Repeat(locomotionPhase + dt * frequency, 1f);

            var held = BallController.Instance;
            var shielding = held != null && playerController != null && held.Owner == playerController &&
                held.ShieldPressure.HasValue && playerController.IsShielding;
            shieldWeight = Mathf.MoveTowards(shieldWeight, shielding ? 1f : 0f, dt * 7f);
            shieldSide = Mathf.MoveTowards(shieldSide, shielding ? held.ShieldPressure.Value : 0f, dt * 8f);

            ApplyBasePose(speed01);
            // Let action poses take over the head, then reacquire play smoothly.
            var previousGaze = ballGaze;
            ballGaze = Quaternion.identity;

            // Timers can overlap. The first matching branch owns the pose while the other timers keep counting down.
            if (playerController != null && held != null && held.Owner == playerController &&
                MatchManager3D.Instance != null && MatchManager3D.Instance.IsThrowInTaker(playerController))
                ApplyThrowIn(true);
            else if (celebrationTimer > 0f)
                ApplyCelebration();
            else if (diveTimer > 0f)
                ApplyGoalkeeperDive();
            else if (throwInTimer > 0f)
            {
                ApplyLocomotion(speed01, turnLean, localVelocity.z, false);
                AnimateFeet(localVelocity, speed, frequency);
                ApplyThrowIn(false);
            }
            else if (tackleTimer > 0f)
                ApplyTackle();
            else if (headerTimer > 0f)
                ApplyHeader(HeaderDuration - headerTimer);
            else if (TryAnticipateHeader(out var timeToContact))
                ApplyHeader(-timeToContact);
            else if (offBalanceTimer > 0f)
                ApplyOffBalance();
            else
            {
                ApplyLocomotion(speed01, turnLean, localVelocity.z, playerController != null && playerController.HasBall);
                AnimateFeet(localVelocity, speed, frequency);
                if (kickTimer > 0f)
                    ApplyKick();
                else if (held != null && (playerController == null || held.Owner != playerController)
                    && receptionTimer <= 0f && shieldWeight <= 0f)
                    TrackPlay(held, previousGaze, speed01, dt);
            }

            if (held != null && held.IsHeldByKeeper && held.Owner == playerController)
            {
                PositionArm(rig.LeftUpperArm, rig.LeftLowerArm, -1f);
                PositionArm(rig.RightUpperArm, rig.RightLowerArm, 1f);
                // Once the drop starts, the physics step moves the ball and the hands follow the drop.
                if (held.KeeperDropProgress > 0f)
                    ApplyKeeperDrop(held.KeeperDropProgress);
                else
                    held.FollowGloves((rig.LeftHand.position + rig.RightHand.position) * 0.5f);
            }
        }

        private void PositionArm(Transform upper, Transform lower, float side,
            float upperPitch = -40f, float lowerPitch = -109f, float palmOffset = 0.165f)
        {
            // Keep a fixed glove spacing even on broad shoulders and shorter arms.
            var elbowX = side * 0.23f;
            var upperRoll = Mathf.Asin((elbowX - upper.localPosition.x) / -lower.localPosition.y);
            var lowerRoll = Mathf.Asin((side * palmOffset - elbowX) / (0.28f * rig.HeightScale));
            upper.localRotation = Quaternion.Euler(upperPitch, 0f, upperRoll * Mathf.Rad2Deg);
            lower.rotation = rig.Chest.rotation * Quaternion.Euler(lowerPitch, 0f, lowerRoll * Mathf.Rad2Deg);
        }

        private void ApplyOffBalance()
        {
            var progress = 1f - offBalanceTimer / OffBalanceDuration;
            var sway = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            rig.VisualRoot.localRotation = Quaternion.Euler(-5f * sway, 0f, -offBalanceSide * 11f * sway);
            rig.Hips.localRotation = Quaternion.Euler(2f * sway, 0f, offBalanceSide * 8f * sway);
            rig.Spine.localRotation = Quaternion.Euler(-7f * sway, 0f, -offBalanceSide * 6f * sway);
            rig.LeftUpperArm.localRotation = Quaternion.Euler(-8f * sway, 0f, -18f * sway);
            rig.RightUpperArm.localRotation = Quaternion.Euler(-8f * sway, 0f, 18f * sway);
            rig.LeftUpperLeg.localRotation = Quaternion.Euler(12f * sway, 0f, -4f * sway);
            rig.RightUpperLeg.localRotation = Quaternion.Euler(-7f * sway, 0f, 4f * sway);
        }

        private void ApplyTackle()
        {
            var t = 1f - tackleTimer / TackleDuration;
            var extension = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            rig.VisualRoot.localPosition = new Vector3(0f, -0.24f * extension, 0.15f * extension);
            var side = tackleLeft ? -1f : 1f;
            rig.Chest.localRotation = Quaternion.Euler(28f * extension, 32f * tackleLateral * extension, 0f);
            var reach = new Vector3(tackleLateral, 0f, Mathf.Sqrt(1f - tackleLateral * tackleLateral));
            var boot = new Vector3(side * 0.13f, 0.07f + 0.055f * extension, 0f) + reach * (0.71f * extension);
            var plant = new Vector3(-side * 0.13f, 0.07f, -0.12f * extension);
            PlaceFoot(rig.RightUpperLeg, rig.RightLowerLeg, rig.RightFoot, (tackleLeft ? plant : boot) * rig.HeightScale);
            PlaceFoot(rig.LeftUpperLeg, rig.LeftLowerLeg, rig.LeftFoot, (tackleLeft ? boot : plant) * rig.HeightScale);
            rig.LeftUpperArm.localRotation = Quaternion.Euler((tackleLeft ? 22f : -18f) * extension, 0f, -42f * extension);
            rig.RightUpperArm.localRotation = Quaternion.Euler((tackleLeft ? -18f : 22f) * extension, 0f, 42f * extension);
        }

        private void ApplyCelebration()
        {
            var elapsed = CelebrationDuration - celebrationTimer;
            var arrive = Mathf.SmoothStep(0f, 1f, elapsed / 0.4f);
            var pulse = Mathf.Sin(elapsed * 6.5f);
            var height = rig.HeightScale;
            var turn = Quaternion.Slerp(Quaternion.identity, celebrationFacing, arrive);
            rig.VisualRoot.localRotation = turn;
            rig.VisualRoot.localPosition = Vector3.zero;
            rig.Chest.localRotation = Quaternion.Euler(-8f * arrive, 0f, 0f);
            switch (celebrationStyle)
            {
                case 0: // arms wide
                    var spread = (82f + 8f * pulse) * arrive;
                    rig.LeftUpperArm.localRotation = Quaternion.Euler(0f, 0f, -spread);
                    rig.RightUpperArm.localRotation = Quaternion.Euler(0f, 0f, spread);
                    rig.Chest.localRotation *= Quaternion.Euler(0f, 12f * pulse * arrive, 0f);
                    break;
                case 1: // double fist pump
                    var pump = (-46f - 32f * pulse) * arrive;
                    rig.LeftUpperArm.localRotation = Quaternion.Euler(pump, 0f, -36f * arrive);
                    rig.RightUpperArm.localRotation = Quaternion.Euler(pump, 0f, 36f * arrive);
                    rig.LeftLowerArm.localRotation = rig.RightLowerArm.localRotation =
                        Quaternion.Euler((-93f + 12f * pulse) * arrive, 0f, 0f);
                    break;
                case 2: // point upward
                    rig.RightUpperArm.localRotation = Quaternion.Euler(-153f * arrive, 0f, 8f * arrive);
                    rig.RightLowerArm.localRotation = Quaternion.Euler(-18f * arrive, 0f, 0f);
                    rig.LeftUpperArm.localRotation = Quaternion.Euler(5f * arrive, 0f, -38f * arrive);
                    rig.Head.localRotation = Quaternion.Euler(-23f * arrive, 10f * arrive, 0f);
                    break;
                default:
                    // Lower onto both shins, then coast to a stop under constant friction.
                    var drop = Mathf.SmoothStep(0f, 1f, (elapsed - 0.22f) / 0.38f);
                    var t = Mathf.Clamp01((elapsed - 0.4f) / 1.45f);
                    var slide = 1.8f * t * (2f - t);
                    var thigh = -20f * drop;
                    var shin = 90f * drop;
                    var ankle = Mathf.Lerp(0.07f, 0.09f, drop);
                    var hip = ankle + 0.4f * Mathf.Cos(thigh * Mathf.Deg2Rad) + 0.35f * Mathf.Cos(shin * Mathf.Deg2Rad);
                    rig.VisualRoot.localPosition = turn * Vector3.forward * slide + Vector3.up * ((hip - 0.82f) * height);
                    rig.LeftUpperLeg.localRotation = rig.RightUpperLeg.localRotation = Quaternion.Euler(thigh, 0f, 0f);
                    rig.LeftLowerLeg.localRotation = rig.RightLowerLeg.localRotation = Quaternion.Euler(shin - thigh, 0f, 0f);
                    rig.LeftFoot.localRotation = rig.RightFoot.localRotation = Quaternion.Euler(-shin, 0f, 0f);
                    rig.Chest.localRotation = Quaternion.Euler(-18f * drop, 0f, 0f);
                    rig.LeftUpperArm.localRotation = Quaternion.Euler(0f, 0f, -78f * arrive);
                    rig.RightUpperArm.localRotation = Quaternion.Euler(0f, 0f, 78f * arrive);
                    break;
            }
        }

        public void TriggerOffBalance(float duration, float side)
        {
            offBalanceTimer = Mathf.Max(offBalanceTimer, Mathf.Clamp(duration, 0.12f, OffBalanceDuration));
            offBalanceSide = side == 0f ? 1f : Mathf.Sign(side);
        }

        public void TriggerTackle(bool leftFoot = false, float lateral = 0f)
        {
            if (goalkeeper)
                return;
            tackleLeft = leftFoot;
            tackleLateral = Mathf.Clamp(lateral, -0.9f, 0.9f);
            tackleTimer = TackleDuration;
        }

        public void TriggerCelebration(int style = -1)
        {
            if (style >= 0)
                celebrationStyle = style % 4;
            var inward = Vector3.ProjectOnPlane(-transform.position, Vector3.up);
            celebrationFacing = inward.sqrMagnitude > 1f
                ? Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(inward)
                : Quaternion.identity;
            celebrationTimer = CelebrationDuration;
        }
    }
}
