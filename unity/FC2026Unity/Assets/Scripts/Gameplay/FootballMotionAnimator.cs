using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    [RequireComponent(typeof(Rigidbody), typeof(ProceduralHumanoidRig))]
    public sealed class FootballMotionAnimator : MonoBehaviour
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
                if (held.KeeperDropProgress > 0f)
                    ApplyKeeperDrop(held.KeeperDropProgress);
                else
                    held.FollowGloves((rig.LeftHand.position + rig.RightHand.position) * 0.5f);
            }
        }

        private void ApplyKeeperDrop(float t)
        {
            var open = Mathf.SmoothStep(0f, 1f, t / 0.48f);
            var left = playerController.PrefersLeftFoot;
            var side = left ? -1f : 1f;
            rig.LeftUpperArm.localRotation = Quaternion.Slerp(rig.LeftUpperArm.localRotation,
                Quaternion.Euler(-8f, 0f, -28f), open);
            rig.RightUpperArm.localRotation = Quaternion.Slerp(rig.RightUpperArm.localRotation,
                Quaternion.Euler(-8f, 0f, 28f), open);
            var relaxed = Quaternion.Euler(-18f, 0f, 0f);
            rig.LeftLowerArm.localRotation = Quaternion.Slerp(rig.LeftLowerArm.localRotation, relaxed, open);
            rig.RightLowerArm.localRotation = Quaternion.Slerp(rig.RightLowerArm.localRotation, relaxed, open);
            rig.Spine.localRotation = Quaternion.Euler(8f * open, -side * 10f * open, 0f);
            rig.Head.localRotation = Quaternion.Euler(20f * open, 0f, 0f);

            // Draw the striking boot back, then meet the dropping ball at the
            // same point where AnimateFeet starts its kick follow-through.
            var pull = Mathf.SmoothStep(0f, 1f, t / 0.65f);
            var swing = Mathf.SmoothStep(0f, 1f, (t - 0.65f) / 0.35f);
            var boot = Vector3.Lerp(new Vector3(side * 0.13f, 0.07f, 0f),
                new Vector3(side * 0.15f, 0.28f, -0.42f), pull);
            boot = Vector3.Lerp(boot, new Vector3(side * 0.075f, 0.19f, 0.41f), swing) * rig.HeightScale;
            var plant = new Vector3(-side * 0.16f, 0.07f, 0.01f) * rig.HeightScale;
            PlaceFoot(rig.LeftUpperLeg, rig.LeftLowerLeg, rig.LeftFoot, left ? boot : plant, left ? 12f * swing : 0f);
            PlaceFoot(rig.RightUpperLeg, rig.RightLowerLeg, rig.RightFoot, left ? plant : boot, left ? 0f : 12f * swing);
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

        private void ApplyBasePose(float speed01)
        {
            var breath = Mathf.Sin(Time.time * 2.1f) * 0.008f;
            var bob = speed01 > 0.035f ? 0f : breath;

            rig.VisualRoot.localPosition = new Vector3(0f, bob, 0f);
            rig.VisualRoot.localRotation = Quaternion.identity;
            rig.Hips.localRotation = Quaternion.identity;
            rig.Spine.localRotation = Quaternion.identity;
            rig.Chest.localRotation = Quaternion.identity;
            rig.Head.localRotation = Quaternion.identity;
            rig.LeftUpperArm.localRotation = Quaternion.identity;
            rig.LeftLowerArm.localRotation = Quaternion.identity;
            rig.RightUpperArm.localRotation = Quaternion.identity;
            rig.RightLowerArm.localRotation = Quaternion.identity;
            rig.LeftUpperLeg.localRotation = Quaternion.identity;
            rig.LeftLowerLeg.localRotation = Quaternion.identity;
            rig.RightUpperLeg.localRotation = Quaternion.identity;
            rig.RightLowerLeg.localRotation = Quaternion.identity;
            rig.LeftFoot.localRotation = Quaternion.identity;
            rig.RightFoot.localRotation = Quaternion.identity;
        }

        private void ApplyLocomotion(float speed01, float lateralLean, float forwardSpeed, bool carryingBall)
        {
            if (speed01 < 0.035f)
            {
                // Subtle weight shifts while waiting for play.
                var idleSway = Mathf.Sin(Time.time * 1.35f + locomotionPhase) * 1.6f;
                rig.Hips.localRotation = Quaternion.Euler(0f, idleSway * 0.35f, idleSway);
                rig.Chest.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.6f) * 1.4f, 0f, -idleSway * 0.3f);
                rig.LeftUpperArm.localRotation = Quaternion.Euler(4f, 0f, -8f);
                rig.RightUpperArm.localRotation = Quaternion.Euler(4f, 0f, 8f);
                rig.LeftLowerArm.localRotation = rig.RightLowerArm.localRotation = Quaternion.Euler(-16f, 0f, 0f);
                return;
            }

            var cycle = Mathf.Cos(locomotionPhase * 2f * Mathf.PI);

            var sprint = Mathf.InverseLerp(0.45f, 1f, speed01);
            var arm = Mathf.Lerp(12f, 38f, speed01) * (carryingBall ? 0.78f : 1f);
            var turnAngle = lateralLean * Mathf.Lerp(3f, 13f, speed01);
            var armSpread = carryingBall ? 12f : 5f;

            rig.VisualRoot.localRotation = Quaternion.Euler(sprint * 2.5f, 0f, -turnAngle * 0.32f);
            // Arm bones point down. Negative roll opens the left arm away from
            // the ribs. Flex the leading elbow and let the trailing arm extend.
            float drive = cycle * Mathf.Clamp(forwardSpeed / 2f, -1f, 1f);
            float bend = Mathf.Lerp(18f, 74f, speed01);
            float flex = drive * Mathf.Lerp(5f, 16f, speed01);
            rig.LeftUpperArm.localRotation = Quaternion.Euler(drive * arm, 0f, -armSpread);
            rig.RightUpperArm.localRotation = Quaternion.Euler(-drive * arm, 0f, armSpread);
            rig.LeftLowerArm.localRotation = Quaternion.Euler(-bend + flex, 0f, 0f);
            rig.RightLowerArm.localRotation = Quaternion.Euler(-bend - flex, 0f, 0f);

            rig.Hips.localRotation = Quaternion.Euler(0f, cycle * 4.5f * speed01, -turnAngle * 0.24f);
            rig.Chest.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 11f, speed01) * forwardLean, -cycle * 4f,
                -turnAngle * (carryingBall ? 0.9f : 0.72f));
            rig.Head.localRotation = Quaternion.Euler(Mathf.Lerp(1f, 5f, speed01), cycle * 1.5f, -turnAngle * 0.28f);
        }

        private void TrackPlay(BallController ball, Quaternion previous, float speed, float dt)
        {
            // Predict only a short distance to avoid looking past a close pass.
            var offset = ball.Position - rig.Head.position;
            float distance = offset.magnitude;
            if (ball.Owner == null)
                offset += Vector3.ClampMagnitude(ball.Velocity * .07f, distance * .22f);
            var local = rig.Head.parent.InverseTransformDirection(offset);
            float flat = new Vector2(local.x, local.z).magnitude;
            // Ease to neutral directly behind the runner instead of snapping
            // between left and right when the ball crosses the rear axis.
            float visibility = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(-.85f, -.18f, local.z / Mathf.Max(.1f, flat)));
            bool receiving = playerController != null && ball.IntendedReceiver == playerController;
            float attention = receiving ? 1f : Mathf.Lerp(1f, .45f, speed);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(local.y, Mathf.Max(.1f, flat)) * Mathf.Rad2Deg;
            var target = Quaternion.Euler(Mathf.Clamp(pitch, -36f, 23f) * attention,
                Mathf.Clamp(yaw, -54f, 54f) * attention, 0f);
            target = Quaternion.Slerp(Quaternion.identity, target, visibility);
            ballGaze = Quaternion.RotateTowards(previous, target, (receiving ? 300f : 210f) * dt);
            rig.Head.localRotation = Quaternion.Slerp(rig.Head.localRotation, ballGaze, .92f);
        }

        private bool TryAnticipateHeader(out float timeToContact)
        {
            timeToContact = 0f;
            var ball = BallController.Instance;
            if (playerController == null || ball == null || ball.IntendedReceiver != playerController ||
                !ball.HasPendingShot || !MatchManager3D.IsLive)
                return false;

            var offset = ball.Position - transform.position;
            var relative = ball.Velocity - body.linearVelocity;
            var flat = new Vector2(offset.x, offset.z);
            var velocity = new Vector2(relative.x, relative.z);
            if (velocity.sqrMagnitude < 1f)
                return false;

            var closest = -Vector2.Dot(flat, velocity) / velocity.sqrMagnitude;
            if (closest <= 0f)
                return false;

            var miss = (flat + velocity * closest).sqrMagnitude;
            const float reach = FootballPlayerController.HeaderReach;
            if (miss > reach * reach)
                return false;

            timeToContact = Mathf.Max(0f, closest - Mathf.Sqrt((reach * reach - miss) / velocity.sqrMagnitude));
            if (timeToContact >= 0.32f)
                return false;
            headerHeight = offset.y + relative.y * timeToContact + 0.5f * Physics.gravity.y * timeToContact * timeToContact;
            if (headerHeight < FootballPlayerController.HeaderContactMinHeight ||
                headerHeight > FootballPlayerController.HeaderContactMaxHeight)
                return false;

            var approach = offset + relative * timeToContact;
            var goal = Vector3.forward * (playerController.TeamDirection * PitchBoundary.PitchLength * 0.5f);
            AimHeader(approach, goal - transform.position);
            return true;
        }

        private void AimHeader(Vector3 approach, Vector3 aim)
        {
            aim.y = approach.y = 0f;
            headerAim = aim.sqrMagnitude > 0.001f ? aim.normalized : transform.forward;
            headerYaw = Vector3.SignedAngle(transform.forward, headerAim, Vector3.up);
            // A central contact has no reliable incoming side. Fade the turn
            // out as the ball passes directly above the player's head.
            headerTurn = Mathf.Clamp(Vector3.SignedAngle(headerAim, approach, Vector3.up), -95f, 95f)
                * Mathf.InverseLerp(0.04f, 0.4f, approach.magnitude);
        }

        private void ApplyHeader(float elapsed)
        {
            // Negative time is the approach. The ball is released at the apex.
            var height = rig.HeightScale;
            var rise = Mathf.Clamp(headerHeight - 1.84f * height, 0f, 0.57f);
            var gravity = Mathf.Max(1f, -Physics.gravity.y);
            var landing = Mathf.Sqrt(2f * rise / gravity);
            var airborne = Mathf.Max(0f, rise - 0.5f * gravity * elapsed * elapsed);
            var settle = Mathf.Clamp01((elapsed - landing) / 0.2f);
            var compression = Mathf.Sin(settle * Mathf.PI) * rise * 0.18f;
            var contact = elapsed <= 0f
                ? Mathf.SmoothStep(0f, 1f, 1f + elapsed / 0.32f)
                : Mathf.SmoothStep(0f, 1f, headerTimer / HeaderDuration);
            var stoop = Mathf.Clamp01((1.75f * height - headerHeight) / 0.5f) * contact;
            rig.VisualRoot.localPosition = Vector3.up * (airborne - compression - 0.24f * stoop * height);
            // Watch the cross, meet it partway through the turn, then nod
            // along the actual shot direction before relaxing into the landing.
            var angle = Vector3.SignedAngle(transform.forward, headerAim, Vector3.up);
            headerYaw += Mathf.DeltaAngle(headerYaw, angle);
            var turn = headerTurn * (1f - Mathf.SmoothStep(0f, 1f, (elapsed + 0.13f) / 0.24f));
            var facingWeight = elapsed < 0f ? contact
                : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - 0.12f) / (HeaderDuration - 0.12f));
            var yaw = headerYaw * facingWeight;
            var twist = turn * contact;
            var nod = Mathf.SmoothStep(0f, 1f, (elapsed + 0.10f) / 0.20f) * contact;
            rig.VisualRoot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rig.Spine.localRotation = Quaternion.Euler(12f * contact + 24f * stoop, twist * 0.45f, 0f);
            rig.Chest.localRotation = Quaternion.Euler(8f * contact + 14f * stoop, twist * 0.3f, 0f);
            rig.Head.localRotation = Quaternion.Euler(-6f * contact + 30f * nod - 16f * stoop, twist * 0.25f, 0f);
            rig.LeftUpperArm.localRotation = Quaternion.Euler(18f * contact + twist * 0.25f, 0f, -40f * contact);
            rig.RightUpperArm.localRotation = Quaternion.Euler(18f * contact - twist * 0.25f, 0f, 40f * contact);
            var ankle = 0.07f * height + airborne;
            var pivot = rig.VisualRoot.localRotation;
            PlaceFoot(rig.LeftUpperLeg, rig.LeftLowerLeg, rig.LeftFoot,
                pivot * new Vector3(-0.13f * rig.WidthScale, ankle + 0.16f * airborne, 0.15f * airborne), 0f, yaw);
            PlaceFoot(rig.RightUpperLeg, rig.RightLowerLeg, rig.RightFoot,
                pivot * new Vector3(0.13f * rig.WidthScale, ankle + 0.08f * airborne, -0.2f * airborne), 0f, yaw);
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

        internal void TriggerReception(Vector3 contact, Vector3 relativeVelocity)
        {
            receptionTimer = 0f;
            if (relativeVelocity.sqrMagnitude < 1f || rig == null || !rig.IsReady)
                return;

            var local = transform.InverseTransformPoint(contact) / rig.HeightScale;
            var approach = transform.InverseTransformDirection(-relativeVelocity);
            // Use the passing lane for a central ball, then the preferred foot for a straight pass.
            receptionSide = Mathf.Abs(local.x) > 0.09f ? Mathf.Sign(local.x)
                : Mathf.Abs(approach.x) > 0.6f ? Mathf.Sign(approach.x)
                : playerController.PrefersLeftFoot ? -1f : 1f;
            kneeLift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.43f, 0.98f, local.y));
            cushion = Mathf.Lerp(0.055f, 0.19f, Mathf.InverseLerp(2f, 16f, relativeVelocity.magnitude));
            var width = Mathf.Clamp(Mathf.Abs(local.x), 0.14f, 0.36f);
            var reach = Mathf.Clamp(local.z - 0.12f, 0.17f, 0.39f);
            // Fold the shin under a raised thigh for bouncing passes.
            receptionTarget = new Vector3(receptionSide * width,
                Mathf.Clamp(local.y - 0.04f, 0.115f, 0.54f), Mathf.Lerp(reach, 0.27f, kneeLift));
            receptionTimer = ReceptionDuration;
        }

        private void ApplyReception(ref Vector3 left, ref Vector3 right, ref float leftPitch, ref float rightPitch)
        {
            var t = 1f - receptionTimer / ReceptionDuration;
            var weight = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.82f);
            var give = Mathf.SmoothStep(0f, 1f, t / 0.63f);
            var target = receptionTarget - Vector3.forward * (cushion * give);
            target.y -= 0.06f * kneeLift * give;
            target *= rig.HeightScale;
            var pitch = Mathf.Lerp(-12f, 28f, kneeLift);
            if (receptionSide < 0f)
            {
                left = Vector3.Lerp(left, target, weight);
                leftPitch = Mathf.Lerp(leftPitch, pitch, weight);
            }
            else
            {
                right = Vector3.Lerp(right, target, weight);
                rightPitch = Mathf.Lerp(rightPitch, pitch, weight);
            }

            var spread = (18f + 16f * kneeLift) * weight;
            rig.LeftUpperArm.localRotation *= Quaternion.Euler(0f, 0f, -spread);
            rig.RightUpperArm.localRotation *= Quaternion.Euler(0f, 0f, spread);
            rig.Chest.localRotation *= Quaternion.Euler(-8f * kneeLift * weight,
                receptionSide * 14f * weight, receptionSide * 7f * weight);
            rig.Head.localRotation *= Quaternion.Euler(18f * weight, 0f, 0f);
        }

        private void ApplyShield(float weight)
        {
            // Brace the shoulder facing the marker. Keep the head over the ball
            // and the arms bent as pressure crosses from one side to the other.
            rig.Spine.localRotation *= Quaternion.Euler(10f * weight, 0f, -shieldSide * 9f * weight);
            rig.Chest.localRotation *= Quaternion.Euler(0f, shieldSide * 24f * weight, 0f);
            rig.Head.localRotation *= Quaternion.Euler(12f * weight, -shieldSide * 32f * weight, 0f);
            rig.LeftUpperArm.localRotation = Quaternion.Slerp(rig.LeftUpperArm.localRotation,
                Quaternion.Euler(4f - 16f * shieldSide, 0f, -40f - 21f * shieldSide), weight);
            rig.RightUpperArm.localRotation = Quaternion.Slerp(rig.RightUpperArm.localRotation,
                Quaternion.Euler(4f + 16f * shieldSide, 0f, 40f - 21f * shieldSide), weight);
            var bend = Quaternion.Euler(-48f, 0f, 0f);
            rig.LeftLowerArm.localRotation = Quaternion.Slerp(rig.LeftLowerArm.localRotation, bend, weight);
            rig.RightLowerArm.localRotation = Quaternion.Slerp(rig.RightLowerArm.localRotation, bend, weight);
        }

        private void ApplyJockey(float weight, float lateral)
        {
            // Stay square while sidestepping, with bent elbows and a slight
            // lean in the direction of travel rather than a running arm swing.
            rig.Chest.localRotation = Quaternion.Slerp(rig.Chest.localRotation,
                Quaternion.Euler(13f, 0f, -6f * lateral), weight);
            rig.Head.localRotation = Quaternion.Slerp(rig.Head.localRotation,
                Quaternion.Euler(-6f, 0f, 4f * lateral), weight);
            rig.LeftUpperArm.localRotation = Quaternion.Slerp(rig.LeftUpperArm.localRotation,
                Quaternion.Euler(12f, 0f, -34f - 8f * lateral), weight);
            rig.RightUpperArm.localRotation = Quaternion.Slerp(rig.RightUpperArm.localRotation,
                Quaternion.Euler(12f, 0f, 34f - 8f * lateral), weight);
            var bend = Quaternion.Euler(-54f, 0f, 0f);
            rig.LeftLowerArm.localRotation = Quaternion.Slerp(rig.LeftLowerArm.localRotation, bend, weight);
            rig.RightLowerArm.localRotation = Quaternion.Slerp(rig.RightLowerArm.localRotation, bend, weight);
        }

        private void AnimateFeet(Vector3 velocity, float speed, float frequency)
        {
            var brace = kickTimer > 0f ? 0f : shieldWeight * (1f - receptionTimer / ReceptionDuration);
            if (brace > 0f)
                ApplyShield(brace);
            var height = rig.HeightScale;
            var moving = Mathf.InverseLerp(0.33f, 1.8f, speed);
            var direction = speed > 0.33f ? velocity / speed : Vector3.zero;
            var shuffle = Mathf.Abs(direction.x);
            var guard = kickTimer > 0f || receptionTimer > 0f ? 0f : jockeyWeight * (1f - brace);
            if (guard > 0f)
                ApplyJockey(guard, direction.x * moving);
            var travel = Mathf.Lerp(0.46f, 0.28f, shuffle) * height * strideScale;
            travel *= 1f - 0.24f * guard;
            // During stance the boot moves back at pitch speed. Faster runs
            // shorten ground contact instead of stretching the bones.
            var stance = Mathf.Min(0.56f, travel * frequency / Mathf.Max(speed, 0.33f));
            var step = direction * (speed * stance / frequency) * moving;
            var lift = Mathf.Lerp(0.08f, 0.31f, Mathf.Clamp01(speed / 9.5f)) * moving * height;
            lift *= 1f - 0.52f * guard;
            var bounce = Mathf.Cos((locomotionPhase - stance * 0.5f) * 4f * Mathf.PI);
            var crouch = (0.068f + 0.018f * bounce + shuffle * 0.025f) * moving;
            rig.VisualRoot.localPosition -= Vector3.up * height * (0.015f + crouch + brace * 0.078f + guard * 0.085f);
            var width = Mathf.Max(0.13f * rig.WidthScale + shuffle * moving * 0.07f,
                0.5f * (Mathf.Abs(step.x) + 0.145f * height));
            width += height * (0.095f * brace + 0.09f * guard);
            var left = StepTarget(locomotionPhase, stance, step, lift, -width, out var leftPitch);
            var right = StepTarget(Mathf.Repeat(locomotionPhase + 0.5f, 1f), stance, step, lift, width, out var rightPitch);

            // Stagger the stance so the far boot stays forward without
            // overriding the running stride or the leg-length constraints.
            var stagger = shieldSide * brace * height * Mathf.Lerp(0.16f, 0.06f, moving);
            left.z += stagger;
            right.z -= stagger;

            var yaw = 0f;
            var opening = 0f;
            if (kickTimer > 0f)
            {
                // Physics releases on input. Begin at contact and follow through
                // without making the player wait for a second wind-up.
                var t = 1f - kickTimer / KickDuration;
                var follow = Mathf.SmoothStep(0f, 1f, t / 0.31f);
                var blend = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.31f) / 0.69f);
                var side = kickWithLeftFoot ? -1f : 1f;
                if (kickDirection.sqrMagnitude > 0f)
                {
                    // Keep the swing on the launch line even if the player
                    // steers away. Unwrap yaw across the +/-180 degree seam.
                    var angle = Vector3.SignedAngle(transform.forward, kickDirection, Vector3.up);
                    kickYaw += Mathf.DeltaAngle(kickYaw, angle);
                    yaw = kickYaw * blend;
                    rig.VisualRoot.localRotation = Quaternion.Euler(0f, yaw, 0f) * rig.VisualRoot.localRotation;
                }
                var turn = Quaternion.Euler(0f, yaw, 0f);
                var rise = 0.33f + kickLift * 0.13f;
                var extension = 0.21f - kickLift * 0.09f;
                var strike = turn * new Vector3(side * 0.075f + kickCurl * follow * 0.13f,
                    0.19f + kickContactHeight * (1f - follow) + follow * rise * kickIntensity,
                    0.41f + follow * extension * kickIntensity) * height;
                if (backheel)
                {
                    // The heel travels through the ball while the support leg stays planted.
                    strike = turn * new Vector3(side * 0.14f, 0.15f + 0.14f * follow,
                        Mathf.Lerp(0.34f, -0.33f, follow)) * height;
                }
                opening = side * bootOpening * blend;
                var plant = turn * new Vector3(-side * 0.16f, 0.07f, 0.01f) * height;
                var pitch = 12f - kickLift * 24f;
                leftPitch = Mathf.Lerp(leftPitch, kickWithLeftFoot ? pitch : 0f, blend);
                rightPitch = Mathf.Lerp(rightPitch, kickWithLeftFoot ? 0f : pitch, blend);
                left = Vector3.Lerp(left, kickWithLeftFoot ? strike : plant, blend);
                right = Vector3.Lerp(right, kickWithLeftFoot ? plant : strike, blend);
            }
            else if (receptionTimer > 0f)
                ApplyReception(ref left, ref right, ref leftPitch, ref rightPitch);

            PlaceFoot(rig.LeftUpperLeg, rig.LeftLowerLeg, rig.LeftFoot, left, leftPitch, yaw, kickWithLeftFoot ? opening : 0f);
            PlaceFoot(rig.RightUpperLeg, rig.RightLowerLeg, rig.RightFoot, right, rightPitch, yaw, kickWithLeftFoot ? 0f : opening);
        }

        private Vector3 StepTarget(float phase, float stance, Vector3 step, float lift, float x, out float pitch)
        {
            var swing = Mathf.Clamp01((phase - stance) / (1f - stance));
            var offset = phase < stance ? 0.5f - phase / stance : Mathf.SmoothStep(-0.5f, 0.5f, swing);
            var clearance = Mathf.Sin(swing * Mathf.PI);
            var rise = lift * clearance * clearance;
            // Point the toe down on push-off and lift it before landing.
            pitch = Mathf.Lerp(135f, -90f, swing) * rise / rig.HeightScale;
            return new Vector3(x, 0.07f * rig.HeightScale + rise, 0f) + step * offset;
        }

        private void PlaceFoot(Transform thigh, Transform shin, Transform foot, Vector3 target,
            float pitch = 0f, float yaw = 0f, float opening = 0f)
        {
            var delta = transform.TransformPoint(target) - thigh.position;
            var upper = -shin.localPosition.y;
            var lower = -foot.localPosition.y;
            var axis = delta.normalized;
            var reach = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
            // Solve the knee in the forward bending plane, preserving both bone lengths.
            var along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
            var bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            var facing = yaw == 0f ? transform.rotation : transform.rotation * Quaternion.Euler(0f, yaw, 0f);
            var knee = axis * along + Vector3.ProjectOnPlane(facing * Vector3.forward, axis).normalized * bend;
            thigh.rotation = Quaternion.FromToRotation(Vector3.down, knee) * facing;
            shin.rotation = Quaternion.FromToRotation(Vector3.down, axis * reach - knee) * facing;
            foot.rotation = facing * Quaternion.Euler(pitch, opening, 0f);
        }

        private void ApplyKick()
        {
            var side = kickWithLeftFoot ? -1f : 1f;
            var weight = Mathf.SmoothStep(0f, 1f, kickTimer / KickDuration);
            rig.Chest.localRotation = Quaternion.Slerp(rig.Chest.localRotation,
                Quaternion.Euler(12f * kickIntensity - kickLift * 17f, side * 16f + kickCurl * 14f, -side * 7f), weight);
            rig.LeftUpperArm.localRotation = Quaternion.Slerp(rig.LeftUpperArm.localRotation,
                Quaternion.Euler(-side * 22f, 0f, -24f), weight);
            rig.RightUpperArm.localRotation = Quaternion.Slerp(rig.RightUpperArm.localRotation,
                Quaternion.Euler(side * 22f, 0f, 24f), weight);
        }

        // Sample the same pose for the physics origin and the visible hands.
        internal Vector3 ThrowInOrigin(Vector3 direction)
        {
            var ready = direction.sqrMagnitude < 0.001f;
            if (ready)
                throwInTimer = 0f;
            else
            {
                TriggerThrowIn();
                throwDirection = direction.normalized;
            }
            ApplyBasePose(0f);
            ApplyThrowIn(ready);
            return (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
        }

        private void ApplyThrowIn(bool ready)
        {
            var progress = ready ? 0f : 1f - throwInTimer / ThrowInDuration;
            var sweep = Mathf.SmoothStep(0f, 1f, progress / 0.45f);
            var weight = 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.45f) / 0.55f);
            var yaw = ready ? 0f : Mathf.Clamp(Vector3.SignedAngle(transform.forward,
                throwDirection, Vector3.up), -88f, 88f);
            rig.VisualRoot.localPosition = Vector3.Lerp(rig.VisualRoot.localPosition, Vector3.zero, weight);
            rig.VisualRoot.localRotation = Quaternion.Slerp(rig.VisualRoot.localRotation, Quaternion.identity, weight);
            rig.Hips.localRotation = Quaternion.Slerp(rig.Hips.localRotation, Quaternion.identity, weight);
            rig.Spine.localRotation = Quaternion.Slerp(rig.Spine.localRotation,
                Quaternion.Euler(0f, yaw * 0.45f, 0f), weight);
            rig.Chest.localRotation = Quaternion.Slerp(rig.Chest.localRotation,
                Quaternion.Euler(14f * sweep, yaw * 0.55f, 0f), weight);
            var upper = ready ? -150f : Mathf.Lerp(-133f, -64f, sweep);
            var lower = ready ? -160f : Mathf.Lerp(-150f, -82f, sweep);
            BlendThrowArm(rig.LeftUpperArm, rig.LeftLowerArm, -1f, upper, lower, weight);
            BlendThrowArm(rig.RightUpperArm, rig.RightLowerArm, 1f, upper, lower, weight);
        }

        private void BlendThrowArm(Transform upper, Transform lower, float side,
            float upperPitch, float lowerPitch, float weight)
        {
            var startUpper = upper.localRotation;
            var startLower = lower.localRotation;
            PositionArm(upper, lower, side, upperPitch, lowerPitch, 0.15f);
            upper.localRotation = Quaternion.Slerp(startUpper, upper.localRotation, weight);
            lower.localRotation = Quaternion.Slerp(startLower, lower.localRotation, weight);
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

        private void ApplyGoalkeeperDive()
        {
            var elapsed = diveReachTime + DiveRecovery - diveTimer;
            var push = Mathf.SmoothStep(0f, 1f, elapsed / diveReachTime);
            var land = Mathf.SmoothStep(0f, 1f, (elapsed - diveReachTime) / 0.22f);
            var recovery = Mathf.SmoothStep(0f, 1f, (elapsed - diveReachTime - 0.24f) / 0.31f);
            var reach = push * (1f - recovery);
            var high = diveHeight * (1f - land);
            var roll = Mathf.Lerp(84f, 43f, high) * reach;
            var tilt = Quaternion.Euler(0f, 0f, -diveSide * roll);
            var height = rig.HeightScale;

            // Rotate about the hips instead of swinging the entire body around the boots.
            var hip = rig.Hips.localPosition;
            var pivot = new Vector3(diveSide * reach * 0.36f,
                Mathf.Lerp(hip.y, (0.46f + 0.84f * high) * height, reach), 0f);
            rig.VisualRoot.localRotation = tilt;
            rig.VisualRoot.localPosition = pivot - tilt * hip;
            rig.Head.localRotation = Quaternion.Euler(6f * reach, 0f, diveSide * 18f * reach);

            // Both gloves face the ball. The lower arm leads on a low save.
            var lead = diveSide > 0f ? rig.RightUpperArm : rig.LeftUpperArm;
            var support = diveSide > 0f ? rig.LeftUpperArm : rig.RightUpperArm;
            var leadAngle = Mathf.Lerp(84f, 133f, high);
            lead.localRotation = Quaternion.AngleAxis(diveSide * (leadAngle * reach + roll), Vector3.forward) *
                                 Quaternion.AngleAxis(-12f * reach, Vector3.right);
            // Bring the other arm forward around the chest as the keeper rolls.
            support.localRotation = Quaternion.Euler(-145f * reach, 0f, -diveSide * 18f * reach);
            rig.LeftLowerArm.localRotation = rig.RightLowerArm.localRotation = Quaternion.Euler(-12f * reach, 0f, 0f);

            var nearLeg = diveSide > 0f ? rig.RightUpperLeg : rig.LeftUpperLeg;
            var farLeg = diveSide > 0f ? rig.LeftUpperLeg : rig.RightUpperLeg;
            nearLeg.localRotation = Quaternion.Euler(-24f * reach, 0f, -diveSide * 6f * reach);
            farLeg.localRotation = Quaternion.Euler(9f * reach, 0f, -diveSide * 12f * reach);
            rig.LeftLowerLeg.localRotation = rig.RightLowerLeg.localRotation = Quaternion.Euler(28f * reach, 0f, 0f);

            // Keep the boots and gloves clear of the grass during takeoff and recovery.
            var floor = Mathf.Min(rig.LeftFoot.position.y, rig.RightFoot.position.y) - 0.07f * height;
            floor = Mathf.Min(floor, Mathf.Min(rig.LeftHand.position.y, rig.RightHand.position.y) - 0.105f);
            if (floor < transform.position.y)
                rig.VisualRoot.position += Vector3.up * (transform.position.y - floor);
        }

        public void TriggerOffBalance(float duration, float side)
        {
            offBalanceTimer = Mathf.Max(offBalanceTimer, Mathf.Clamp(duration, 0.12f, OffBalanceDuration));
            offBalanceSide = side == 0f ? 1f : Mathf.Sign(side);
        }

        public void TriggerPass(bool leftFoot = false)
        {
            TriggerKick(0.62f, leftFoot);
        }

        public void TriggerPass(bool leftFoot, Vector3 direction, float speed, float lift, float curve, float contactHeight)
        {
            TriggerKick(Mathf.Lerp(0.48f, 0.92f, Mathf.InverseLerp(8f, 25f, speed)), leftFoot);
            var ground = lift < 0.08f;
            backheel = !goalkeeper && ground && speed <= 16f && contactHeight <= 0.33f &&
                       Vector3.Dot(transform.forward, direction.normalized) < -0.8f;
            AimKick(backheel ? -direction : direction, curve, contactHeight);
            if (backheel)
                return;

            // Open the inside of the foot for a rolling pass. Use the instep
            // and lift the toe as the delivery gets higher.
            bootOpening = Mathf.Lerp(52f, 4f, Mathf.InverseLerp(0.025f, 0.32f, lift));
            kickLift = ground ? -0.38f : Mathf.InverseLerp(0.1f, 0.43f, lift);
        }

        public void TriggerShot(bool leftFoot = false)
        {
            TriggerKick(1f, leftFoot);
        }

        public void TriggerShot(bool leftFoot, Vector3 direction, float lift, float curve, float charge, float contactHeight)
        {
            TriggerKick(Mathf.Lerp(0.9f, 1.12f, charge), leftFoot);
            AimKick(direction, curve, contactHeight);
            // Map the actual launch parameters onto the driven, normal and chip poses.
            kickLift = Mathf.InverseLerp(0.15f, 0.5f, lift) - Mathf.InverseLerp(0.085f, 0.02f, lift);
        }

        private void AimKick(Vector3 direction, float curve, float contactHeight)
        {
            kickDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            kickYaw = Vector3.SignedAngle(transform.forward, kickDirection, Vector3.up);
            kickCurl = Mathf.Clamp(curve / 9f, -1f, 1f);
            kickContactHeight = Mathf.Clamp(contactHeight / rig.HeightScale - 0.19f, 0f, 0.43f);
        }

        public void TriggerThrowIn()
        {
            kickTimer = 0f;
            headerTimer = 0f;
            receptionTimer = tackleTimer = offBalanceTimer = 0f;
            throwDirection = transform.forward;
            throwInTimer = ThrowInDuration;
        }

        public void TriggerHeader(float contactHeight = 1.8f) =>
            TriggerHeader(contactHeight, Vector3.zero, transform.forward);

        public void TriggerHeader(float contactHeight, Vector3 approach, Vector3 aim)
        {
            AimHeader(approach, aim);
            headerHeight = contactHeight;
            kickTimer = 0f;
            headerTimer = HeaderDuration;
        }

        public void TriggerKick(float intensity = 1f, bool leftFoot = false)
        {
            receptionTimer = 0f;
            backheel = false;
            bootOpening = 0f;
            kickDirection = Vector3.zero;
            kickYaw = kickLift = kickCurl = kickContactHeight = 0f;
            kickIntensity = Mathf.Clamp(intensity, 0.45f, 1.15f);
            kickWithLeftFoot = leftFoot;
            kickTimer = KickDuration;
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

        public void TriggerGoalkeeperDive(float side, float contactHeight = 1f, float timeToContact = 0.3f)
        {
            if (!goalkeeper)
                return;
            diveSide = side == 0f ? 1f : Mathf.Sign(side);
            diveHeight = Mathf.InverseLerp(0.25f, 2.15f, contactHeight);
            diveReachTime = Mathf.Clamp(timeToContact, 0.1f, 0.44f);
            diveTimer = diveReachTime + DiveRecovery;
        }
    }
}
