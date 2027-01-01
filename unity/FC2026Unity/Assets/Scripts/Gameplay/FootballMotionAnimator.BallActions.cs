using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    public sealed partial class FootballMotionAnimator
    {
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

            // Predict the first instant within heading range. Waiting for closest approach would put the jump late.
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
            // Both passes and shots start here. Clear the last strike before applying the new foot angle and lift.
            receptionTimer = 0f;
            backheel = false;
            bootOpening = 0f;
            kickDirection = Vector3.zero;
            kickYaw = kickLift = kickCurl = kickContactHeight = 0f;
            kickIntensity = Mathf.Clamp(intensity, 0.45f, 1.15f);
            kickWithLeftFoot = leftFoot;
            kickTimer = KickDuration;
        }
    }
}
