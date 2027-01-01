using System.Linq;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed partial class QuickMatchTests
{
    [Test]
    public void CareerPortraitsStayInsideTheirMatchTiles()
    {
        var shader = Resources.Load<Shader>("CareerPortrait");
        Assert.That(shader, Is.Not.Null);
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.That(shader.isSupported, Is.True);
        for (int id = 0; id < 25; id++)
        {
            var rect = ProceduralHumanoidRig.PortraitUV(id);
            float left = (id % 5) / 5f;
            float top = 1f - (id / 5) / 5f;
            Assert.That(rect.xMin, Is.GreaterThan(left));
            Assert.That(rect.xMax, Is.LessThan(left + .2f));
            Assert.That(rect.yMin, Is.GreaterThan(top - .2f));
            Assert.That(rect.yMax, Is.LessThan(top));
            Assert.That(rect.width, Is.EqualTo(rect.height));
        }
    }

    [TestCase(0, 0, false)]
    [TestCase(1, 4, false)]
    [TestCase(2, 12, false)]
    [TestCase(3, 24, false)]
    [TestCase(4, 7, false)]
    [TestCase(5, 19, false)]
    [TestCase(3, 0, true)]
    public void FittedHairAndPortraitStayOnTheHead(int style, int variant, bool owner)
    {
        root = new GameObject("Head test");
        root.AddComponent<Rigidbody>().useGravity = false;
        FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f, owner, faceVariant: variant, hairStyle: style);
        var head = root.GetComponent<ProceduralHumanoidRig>().Head;
        var hair = head.Find("Hair").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(hair.name, Is.EqualTo("Hairstyle " + style));
        foreach (var v in hair.vertices)
        {
            var scaled = new Vector3(v.x / .15f, v.y / .17f, v.z / .145f);
            Assert.That(scaled.sqrMagnitude, Is.GreaterThan(1f), "Scalp clipping");
        }

        var face = head.Find("Photographic Face Texture");
        Assert.That(face, Is.Not.Null);
        var material = face.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.That(material.mainTexture, Is.Not.Null);
        var shader = Resources.Load<Shader>("FaceDetail");
        Assert.That(shader, Is.Not.Null);
        if (shader.isSupported)
            Assert.That(material.shader, Is.EqualTo(shader));
        if (!owner)
        {
            var atlas = Resources.Load<Texture2D>("PlayerFaces/SquadFaces");
            Assert.That(atlas, Is.Not.Null);
            Assert.That(material.mainTexture, Is.SameAs(atlas));
            var rect = shader.isSupported ? material.GetVector("_FaceRect") : Vector4.zero;
            var centre = shader.isSupported ? new Vector2(rect.x, rect.y)
                : material.mainTextureOffset + material.mainTextureScale * .5f;
            Assert.That(centre.x, Is.EqualTo((variant % 5 + .5f) / 5f).Within(.0001f));
            Assert.That(centre.y, Is.EqualTo(1f - (variant / 5 + .5f) / 5f).Within(.0001f));
        }
        var bounds = face.GetComponent<MeshFilter>().sharedMesh.bounds;
        Assert.That(bounds.extents.x, Is.LessThan(.15f));
        Assert.That(bounds.extents.y, Is.LessThan(.17f));
        Assert.That(bounds.max.z, Is.InRange(.15f, .175f));
    }

    [Test]
    public void RunningPlayerTracksHighBallWithoutSnappingAcrossTheRearAxis()
    {
        root = new GameObject("Tracking test");
        var body = root.AddComponent<Rigidbody>();
        body.useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, false, .5f);
        var head = root.GetComponent<ProceduralHumanoidRig>().Head;
        var ball = new GameObject("Cross");
        try
        {
            ball.AddComponent<BallController>();
            body.linearVelocity = Vector3.forward * 4f;
            void Pose() => motion.SendMessage("UpdatePose", .02f);
            ball.transform.position = new Vector3(4f, 6f, 4f);
            for (int i = 0; i < 15; i++)
                Pose();
            Assert.That(head.forward.x, Is.GreaterThan(.2f));
            Assert.That(head.forward.y, Is.GreaterThan(.1f));
            var before = head.localRotation;
            ball.transform.position = new Vector3(-4f, 1f, 4f);
            Pose();
            Assert.That(Quaternion.Angle(before, head.localRotation), Is.LessThan(6f));
            for (int i = 0; i < 20; i++)
                Pose();
            Assert.That(head.forward.x, Is.LessThan(-.2f));
            // Put the ball almost directly behind the runner, where a slight sideways shift can flip the yaw sign.
            ball.transform.position = new Vector3(.02f, 1f, -6f);
            for (int i = 0; i < 15; i++)
                Pose();
            Assert.That(Quaternion.Angle(Quaternion.identity, head.localRotation), Is.LessThan(2f));
        }
        finally
        {
            Object.Destroy(ball);
        }
    }

    [Test]
    public void ProfiledLimbsShareGeometryAndBootSolesMeetTheGround()
    {
        root = new GameObject("Player mesh test");
        root.AddComponent<Rigidbody>().useGravity = false;
        FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        Mesh CheckPair(Transform left, Transform right, string name)
        {
            var part = left.Find("Left " + name);
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(right.Find("Right " + name).GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Assert.That(part.GetComponent<Collider>(), Is.Null);
            Assert.That(mesh.vertexCount, Is.LessThan(150));
            Assert.That(mesh.normals.All(n => n.sqrMagnitude > 0.95f), Is.True);
            return mesh;
        }

        CheckPair(rig.LeftUpperArm, rig.RightUpperArm, "Sleeve");
        CheckPair(rig.LeftUpperArm, rig.RightUpperArm, "Upper Arm");
        CheckPair(rig.LeftLowerArm, rig.RightLowerArm, "Forearm");
        CheckPair(rig.LeftUpperLeg, rig.RightUpperLeg, "Shorts Leg");
        CheckPair(rig.LeftUpperLeg, rig.RightUpperLeg, "Thigh");
        CheckPair(rig.LeftLowerLeg, rig.RightLowerLeg, "Sock");
        var boot = CheckPair(rig.LeftFoot, rig.RightFoot, "Boot");
        Assert.That(boot.bounds.min.y, Is.EqualTo(-0.07f * rig.HeightScale).Within(0.0001f));
        Assert.That(boot.vertices.Count(v => Mathf.Abs(v.y - boot.bounds.min.y) < 0.0001f), Is.GreaterThan(12));
    }

    [Test]
    public void ArmsClearTheRibsAndFlexOnTheForwardSwing()
    {
        root = new GameObject("Arm motion test");
        var body = root.AddComponent<Rigidbody>();
        body.useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        float LocalX(Transform joint) => rig.Chest.InverseTransformPoint(joint.position).x;
        body.linearVelocity = Vector3.forward * 9.5f;
        motion.SendMessage("UpdatePose", 0f);
        Assert.That(LocalX(rig.LeftLowerArm), Is.LessThan(LocalX(rig.LeftUpperArm)));
        Assert.That(LocalX(rig.RightLowerArm), Is.GreaterThan(LocalX(rig.RightUpperArm)));
        Assert.That(Quaternion.Angle(Quaternion.identity, rig.RightLowerArm.localRotation),
            Is.GreaterThan(Quaternion.Angle(Quaternion.identity, rig.LeftLowerArm.localRotation)));
        motion.TriggerCelebration(0);
        motion.SendMessage("UpdatePose", 0.5f);
        Assert.That(LocalX(rig.LeftHand), Is.LessThan(-0.65f * rig.WidthScale));
        Assert.That(LocalX(rig.RightHand), Is.GreaterThan(0.65f * rig.WidthScale));
    }

    [Test]
    public void KneeSlideKeepsBootsAboveThePitchAndSlowsToAStop()
    {
        root = new GameObject("Celebration test");
        root.transform.position = new Vector3(8f, 0f, 42f);
        root.AddComponent<Rigidbody>().useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        var origin = root.transform.position;
        motion.TriggerCelebration(3);
        var travel = 0f;
        for (var frame = 0; frame < 48; frame++)
        {
            motion.SendMessage("UpdatePose", 0.05f, SendMessageOptions.RequireReceiver);
            Assert.That(Mathf.Min(rig.LeftFoot.position.y, rig.RightFoot.position.y), Is.GreaterThan(0.065f));
            var distance = Vector3.Dot(rig.VisualRoot.position - origin, -origin.normalized);
            Assert.That(distance, Is.GreaterThanOrEqualTo(travel - 0.001f));
            travel = distance;
        }
        Assert.That(travel, Is.EqualTo(1.8f).Within(0.01f));
        Assert.That(rig.LeftLowerLeg.position.y, Is.EqualTo(0.09f).Within(0.005f));
        Assert.That(root.transform.position, Is.EqualTo(origin));
        motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
        Assert.That(motion.IsCelebrating, Is.False);
    }

    [Test]
    public void KeeperDivesMirrorAcrossEndsAndRecoverAfterLanding()
    {
        root = new GameObject("Goalkeeper motion test");
        root.AddComponent<Rigidbody>().useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, true, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        Assert.That(rig.LeftLowerArm.Find("Left Glove cuff"), Is.Not.Null);
        Assert.That(rig.RightLowerArm.Find("Right Glove thumb"), Is.Not.Null);
        void Pose(float dt) => motion.SendMessage("UpdatePose", dt, SendMessageOptions.RequireReceiver);

        foreach (var direction in new[] { -1, 1 })
            foreach (var side in new[] { -1, 1 })
                foreach (var height in new[] { 0.2f, 2.2f })
                {
                    root.transform.rotation = Quaternion.LookRotation(Vector3.forward * direction);
                    // Turning to face the opposite end swaps which glove reaches the same side of the pitch.
                    var localSide = side * direction;
                    var lead = localSide > 0 ? rig.RightHand : rig.LeftHand;
                    motion.TriggerGoalkeeperDive(localSide, height, 0.3f);
                    Pose(0.3f);
                    Assert.That(lead.position.x * side, Is.GreaterThan(1f));
                    Assert.That(lead.position.z * direction, Is.Positive);
                    if (height < 1f)
                        Assert.That(lead.position.y, Is.InRange(0.1f, 0.4f));
                    else
                        Assert.That(lead.position.y, Is.GreaterThan(1.7f));
                    Pose(0.22f);
                    Assert.That(rig.Hips.position.y, Is.LessThan(0.6f));
                    Assert.That(Mathf.Min(rig.LeftHand.position.y, rig.RightHand.position.y), Is.GreaterThan(0.1f));
                    Pose(0.34f);
                    Assert.That(motion.IsDiving, Is.False);
                    Assert.That(Quaternion.Angle(rig.VisualRoot.localRotation, Quaternion.identity), Is.LessThan(0.01f));
                    Assert.That(root.transform.position, Is.EqualTo(Vector3.zero));
                }
    }

    [Test]
    public void PassesOpenTheBootAndBackheelsKeepThePlayerFacingForward()
    {
        root = new GameObject("Pass test");
        var body = root.AddComponent<Rigidbody>();
        body.useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        root.transform.rotation = Quaternion.Euler(0f, -65f, 0f);
        void Pose(float dt) => motion.SendMessage("UpdatePose", dt, SendMessageOptions.RequireReceiver);
        foreach (var side in new[] { -1, 1 })
        {
            var left = side < 0;
            var foot = left ? rig.LeftFoot : rig.RightFoot;
            var plant = left ? rig.RightFoot : rig.LeftFoot;
            var aim = root.transform.right * side;
            motion.TriggerPass(left, aim, 12f, 0.025f, 0f, 0.12f);
            Pose(0.14f);
            var low = foot.position.y;
            Assert.That(Vector3.Dot(plant.forward, aim), Is.GreaterThan(0.99f));
            Assert.That(Vector3.SignedAngle(aim, Vector3.ProjectOnPlane(foot.forward, Vector3.up),
                Vector3.up) * side, Is.GreaterThan(45f));

            motion.TriggerPass(left, aim, 22f, 0.42f, 0.8f, 0.12f);
            Pose(0.14f);
            Assert.That(foot.position.y, Is.GreaterThan(low + 0.15f));
            Assert.That(Vector3.Dot(foot.forward, aim), Is.GreaterThan(0.98f));

            var behind = -root.transform.forward;
            motion.TriggerPass(left, behind, 11f, 0.025f, 0f, 0.12f);
            Pose(0f);
            Assert.That(root.transform.InverseTransformPoint(foot.position).z, Is.Positive);
            Pose(0.14f);
            Assert.That(root.transform.InverseTransformPoint(foot.position).z, Is.LessThan(-0.25f));
            Assert.That(Vector3.Dot(plant.forward, behind), Is.LessThan(-0.99f));

            motion.TriggerPass(left, behind, 21f, 0.25f, 0f, 0.12f);
            Pose(0.14f);
            Assert.That(Vector3.Dot(plant.forward, behind), Is.GreaterThan(0.99f));
            Pose(0.5f);
            Assert.That(Vector3.Dot(foot.forward, root.transform.forward), Is.GreaterThan(0.99f));
        }
    }

    [Test]
    public void HeadersTurnFromTheIncomingWingToTheShotLine()
    {
        root = new GameObject("Directional header test");
        var body = root.AddComponent<Rigidbody>();
        body.useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        root.transform.rotation = Quaternion.Euler(0f, 123f, 0f);
        var original = root.transform.rotation;
        void Pose(float dt) => motion.SendMessage("UpdatePose", dt, SendMessageOptions.RequireReceiver);
        foreach (var height in new[] { 1.3f, 2.25f })
            foreach (var side in new[] { -1, 1 })
            {
                var aim = Quaternion.Euler(0f, -side * 35f, 0f) * root.transform.forward;
                var wing = Vector3.Cross(Vector3.up, aim) * side;
                motion.TriggerHeader(height, wing * 0.75f + Vector3.up * height, aim);
                Pose(0f);
                Assert.That(Vector3.Dot(rig.Head.forward, wing), Is.GreaterThan(0.2f));
                Assert.That(Vector3.Dot(rig.VisualRoot.forward, aim), Is.GreaterThan(0.99f));
                Pose(0.12f);
                var facing = Vector3.ProjectOnPlane(rig.Head.forward, Vector3.up).normalized;
                Assert.That(Vector3.Dot(facing, aim), Is.GreaterThan(0.99f));
                Pose(0.5f);
                Assert.That(root.transform.rotation, Is.EqualTo(original));
                Assert.That(Vector3.Dot(rig.VisualRoot.forward, root.transform.forward), Is.GreaterThan(0.99f));
                Assert.That(body.linearVelocity, Is.EqualTo(Vector3.zero));
            }
    }

    [Test]
    public void StridesPlantTheBootAndActionsReachForward()
    {
        root = new GameObject("Motion test");
        var body = root.AddComponent<Rigidbody>();
        body.useGravity = false;
        var motion = FootballVisualFactory.EnsureAnimatedRig(root, false, 0.5f);
        var rig = root.GetComponent<ProceduralHumanoidRig>();
        root.transform.rotation = Quaternion.Euler(0f, 128f, 0f);
        Vector3 Local(Transform foot) => root.transform.InverseTransformPoint(foot.position);
        void Pose(float dt) => motion.SendMessage("UpdatePose", dt, SendMessageOptions.RequireReceiver);

        body.linearVelocity = root.transform.forward * 4f;
        Pose(0f);
        var planted = rig.LeftFoot.position;
        // Advance the root by one pose step. A planted boot should hold its world position as the hips move.
        root.transform.position += body.linearVelocity * 0.02f;
        Pose(0.02f);
        Assert.That(Vector3.Distance(planted, rig.LeftFoot.position), Is.LessThan(0.005f));
        body.linearVelocity = -root.transform.forward * 4f;
        Pose(0f);
        Assert.That(Local(rig.LeftFoot).z, Is.Negative, "Backpedal in the travel direction");
        body.linearVelocity = root.transform.right * 4f;
        Pose(0f);
        Assert.That(Local(rig.LeftFoot).x, Is.LessThan(Local(rig.RightFoot).x));
        Assert.That(Mathf.Abs(Local(rig.LeftFoot).z), Is.LessThan(0.01f));

        body.linearVelocity = Vector3.zero;
        foreach (var left in new[] { true, false })
        {
            if (left)
                motion.TriggerPass(true);
            else
                motion.TriggerShot(false);
            Pose(0f);
            var boot = left ? rig.LeftFoot : rig.RightFoot;
            var plant = left ? rig.RightFoot : rig.LeftFoot;
            var contact = Local(boot);
            Assert.That(contact.z, Is.GreaterThan(0.35f));
            Assert.That(Local(plant).y, Is.EqualTo(0.07f).Within(0.005f));
            Pose(0.15f);
            Assert.That(Local(boot).z, Is.GreaterThan(contact.z));
            Pose(0.4f);
            Assert.That(Mathf.Abs(Local(boot).z), Is.LessThan(0.01f));
        }

        var originalRotation = root.transform.rotation;
        foreach (var side in new[] { -1, 1 })
        {
            var aim = Quaternion.Euler(0f, side * 55f, 0f) * root.transform.forward;
            var boot = side < 0 ? rig.LeftFoot : rig.RightFoot;
            var plant = side < 0 ? rig.RightFoot : rig.LeftFoot;
            motion.TriggerShot(side < 0, aim, 0.02f, 0f, 1f, 0.12f);
            Pose(0.15f);
            var driven = Local(boot);
            Assert.That(driven.x * side, Is.GreaterThan(0.4f));
            Assert.That(Local(plant).y, Is.EqualTo(0.07f).Within(0.005f));
            Assert.That(Vector3.Dot(plant.forward, aim), Is.GreaterThan(0.99f));

            motion.TriggerShot(side < 0, aim, 0.5f, 0f, 1f, 0.12f);
            Pose(0.15f);
            Assert.That(Local(boot).y, Is.GreaterThan(driven.y + 0.18f));
            Assert.That(root.transform.rotation, Is.EqualTo(originalRotation));

            motion.TriggerShot(side < 0, aim, 0.11f, side * 9f, 0.5f, 0.54f);
            Pose(0f);
            Assert.That(Local(boot).y, Is.GreaterThan(0.48f));
            root.transform.rotation = Quaternion.Euler(0f, -side * 20f, 0f) * originalRotation;
            Pose(0.12f);
            Assert.That(Vector3.Dot(plant.forward, aim), Is.GreaterThan(0.99f), "Keep the launch direction");
            root.transform.rotation = originalRotation;
            motion.TriggerPass(side < 0);
            Pose(0f);
            Assert.That(Mathf.Abs(Local(boot).x), Is.LessThan(0.1f), "Clear the shot pose on a pass");
            Pose(0.5f);
        }

        motion.TriggerHeader(2.25f);
        Pose(0f);
        Assert.That(Local(rig.Head).y, Is.GreaterThan(2.05f));
        Assert.That(Local(rig.LeftFoot).y, Is.GreaterThan(0.35f));
        Pose(0.38f);
        Assert.That(Local(rig.LeftFoot).y, Is.EqualTo(0.07f).Within(0.005f));
        Assert.That(rig.VisualRoot.localPosition.y, Is.Negative, "Bend the knees on landing");
        motion.TriggerHeader(1.3f);
        Pose(0f);
        Assert.That(Local(rig.Head).y, Is.LessThan(1.5f));
        Assert.That(Local(rig.RightFoot).y, Is.EqualTo(0.07f).Within(0.005f));
        Pose(0.6f);

        motion.TriggerTackle();
        Pose(0.36f);
        Assert.That(Local(rig.RightFoot).z, Is.GreaterThan(0.6f));
        foreach (var side in new[] { -1, 1 })
        {
            motion.TriggerTackle(side < 0, side * 0.75f);
            Pose(0.36f);
            var lunge = Local(side < 0 ? rig.LeftFoot : rig.RightFoot);
            var plant = Local(side < 0 ? rig.RightFoot : rig.LeftFoot);
            Assert.That(lunge.x * side, Is.GreaterThan(0.48f));
            Assert.That(lunge.z, Is.GreaterThan(0.32f));
            Assert.That(plant.z, Is.Negative);
            Assert.That(plant.y, Is.EqualTo(0.07f).Within(0.005f));
        }
        Assert.That(body.linearVelocity, Is.EqualTo(Vector3.zero));
    }
}
