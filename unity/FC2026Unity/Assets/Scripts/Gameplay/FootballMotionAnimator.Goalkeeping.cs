using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class FootballMotionAnimator
    {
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

        private void ApplyGoalkeeperDive()
        {
            // Full extension is timed to the predicted save. At contact the timer still includes the entire recovery.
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
