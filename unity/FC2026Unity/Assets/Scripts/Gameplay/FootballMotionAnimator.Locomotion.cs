using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class FootballMotionAnimator
    {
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
            // A reception can suppress the jockey pose even while the player is still holding the control.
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
            // Stay just inside the leg's reach so the knee still has a bend at full extension.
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
    }
}
