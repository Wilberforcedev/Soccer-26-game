using System.Collections;
using System.Linq;
using System.Reflection;
using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class QuickMatchTests
{
    private GameObject root;

    [UnityTearDown]
    public IEnumerator CleanUp()
    {
        if (root != null)
            Object.Destroy(root);
        yield return null;
    }

    [TestCase(568, 320, 64)]
    [TestCase(844, 390, 64)]
    [TestCase(1280, 720, 83)]
    [TestCase(1366, 768, 0)]
    public void RadarFitsAboveControlsAndMatchesBroadcastAxes(int width, int height, int radius)
    {
        var safe = new Rect(35f, 12f, width, height);
        float boardWidth = Mathf.Clamp(width * .62f, 320f, 720f);
        var board = new Rect(safe.center.x - boardWidth / 2f, safe.y + 8f, boardWidth, 78f);
        var map = TacticalRadar.Bounds(safe, board, radius);
        Assert.That(map.width, Is.GreaterThanOrEqualTo(58f));
        Assert.That(map.xMin, Is.GreaterThan(safe.xMin));
        Assert.That(map.xMax, Is.LessThan(board.xMin));
        Assert.That(map.yMax, Is.LessThan(safe.yMax - 30f - radius * (1f + Mathf.Sqrt(2.6f))));
        Assert.That(TacticalRadar.Project(map, Vector3.up * 12f), Is.EqualTo(map.center));
        var north = TacticalRadar.Project(map, new Vector3(34f, 0f, 52.5f));
        var south = TacticalRadar.Project(map, new Vector3(-34f, 0f, -52.5f));
        Assert.That(map.Contains(north) && map.Contains(south), Is.True);
        Assert.That(north.y, Is.LessThan(south.y));
        Assert.That(north.x, Is.GreaterThan(south.x));
        Assert.That(TacticalRadar.Project(map, new Vector3(40f, 8f, 60f)), Is.EqualTo(north));
    }

    [Test]
    public void RadarHidesWhenTheScoreboardNeedsTheAvailableWidth()
    {
        Assert.That(TacticalRadar.Bounds(new Rect(0, 0, 360, 320),
            new Rect(20, 8, 320, 78), 64f), Is.EqualTo(Rect.zero));
    }

    [Test]
    public void BroadcastFramesBothWingsAndGoalsAfterRelocations()
    {
        root = new GameObject("Camera test");
        var camera = root.AddComponent<Camera>();
        camera.aspect = 4f / 3f;
        var rig = root.AddComponent<BroadcastCameraController>();
        var target = new GameObject("Target").transform;
        try
        {
            rig.Configure(target, null);
            foreach (var end in new[] { -1, 1 })
            foreach (var wing in new[] { -1, 1 })
            foreach (var distance in new[] { 36f, 52.5f })
            {
                target.position = new Vector3(wing * 34f, 0.14f, end * distance);
                rig.SendMessage("LateUpdate");
                CheckVisible(camera, target.position);
                CheckVisible(camera, new Vector3(0f, 1.22f, end * 52.5f));
                Assert.That(camera.transform.position.z, Is.GreaterThan(-55.5f));
            }
        }
        finally
        {
            Object.Destroy(target.gameObject);
        }
    }

    [TestCase(16f / 9f)]
    [TestCase(4f / 3f)]
    [TestCase(1f)]
    [TestCase(0.6f)]
    public void HighCrossKeepsBallInViewAndFramesBothPostsInLandscape(float aspect)
    {
        root = new GameObject("High cross camera test");
        var camera = root.AddComponent<Camera>();
        camera.aspect = aspect;
        var rig = root.AddComponent<BroadcastCameraController>();
        var target = new GameObject("Airborne ball").transform;
        var support = new GameObject("Forward").transform;
        try
        {
            rig.Configure(target, support);
            foreach (int end in new[] { -1, 1 })
            foreach (int wing in new[] { -1, 1 })
            foreach (float distance in new[] { 36f, 40f, 46f, 52.5f })
            foreach (float height in new[] { 0.14f, 6f, 12f })
            {
                support.position = new Vector3(0f, 0f, end * 52.5f);
                target.position = new Vector3(wing * 34f, height, end * distance);
                rig.ResetView();
                CheckVisible(camera, target.position);
                if (aspect >= 1f)
                {
                    CheckVisible(camera, new Vector3(-3.66f, 2.44f, end * 52.5f));
                    CheckVisible(camera, new Vector3(3.66f, 2.44f, end * 52.5f));
                }
            }
            target.position = support.position = Vector3.zero;
            rig.ResetView();
            Assert.That(camera.fieldOfView, Is.EqualTo(40f).Within(0.01f));
        }
        finally
        {
            Object.Destroy(target.gameObject);
            Object.Destroy(support.gameObject);
        }
    }

    private static void CheckVisible(Camera camera, Vector3 point)
    {
        var view = camera.WorldToViewportPoint(point);
        Assert.That(view.z, Is.GreaterThan(camera.nearClipPlane));
        Assert.That(view.x, Is.InRange(0.05f, 0.95f), point.ToString());
        Assert.That(view.y, Is.InRange(0.05f, 0.95f), point.ToString());
    }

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
        if (shader.isSupported) Assert.That(material.shader, Is.EqualTo(shader));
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
            for (int i = 0; i < 15; i++) Pose();
            Assert.That(head.forward.x, Is.GreaterThan(.2f));
            Assert.That(head.forward.y, Is.GreaterThan(.1f));
            var before = head.localRotation;
            ball.transform.position = new Vector3(-4f, 1f, 4f);
            Pose();
            Assert.That(Quaternion.Angle(before, head.localRotation), Is.LessThan(6f));
            for (int i = 0; i < 20; i++) Pose();
            Assert.That(head.forward.x, Is.LessThan(-.2f));
            ball.transform.position = new Vector3(.02f, 1f, -6f);
            for (int i = 0; i < 15; i++) Pose();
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
            if (left) motion.TriggerPass(true);
            else motion.TriggerShot(false);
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

    [UnityTest]
    public IEnumerator QuickMatchPlaysBallScoresAndRestarts()
    {
        var hub = Object.FindFirstObjectByType<CareerHubManager>();
        Assert.That(hub, Is.Not.Null, "Bootstrap did not start the career hub");
        root = hub.gameObject;
        var portraits = root.GetComponent<PlayerPortraitCache>();
        Assert.That(portraits, Is.Not.Null);
        hub.SendMessage("StartQuickMatch", SendMessageOptions.RequireReceiver);
        Assert.That(root.GetComponents<PlayerPortraitCache>().Single(), Is.SameAs(portraits));
        var match = root.GetComponent<MatchManager3D>();
        Assert.That(match, Is.Not.Null);
        yield return WaitForLive(match);

        var players = root.GetComponentsInChildren<FootballPlayerController>();
        Assert.That(players.Length, Is.EqualTo(22));
        foreach (var side in new[] { 1, -1 })
        {
            Assert.That(players.Count(p => p.TeamId == side), Is.EqualTo(11));
            Assert.That(players.Count(p => p.TeamId == side && p.IsGoalkeeper), Is.EqualTo(1));
        }
        Assert.That(players.Count(p => p.IsUserControlled), Is.EqualTo(1));
        Assert.That(players.All(p => p.Body != null && p.GetComponent<CapsuleCollider>().enabled));
        var camera = root.GetComponentInChildren<BroadcastCameraController>().GetComponent<Camera>();
        Assert.That(camera.isActiveAndEnabled);
        CheckStadium(root.transform, players.Length);
        CheckKits(players);
        foreach (var name in new[] { "South LED Fascia", "North LED Fascia" })
        {
            var board = root.transform.Find(name).GetComponent<Renderer>().bounds;
            Assert.That(Mathf.Abs(board.center.z) - board.extents.z, Is.GreaterThan(55f));
        }
        var ball = root.GetComponentInChildren<BallController>();
        Assert.That(ball.Body.isKinematic, Is.False);
        var screen = camera.WorldToViewportPoint(ball.Position);
        Assert.That(screen.z, Is.Positive);
        Assert.That(screen.x, Is.InRange(0f, 1f));
        Assert.That(screen.y, Is.InRange(0f, 1f));

        var taker = ball.Owner;
        Assert.That(taker, Is.Not.Null);
        Assert.That(taker.TeamId, Is.EqualTo(1));
        Assert.That(taker.IsUserControlled);
        var clock = match.RemainingMatchFraction;
        yield return new WaitForSeconds(0.2f);
        Assert.That(match.RemainingMatchFraction, Is.EqualTo(clock));
        CheckKickoff(players, ball, match);
        if (!Application.isMobilePlatform)
        {
            // Supply a held button in the Editor without a physical touch device.
            taker.SetMobilePassHeld(true);
            yield return new WaitForSeconds(.32f);
            Assert.That(taker.LobReady, Is.True);
            match.SendMessage("PauseMatch");
            try
            {
                Assert.That(match.Live, Is.False);
                Assert.That(taker.PassHold01, Is.Zero);
            }
            finally
            {
                match.SendMessage("ResumeMatch");
            }
            yield return null;
            yield return new WaitForFixedUpdate();
            Assert.That(ball.Owner, Is.SameAs(taker), "Pause must cancel the charge without passing");
        }
        var origin = ball.Body.position;
        var expectedReceiver = taker.PreviewPassTarget(false);
        Assert.That(expectedReceiver, Is.Not.Null);
        Assert.That(taker.AttemptPass(false), Is.True);
        Assert.That(ball.IntendedReceiver, Is.SameAs(expectedReceiver));
        Assert.That(match.IsKickoffTaker(taker), Is.False);
        Assert.That(ball.Owner, Is.Null);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Assert.That(Vector3.Distance(origin, ball.Body.position), Is.GreaterThan(0.1f));

        // Isolate the goal line from keeper and defender decisions.
        foreach (var ai in root.GetComponentsInChildren<SimpleFootballAI>())
            ai.enabled = false;
        CheckKeeperSaves(players, ball);
        var north = root.transform.Find("North goal net").GetComponent<MeshFilter>().sharedMesh;
        var south = root.transform.Find("South goal net").GetComponent<MeshFilter>().sharedMesh;
        var rest = north.vertices;
        Assert.That(south.vertices, Is.EqualTo(rest));
        ball.ResetBall(new Vector3(2.9f, 1f, 51.5f));
        Physics.SyncTransforms();
        yield return null;
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.Zero);
        Assert.That(match.Goals, Is.Empty);
        ball.Kick(Vector3.forward, 15f, 0f, taker.transform);
        var deadline = Time.realtimeSinceStartup + 5f;
        while (match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.Live, Is.False, "Goal did not stop play");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.EqualTo(1));
        var openingGoal = match.Goals.Single();
        Assert.That(openingGoal.TeamId, Is.EqualTo(taker.TeamId));
        Assert.That(openingGoal.Scorer.Number, Is.EqualTo(taker.ShirtNumber));
        Assert.That(openingGoal.Scorer.Name, Is.EqualTo(taker.gameObject.name));
        Assert.That(openingGoal.Scorer.FaceVariant, Is.EqualTo(taker.FaceVariant));
        Assert.That(openingGoal.OwnGoal || openingGoal.Assist.Known, Is.False);
        Assert.That(openingGoal.HomeScore, Is.EqualTo(1));
        Assert.That(openingGoal.AwayScore, Is.Zero);
        var crowd = root.transform.Find("North Stand").GetComponent<MeshRenderer>().sharedMaterial;
        if (crowd.HasProperty("_Goal"))
        {
            var reaction = crowd.GetVector("_Goal");
            Assert.That(reaction.x, Is.EqualTo(1f), "Home supporters should celebrate");
            Assert.That(reaction.y, Is.EqualTo(Time.timeSinceLevelLoad).Within(0.5f));
        }
        var limit = Time.time + 0.65f;
        var moved = false;
        while (Time.time < limit && !moved)
        {
            yield return null;
            var current = north.vertices;
            for (var i = 0; i < rest.Length; i++)
            {
                var delta = current[i] - rest[i];
                if (rest[i].z == 0f || rest[i].y == 0f)
                    Assert.That(delta, Is.EqualTo(Vector3.zero), "Frame and floor must stay pinned");
                if (delta.z > 0.01f && rest[i].x > 2f)
                    moved = true;
            }
        }
        Assert.That(moved, Is.True, "Shot into the right side should flex the nearby cords");
        Assert.That(south.vertices, Is.EqualTo(rest), "Only the struck net moves");
        Assert.That(ball.Body.position.z, Is.InRange(52.5f, 54.56f));
        var broadcast = camera.GetComponent<BroadcastCameraController>();
        var scorerRig = taker.GetComponent<ProceduralHumanoidRig>();
        yield return new WaitForSeconds(0.75f);
        Assert.That(broadcast.ShowingCelebration, Is.True);
        CheckVisible(camera, scorerRig.Head.position);
        CheckVisible(camera, scorerRig.Hips.position);
        Assert.That(Vector3.Dot(camera.transform.forward, scorerRig.VisualRoot.forward), Is.LessThan(-0.8f));
        yield return WaitForLive(match);
        Assert.That(broadcast.ShowingCelebration, Is.False);
        Assert.That(taker.GetComponent<FootballMotionAnimator>().IsCelebrating, Is.False);
        Assert.That(north.vertices, Is.EqualTo(rest), "Net returns to rest for kickoff");
        Assert.That(ball.Owner, Is.Not.Null);
        Assert.That(ball.Owner.TeamId, Is.EqualTo(-1));
        CheckVisible(camera, ball.Position);
        Assert.That(camera.fieldOfView, Is.GreaterThanOrEqualTo(40f));
        CheckKickoff(players, ball, match);
        var cpu = ball.Owner;
        cpu.GetComponent<SimpleFootballAI>().enabled = true;
        deadline = Time.realtimeSinceStartup + 4f;
        while (match.IsKickoffTaker(cpu) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.IsKickoffTaker(cpu), Is.False, "CPU did not restart play");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.EqualTo(1));
        Assert.That(match.Goals.Single(), Is.SameAs(openingGoal), "Kickoff must preserve exactly one goal");
        CheckOffsideRebound(players, ball, match, cpu);
        foreach (var ai in root.GetComponentsInChildren<SimpleFootballAI>())
            ai.enabled = false;
        yield return CheckPassDeflections(players, ball, taker, cpu);
        CheckReceiverControl(players, ball);
        match.RegisterPassForOffside(null);
        foreach (var direction in new[] { 1, -1 })
        {
            var runner = players.First(p => p.TeamDirection == direction && !p.IsGoalkeeper && !p.IsUserControlled);
            var ai = runner.GetComponent<SimpleFootballAI>();
            ai.enabled = true;
            runner.transform.position = new Vector3(0f, runner.transform.position.y, 8f * direction);
            runner.Body.linearVelocity = Vector3.forward * (6f * direction);
            ball.ResetBall(new Vector3(0f, .2f, 0f));
            ball.Body.linearVelocity = Vector3.forward * (18f * direction);
            ball.SetIntendedReceiver(runner);
            ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
            Assert.That(runner.Body.linearVelocity.z * direction, Is.GreaterThan(6f),
                "Keep running onto a through ball arriving from behind");

            runner.Body.linearVelocity = Vector3.zero;
            ball.Body.linearVelocity = Vector3.forward * (12f * direction);
            ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
            Assert.That(runner.Body.linearVelocity.z * direction, Is.Negative,
                "A stationary receiver should step toward an approaching pass");
            CheckInterceptionAndCover(players, ball, direction);
        }
        CheckDribbling(players, ball);
        CheckKeeperDistribution(players, ball);
        CheckTackling(players, ball, match);
        yield return CheckQueuedHeader(players, ball, match);
        CheckMatchBall(ball);
        CheckThrowInRelease(players.First(p => !p.IsGoalkeeper), ball);
        yield return CheckWhistleGoalAndRestart(match, ball, cpu);
    }

    private static IEnumerator CheckWhistleGoalAndRestart(MatchManager3D match, BallController ball,
        FootballPlayerController awayScorer)
    {
        // Sample either side of the line in the same physics step. This tests the
        // order of the referee's decisions without depending on a particular FPS.
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(MatchManager3D);
        var tick = type.GetMethod("Update", instance);
        var clock = type.GetField("halfElapsed", instance);
        var breakPending = type.GetField("halfTimePending", instance);
        var duration = (float)type.GetField("HalfDurationSeconds",
            BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();

        Assert.That(match.Live, Is.True);
        ball.ResetBall(new Vector3(0f, 1f, -52f));
        ball.Kick(Vector3.back, 15f, 0f, awayScorer.transform);
        Physics.SyncTransforms();
        tick.Invoke(match, null);
        Assert.That(match.Goals.Count, Is.EqualTo(2));

        clock.SetValue(match, duration - Time.deltaTime);
        ball.Body.position = new Vector3(0f, 1f, -53f);
        tick.Invoke(match, null);
        Assert.That(match.Live, Is.False);
        Assert.That(match.Goals.Count, Is.EqualTo(3), "A goal on the whistle frame must count");
        var awayGoal = match.Goals[2];
        Assert.That(awayGoal.Minute, Is.EqualTo(45));
        Assert.That(awayGoal.TeamId, Is.EqualTo(-1));
        Assert.That(awayGoal.Scorer.Number, Is.EqualTo(awayScorer.ShirtNumber));
        Assert.That(awayGoal.HomeScore, Is.EqualTo(2));
        Assert.That(awayGoal.AwayScore, Is.EqualTo(1));

        float deadline = Time.realtimeSinceStartup + 15f;
        while (!(bool)breakPending.GetValue(match) && Time.realtimeSinceStartup < deadline)
        {
            Assert.That(match.Live, Is.False, "No extra first-half kickoff after the whistle");
            yield return null;
        }
        Assert.That((bool)breakPending.GetValue(match), Is.True, "Half time did not follow the goal");
        match.BeginSecondHalf();
        yield return WaitForLive(match);
        Assert.That(awayScorer.TeamDirection, Is.EqualTo(1));
        Assert.That(match.Goals.Count, Is.EqualTo(3));
        Assert.That(match.Goals[2], Is.SameAs(awayGoal));
        Assert.That(awayGoal.Scorer.TeamId, Is.EqualTo(-1), "Changing ends must preserve the scorer's team");

        // Pause with a throw-in pending and restart before the taker releases it.
        ball.Kick(Vector3.right, 15f, 0f, awayScorer.transform);
        ball.Body.position = new Vector3(35f, 1f, 0f);
        tick.Invoke(match, null);
        yield return WaitForLive(match);
        var thrower = ball.Owner;
        Assert.That(thrower, Is.Not.Null);
        Assert.That(match.IsThrowInTaker(thrower), Is.True);
        match.SendMessage("PauseMatch", SendMessageOptions.RequireReceiver);
        match.SendMessage("RestartMatch", SendMessageOptions.RequireReceiver);
        yield return WaitForLive(match);
        Assert.That(match.IsThrowInTaker(thrower), Is.False, "Kickoff must clear the old set piece");
        Assert.That(match.Goals, Is.Empty, "Restarting the match must clear the history");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.Zero);
        Assert.That(awayScorer.TeamDirection, Is.EqualTo(-1));

        // A direct throw-in still cannot score, even if it crosses on the last frame.
        ball.ForcePossession(awayScorer);
        ball.ThrowIn(Vector3.back, 12f, .28f, awayScorer.transform);
        ball.Body.position = new Vector3(0f, 1f, -53f);
        clock.SetValue(match, duration - Time.deltaTime);
        tick.Invoke(match, null);
        Assert.That(match.Goals, Is.Empty);
        Assert.That((bool)breakPending.GetValue(match), Is.True, "No goal kick after the whistle");
    }

    private static void CheckThrowInRelease(FootballPlayerController thrower, BallController ball)
    {
        var rig = thrower.GetComponent<ProceduralHumanoidRig>();
        var motion = thrower.GetComponent<FootballMotionAnimator>();
        thrower.Body.linearVelocity = Vector3.zero;
        foreach (var side in new[] { -1, 1 })
        foreach (var along in new[] { -1, 1 })
        {
            thrower.transform.position = Vector3.right * (34f * side);
            thrower.transform.rotation = Quaternion.LookRotation(Vector3.left * side);
            ball.ResetBall(thrower.transform.position + Vector3.up);
            ball.ForcePossession(thrower);
            motion.SendMessage("ThrowInOrigin", Vector3.zero, SendMessageOptions.RequireReceiver);
            var ready = (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
            Assert.That(ready.y, Is.GreaterThan(rig.Head.position.y + 0.23f));
            Assert.That(Vector3.Distance(rig.LeftHand.position, rig.RightHand.position),
                Is.EqualTo(0.30f).Within(0.005f));
            var left = rig.LeftFoot.position;
            var right = rig.RightFoot.position;

            ball.ThrowIn(Vector3.forward * along, 13f, 0.32f, thrower.transform);
            var release = (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
            Assert.That(Vector3.Distance(ball.Body.position, release), Is.LessThan(0.005f));
            Assert.That(Vector3.Distance(release, rig.Head.position), Is.GreaterThan(0.30f));
            Assert.That(ball.Velocity.x * side, Is.Negative);
            Assert.That(ball.Velocity.z * along, Is.Positive);
            Assert.That(ball.IsDirectThrowInDelivery, Is.True);
            Assert.That(ball.Owner, Is.Null);
            Assert.That(Vector3.Distance(left, rig.LeftFoot.position), Is.LessThan(0.005f));
            Assert.That(Vector3.Distance(right, rig.RightFoot.position), Is.LessThan(0.005f));
            motion.SendMessage("UpdatePose", 0.2f, SendMessageOptions.RequireReceiver);
            Assert.That(rig.LeftHand.position.y, Is.LessThan(release.y));
            Assert.That(rig.RightHand.position.y, Is.LessThan(release.y));
        }
    }

    private static void CheckMatchBall(BallController ball)
    {
        var shell = ball.transform.Find("Match ball panels");
        Assert.That(shell.GetComponent<Collider>(), Is.Null);
        Assert.That(ball.GetComponentsInChildren<Collider>().Length, Is.EqualTo(1));
        Assert.That(ball.WorldRadius, Is.EqualTo(0.11f).Within(0.001f));
        var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(mesh.subMeshCount, Is.EqualTo(1));
        var vertices = mesh.vertices;
        Assert.That(vertices.All(v => v.magnitude >= 0.4919f && v.magnitude <= 0.5001f));
        var indices = mesh.triangles;
        for (var i = 0; i < indices.Length; i += 3)
        {
            var a = vertices[indices[i]];
            var b = vertices[indices[i + 1]];
            var c = vertices[indices[i + 2]];
            Assert.That(Vector3.Dot(Vector3.Cross(b - a, c - a), a), Is.Positive);
        }

        var start = Vector3.up * 0.12f;
        ball.ResetBall(start);
        var quarterTurn = Mathf.PI * ball.WorldRadius * 0.5f;
        ball.transform.position = start + Vector3.forward * quarterTurn;
        shell.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);
        Assert.That(Vector3.Angle(shell.up, Vector3.forward), Is.LessThan(0.1f));
        Assert.That(ball.Body.angularVelocity, Is.EqualTo(Vector3.zero));
        ball.ResetBall(start);
        Assert.That(Quaternion.Angle(shell.rotation, Quaternion.identity), Is.LessThan(0.01f));
        Assert.That(ball.GetComponent<TrailRenderer>().emitting, Is.False);
    }

    private static void CheckKits(FootballPlayerController[] players)
    {
        var colors = new System.Collections.Generic.List<Color>();
        foreach (var side in players.GroupBy(p => p.TeamId))
        {
            Assert.That(side.Select(p => p.ShirtNumber).Distinct().Count(), Is.EqualTo(11));
            foreach (var group in side.GroupBy(p => p.IsGoalkeeper))
            {
                var shirtColor = group.First().GetComponent<ProceduralHumanoidRig>()
                    .LeftUpperArm.Find("Left Sleeve").GetComponent<Renderer>().sharedMaterial.color;
                foreach (var other in colors)
                {
                    var difference = new Vector3(other.r - shirtColor.r, other.g - shirtColor.g, other.b - shirtColor.b);
                    Assert.That(difference.magnitude, Is.GreaterThanOrEqualTo(0.399f), "Kit clash");
                }
                colors.Add(shirtColor);
            }
        }
        Assert.That(colors.Count, Is.EqualTo(4));

        foreach (var player in players)
        {
            Assert.That(player.ShirtNumber, Is.InRange(1, 99));
            Assert.That(player.FaceVariant, Is.InRange(0, 24));
            Assert.That(player.SkinTone, Is.InRange(0, 4));
            var rig = player.GetComponent<ProceduralHumanoidRig>();
            var face = rig.Head.Find("Photographic Face Texture").GetComponent<MeshRenderer>().sharedMaterial;
            var tile = ProceduralHumanoidRig.PortraitUV(player.FaceVariant);
            var region = face.HasProperty("_FaceRect") ? face.GetVector("_FaceRect") : Vector4.zero;
            var centre = face.HasProperty("_FaceRect") ? new Vector2(region.x, region.y)
                : face.mainTextureOffset + face.mainTextureScale * .5f;
            Assert.That(Vector2.Distance(centre, tile.center), Is.LessThan(.0001f),
                "The player meter must use the face worn on the pitch");
            var torso = rig.Spine.Find("Athletic Torso");
            var material = torso.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(material.mainTexture.name, Is.EqualTo("Match shirt " + player.ShirtNumber));
            Assert.That(material.mainTextureScale, Is.EqualTo(Vector2.one));
            var mesh = torso.GetComponent<MeshFilter>().sharedMesh;
            var positions = mesh.vertices;
            var uv = mesh.uv;
            for (var ring = 0; ring < 7; ring++)
            {
                var start = ring * 21;
                Assert.That(positions[start], Is.EqualTo(positions[start + 20]));
                Assert.That(uv[start].x, Is.Zero);
                Assert.That(uv[start + 20].x, Is.EqualTo(1f));
                Assert.That(positions[start + 5].z, Is.Positive, "Front print");
                Assert.That(positions[start + 15].z, Is.Negative, "Back print");
            }
        }
    }

    [UnityTest]
    public IEnumerator CornerFabricMovesWithoutDetachingFromPole()
    {
        root = new GameObject("Fabric test");
        var mesh = root.AddComponent<CornerFlagCloth>().CreateMesh();
        var initial = mesh.vertices;
        yield return new WaitForSeconds(0.12f);
        var moved = mesh.vertices;
        Assert.That(moved, Is.Not.EqualTo(initial));
        for (int i = 0; i < moved.Length; i++)
        {
            Assert.That(mesh.bounds.Contains(moved[i]), Is.True);
            if (i % 13 == 0)
                Assert.That(moved[i], Is.EqualTo(initial[i]));
            else
                Assert.That(Vector3.Distance(moved[i], moved[i - 1]), Is.EqualTo(0.52f / 12f).Within(0.00001f));
        }
        var normals = mesh.normals;
        Assert.That(Vector3.Dot(normals[0], normals[normals.Length / 2]), Is.LessThan(-0.99f));
    }

    private static void CheckStadium(Transform stadium, int playerCount)
    {
        var flags = stadium.Cast<Transform>().Where(t => t.name == "Corner Flag").ToArray();
        Assert.That(flags.Length, Is.EqualTo(4));
        var fabric = flags[0].GetComponent<MeshFilter>().sharedMesh;
        foreach (var flag in flags)
        {
            Assert.That(flag.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(fabric));
            Assert.That(flag.GetComponent<Collider>(), Is.Null);
            Assert.That(Mathf.Abs(flag.position.x), Is.EqualTo(34f));
            Assert.That(Mathf.Abs(flag.position.z), Is.EqualTo(52.5f));
        }
        var paint = stadium.Find("Pitch paint");
        Assert.That(paint.GetComponent<Collider>(), Is.Null);
        var markings = paint.GetComponent<MeshRenderer>().bounds;
        Assert.That(markings.size.y, Is.LessThan(0.001f));
        Assert.That(markings.size.x, Is.EqualTo(68.11f).Within(0.01f));
        Assert.That(markings.size.z, Is.EqualTo(105.11f).Within(0.01f));
        var turf = stadium.Find("3D Pitch").GetComponent<Renderer>().sharedMaterial;
        Assert.That(turf.mainTextureScale, Is.EqualTo(Vector2.one));
        Assert.That(turf.mainTexture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
        var supporters = Resources.Load<Shader>("Supporters");
        Assert.That(supporters, Is.Not.Null);
        var shared = stadium.Find("North Stand").GetComponent<MeshRenderer>().sharedMaterial;
        if (supporters.isSupported)
        {
            Assert.That(shared.shader, Is.EqualTo(supporters));
            Assert.That(shared.GetColor("_HomeKit"), Is.Not.EqualTo(shared.GetColor("_AwayKit")));
            Assert.That(shared.GetVector("_Goal").x, Is.Zero);
        }
        foreach (var side in new[] { "North", "South", "East", "West" })
        {
            var stand = stadium.Find(side + " Stand");
            var mesh = stand.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount, Is.InRange(10000, 65535));
            Assert.That(mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord1),
                Is.EqualTo(4), "Supporter animation data");
            Assert.That(stand.GetComponent<MeshRenderer>().sharedMaterial, Is.EqualTo(shared));
            Assert.That(mesh.subMeshCount, Is.EqualTo(1));
            Assert.That(stand.GetComponent<BoxCollider>(), Is.Not.Null);
        }

        foreach (var end in new[] { "North", "South" })
        {
            var net = stadium.Find(end + " goal net");
            Assert.That(net.GetComponent<Collider>(), Is.Null);
            var bounds = net.GetComponent<MeshRenderer>().bounds;
            Assert.That(bounds.size.x, Is.EqualTo(7.32f).Within(0.001f));
            Assert.That(bounds.size.y, Is.EqualTo(2.44f).Within(0.001f));
            Assert.That(Mathf.Abs(bounds.center.z), Is.EqualTo(53.525f).Within(0.001f));
            Assert.That(net.GetComponent<MeshRenderer>().sharedMaterial.shader,
                Is.EqualTo(Resources.Load<Shader>("GoalMesh")));
        }

        var shader = Resources.Load<Shader>("PitchContacts");
        Assert.That(shader, Is.Not.Null);
        if (!shader.isSupported)
            return;
        var contacts = stadium.Find("Pitch contacts").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(contacts.vertexCount, Is.EqualTo(4 * (playerCount + 1)));
        var attributes = new System.Collections.Generic.List<Vector4>();
        contacts.GetUVs(0, attributes);
        Assert.That(attributes.Count(v => v.w > 0.5f), Is.EqualTo(4), "Only one selected player");
        Assert.That(attributes.Last().z, Is.Positive, "Ball shadow is visible");
    }

    private static IEnumerator CheckQueuedHeader(FootballPlayerController[] players, BallController ball,
        MatchManager3D match)
    {
        var winger = players.Single(p => p.IsUserControlled);
        var runner = players.First(p => p.TeamId == winger.TeamId && p != winger && !p.IsGoalkeeper);
        var direction = winger.TeamDirection;
        match.RegisterPassForOffside(null);
        ball.ResetBall(Vector3.up * 0.15f);
        for (var i = 0; i < players.Length; i++)
        {
            var player = players[i];
            player.GetComponent<SimpleFootballAI>().enabled = false;
            player.Body.linearVelocity = Vector3.zero;
            var depth = player.TeamId == winger.TeamId ? 12f : 49f;
            player.Body.position = new Vector3(-27f + i * 2.5f, 0f, depth * direction);
        }
        // Let previous kick locks expire before creating a new delivery.
        yield return new WaitForSeconds(0.55f);
        winger.transform.position = new Vector3(20f, 0f, 40f * direction);
        runner.transform.position = new Vector3(-3.3f, 0f, 44f * direction);
        var spot = runner.transform.position + Vector3.up * 2.2f;
        ball.ResetBall(spot + Vector3.right * 1.6f);
        Assert.That(runner.AttemptShot(), Is.False, "Cannot head a distant ball");
        ball.ResetBall(runner.transform.position + Vector3.up * 1.55f + Vector3.right * 1.6f);
        Assert.That(runner.AttemptShot(), Is.False, "Do not use ground reach on a missed header");
        ball.ResetBall(winger.transform.position + Vector3.up * 0.15f);
        ball.ForcePossession(winger);
        Assert.That(winger.AttemptCross(), Is.True);
        Assert.That(ball.IntendedReceiver, Is.EqualTo(runner));

        // Isolate the last few metres of the flight from random crossing error.
        ball.ResetBall(spot + Vector3.right * 2.4f);
        ball.Kick(Vector3.left, 10f, 0f, winger.transform);
        ball.SetIntendedReceiver(runner);
        winger.QueuePass();
        winger.QueueShot();
        Physics.SyncTransforms();
        for (var step = 0; step < Mathf.CeilToInt(0.3f / Time.fixedDeltaTime) && ball.LastKicker == winger.transform; step++)
            yield return new WaitForFixedUpdate();
        Assert.That(ball.LastKicker, Is.EqualTo(runner.transform));
        Assert.That(ball.Owner, Is.Null);
        Assert.That(ball.IntendedReceiver, Is.Null);
        Assert.That(ball.Position.y, Is.GreaterThan(1.7f));
        Assert.That(ball.Velocity.z * direction, Is.Positive);
        Assert.That(runner.IsUserControlled, Is.True);
        Assert.That(players.Count(p => p.IsUserControlled), Is.EqualTo(1));

        // Fix the finish just inside the net, independent of shot accuracy and keeper AI.
        ball.Body.position = new Vector3(0f, 1f, 53f * direction);
        typeof(MatchManager3D).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(match, null);
        Assert.That(match.Goals.Count, Is.EqualTo(2));
        var header = match.Goals[1];
        Assert.That(header.Detail, Is.EqualTo("Header"));
        Assert.That(header.Scorer.Number, Is.EqualTo(runner.ShirtNumber));
        Assert.That(header.Assist.Number, Is.EqualTo(winger.ShirtNumber));
        Assert.That(header.Assist.Name, Is.EqualTo(winger.gameObject.name));
        Assert.That(header.HomeScore, Is.EqualTo(2));
        yield return WaitForLive(match);
    }

    private static void CheckKeeperDistribution(FootballPlayerController[] players, BallController ball)
    {
        foreach (var keeper in players.Where(p => p.IsGoalkeeper))
        {
            var direction = keeper.TeamDirection;
            var active = players.Single(p => p.IsUserControlled);
            var outlet = players.First(p => p.TeamId == keeper.TeamId && !p.IsGoalkeeper && p != active);
            var marker = players.First(p => p.TeamId != keeper.TeamId && !p.IsGoalkeeper);
            var spot = new Vector3(0f, .2f, -47f * direction);
            foreach (var player in players)
            {
                player.transform.position = new Vector3(20f, player.transform.position.y, 0f);
                player.Body.linearVelocity = Vector3.zero;
            }
            keeper.transform.position = new Vector3(0f, keeper.transform.position.y, spot.z);
            outlet.transform.position = new Vector3(-11f, outlet.transform.position.y, -29f * direction);
            marker.transform.position = outlet.transform.position;
            ball.ResetBall(new Vector3(0f, 2.2f, spot.z));
            ball.Kick(Vector3.back * direction, 6f, 0f, outlet.transform);
            ball.SetIntendedReceiver(keeper);
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "No handling a teammate's back pass");

            ball.ResetBall(spot);
            ball.ForcePossession(keeper);
            Assert.That(ball.IsHeldByKeeper, Is.False, "Restart possession stays at the feet");
            var ai = keeper.GetComponent<SimpleFootballAI>();
            ai.enabled = true;
            ai.SendMessage("DistributeFromGoal", ball, SendMessageOptions.RequireReceiver);
            Assert.That(ball.IntendedReceiver, Is.Null, "Avoid the marked outlet");
            Assert.That(ball.Velocity.x, Is.Positive, "Clear toward the free right flank");
            Assert.That(ball.Velocity.z * direction, Is.Positive);

            var pressed = direction < 0;
            marker.transform.position = pressed
                ? new Vector3(3f, marker.transform.position.y, spot.z)
                : new Vector3(20f, marker.transform.position.y, 0f);
            ball.ResetBall(spot);
            ball.Claim(keeper);
            var motion = keeper.GetComponent<FootballMotionAnimator>();
            motion.SendMessage("UpdatePose", 1f, SendMessageOptions.RequireReceiver);
            var height = ball.Body.position.y;
            Assert.That(height, Is.GreaterThan(1f));
            var steps = 0;
            while (ball.IsHeldByKeeper && steps < Mathf.CeilToInt(1f / Time.fixedDeltaTime))
            {
                steps++;
                ai.SendMessage("DistributeFromGoal", ball, SendMessageOptions.RequireReceiver);
                motion.SendMessage("UpdatePose", Time.fixedDeltaTime, SendMessageOptions.RequireReceiver);
                Assert.That(ball.Body.position.y, Is.LessThan(height), "The gloves must not recapture the drop");
                height = ball.Body.position.y;
            }
            Assert.That(steps * Time.fixedDeltaTime, Is.InRange(0.4f, 0.7f));
            Assert.That(ball.IsHeldByKeeper, Is.False);
            Assert.That(height, Is.EqualTo(0.115f).Within(0.01f));
            Assert.That(ball.IntendedReceiver, Is.EqualTo(outlet));
            if (pressed)
                Assert.That(ball.Velocity.y, Is.GreaterThan(3f), "Lift the pass under pressure");
            else
                Assert.That(ball.Velocity.y, Is.LessThan(1f), "Use the ground when unpressured");
            ball.transform.position = new Vector3(-11f, .2f, outlet.transform.position.z);
            ball.Body.linearVelocity = Vector3.forward * (5f * direction);
            ball.Claim(outlet);
            Assert.That(ball.Owner, Is.EqualTo(outlet));
            Assert.That(FootballPlayerController.ActiveUserPlayer,
                Is.EqualTo(keeper.TeamId == active.TeamId ? outlet : active));
        }
    }

    private static void CheckTackling(FootballPlayerController[] players, BallController ball,
        MatchManager3D match)
    {
        var carrier = players.Single(p => p.IsUserControlled);
        var defenders = players.Where(p => p.TeamId != carrier.TeamId && !p.IsGoalkeeper &&
                                           p.TackleCooldown <= 0f).ToArray();
        var defender = defenders[0];
        var wins = match.GetTacklesWon(defender.TeamId);
        defender.transform.position = Vector3.zero;
        defender.transform.rotation = Quaternion.identity;
        defender.Body.linearVelocity = Vector3.zero;
        ball.ResetBall(new Vector3(0f, .2f, 1.3f));
        ball.ForcePossession(defenders[1]);
        Assert.That(defender.AttemptTackle(), Is.False, "Do not lunge at a teammate");
        ball.ResetBall(new Vector3(0f, .2f, -1.3f));
        Assert.That(defender.AttemptTackle(), Is.False, "Turn before reaching behind");
        ball.ResetBall(new Vector3(0f, 2f, 1.3f));
        Assert.That(defender.AttemptTackle(), Is.False, "High delivery");
        Assert.That(defender.TackleCooldown, Is.Zero, "No recovery for invalid inputs");
        ball.ResetBall(new Vector3(0f, .2f, 1.3f));
        Assert.That(defender.AttemptTackle(), Is.True);
        Assert.That(ball.Owner, Is.EqualTo(defender));
        Assert.That(defender.TackleCooldown, Is.Positive);
        Assert.That(match.GetTacklesWon(defender.TeamId), Is.EqualTo(wins), "Recovery is not a tackle win");

        foreach (var opponent in players.Where(p => p.TeamId != carrier.TeamId))
            opponent.transform.position = new Vector3(15f, 0f, 15f);
        var challenger = defenders[1];
        challenger.transform.position = Vector3.back;
        challenger.transform.rotation = Quaternion.identity;
        challenger.Body.linearVelocity = Vector3.zero;
        carrier.transform.position = Vector3.zero;
        carrier.transform.rotation = Quaternion.identity;
        ball.ResetBall(new Vector3(0f, .2f, .58f));
        ball.ForcePossession(carrier);
        carrier.SetMobileShieldHeld(true);
        Physics.SyncTransforms();
        var ai = challenger.GetComponent<SimpleFootballAI>();
        ai.enabled = true;
        ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(Mathf.Abs(challenger.Body.linearVelocity.x), Is.Positive, "Step around the shield");
        Assert.That(challenger.TackleCooldown, Is.Zero);
        Assert.That(challenger.AttemptTackle(), Is.False, "Cannot reach straight through a shield");
        Assert.That(ball.Owner, Is.EqualTo(carrier));
        Assert.That(match.GetTacklesWon(challenger.TeamId), Is.EqualTo(wins));
        carrier.SetMobileShieldHeld(false);

        ball.ForcePossession(challenger);
        challenger.transform.position = Vector3.forward * 2f;
        ball.Body.position = new Vector3(0.55f, 0.12f, 2f);
        carrier.Body.linearVelocity = Vector3.zero;
        var motion = carrier.GetComponent<FootballMotionAnimator>();
        var rig = carrier.GetComponent<ProceduralHumanoidRig>();
        motion.SendMessage("UpdatePose", 3f, SendMessageOptions.RequireReceiver);
        var rest = rig.VisualRoot.localPosition.y;
        carrier.SetMobileJockeyHeld(true);
        Assert.That(carrier.IsJockeying, Is.True);
        motion.SendMessage("UpdatePose", 0.2f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.VisualRoot.localPosition.y, Is.LessThan(rest - 0.05f));
        Assert.That(Vector3.Distance(rig.LeftFoot.position, rig.RightFoot.position), Is.GreaterThan(0.35f));
        foreach (var side in new[] { -1, 1 })
        {
            carrier.Body.linearVelocity = carrier.transform.right * (4f * side);
            for (var step = 0; step < 24; step++)
            {
                motion.SendMessage("UpdatePose", 0.025f, SendMessageOptions.RequireReceiver);
                var gap = Vector3.Dot(rig.RightFoot.position - rig.LeftFoot.position, carrier.transform.right);
                Assert.That(gap, Is.GreaterThan(0.1f), "Keep the boots apart during a defensive shuffle");
            }
        }
        carrier.Body.linearVelocity = Vector3.zero;
        ball.ForcePossession(carrier);
        Assert.That(carrier.IsJockeying, Is.False);
        motion.SendMessage("UpdatePose", 0.2f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.VisualRoot.localPosition.y, Is.EqualTo(rest).Within(0.02f));
        carrier.SetMobileJockeyHeld(false);
    }

    private static void CheckDribbling(FootballPlayerController[] players, BallController ball)
    {
        var carrier = players.Single(p => p.IsUserControlled);
        var opponents = players.Where(p => p.TeamId != carrier.TeamId).ToArray();
        carrier.transform.position = new Vector3(0f, carrier.transform.position.y, 0f);
        carrier.transform.rotation = Quaternion.identity;
        foreach (var opponent in opponents)
            opponent.transform.position = new Vector3(12f, opponent.transform.position.y, 0f);
        // A waist-high delivery avoids the random ground-ball miscontrol branch.
        ball.ResetBall(new Vector3(0f, .75f, .5f));
        Physics.SyncTransforms();
        carrier.Body.linearVelocity = Vector3.forward * 6f;
        ball.Body.linearVelocity = Vector3.back * 19f;
        ball.Claim(carrier);
        Assert.That(ball.Owner, Is.EqualTo(carrier));
        Assert.That((ball.Velocity - carrier.Body.linearVelocity).magnitude, Is.LessThanOrEqualTo(3.21f));

        // Start each comparison with the ball at the normal 72 cm carry distance.
        ball.Body.position = new Vector3(0f, .12f, .72f);
        carrier.Body.linearVelocity = Vector3.forward * 9f;
        ball.Body.linearVelocity = carrier.Body.linearVelocity;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Velocity.z, Is.GreaterThan(9f), "Sprint touch should roll ahead");

        carrier.Body.linearVelocity = Vector3.right * 6f;
        ball.Body.linearVelocity = carrier.Body.linearVelocity;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Velocity.z, Is.Negative, "A sharp cut should shorten the touch");

        carrier.Body.linearVelocity = Vector3.zero;
        var motion = carrier.GetComponent<FootballMotionAnimator>();
        var rig = carrier.GetComponent<ProceduralHumanoidRig>();
        motion.SendMessage("UpdatePose", 3f, SendMessageOptions.RequireReceiver);
        var restHeight = rig.VisualRoot.localPosition.y;
        carrier.SetMobileShieldHeld(true);
        foreach (var side in new[] { -1, 1 })
        {
            opponents[0].Body.position = new Vector3(side * 1.5f, 0f, 0f);
            ball.Body.linearVelocity = Vector3.zero;
            ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
            Assert.That(ball.Velocity.x * side, Is.Negative, "Protect the ball on the far foot");
            motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
            Assert.That(rig.VisualRoot.localPosition.y, Is.LessThan(restHeight - 0.05f));
            Assert.That((rig.Chest.localRotation * Vector3.forward).x * side, Is.GreaterThan(0.2f));
            Assert.That((rig.LeftFoot.position.z - rig.RightFoot.position.z) * side,
                Is.GreaterThan(0.16f), "Plant the far boot ahead of the near boot");
        }
        opponents[1].Body.position = new Vector3(-1.5f, 0f, 0f);
        ball.Body.linearVelocity = Vector3.zero;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Velocity.x, Is.EqualTo(0f).Within(.001f), "Balanced pressure keeps the ball central");
        motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.LeftFoot.position.z, Is.EqualTo(rig.RightFoot.position.z).Within(0.02f));

        var centre = carrier.Body.position;
        foreach (var side in new[] { -1, 1 })
        {
            // Running parallel to the line, with the defender on the inside.
            carrier.Body.position = new Vector3(33.9f * side, centre.y, 0f);
            opponents[0].Body.position = new Vector3(32.4f * side, centre.y, 0f);
            ball.Body.position = new Vector3(33.9f * side, .12f, .72f);
            ball.Body.linearVelocity = Vector3.zero;
            ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
            Assert.That(ball.Velocity.x, Is.EqualTo(0f).Within(0.001f), "Avoid an automatic touch out of play");
        }
        carrier.Body.position = centre;
        carrier.SetMobileShieldHeld(false);
        motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.VisualRoot.localPosition.y, Is.EqualTo(restHeight).Within(0.02f));

        ball.Body.position = new Vector3(3f, .12f, 0f);
        ball.Body.linearVelocity = Vector3.right * 8f;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Owner, Is.Null, "A deflection beyond reach must break possession");
        Assert.That(ball.Velocity.x, Is.EqualTo(8f).Within(.001f), "Keep the loose ball moving");
    }

    private static void CheckInterceptionAndCover(FootballPlayerController[] players,
        BallController ball, int direction)
    {
        var team = players.Where(p => p.TeamDirection == direction && !p.IsGoalkeeper).ToArray();
        var defenders = team.Where(p => p.Role == PlayerRole.Defender && !p.IsUserControlled).ToArray();
        var interceptor = defenders[0];
        var marker = defenders[1];
        var trailing = team.First(p => p != interceptor && p != marker && !p.IsUserControlled);
        var runner = players.First(p => p.TeamDirection != direction && !p.IsGoalkeeper);
        foreach (var mate in team)
        {
            mate.transform.position = new Vector3(25f, mate.transform.position.y, 15f * direction);
            mate.Body.linearVelocity = Vector3.zero;
        }

        // The closest player is behind the pass and cannot catch it.
        trailing.transform.position = new Vector3(0f, trailing.transform.position.y, 2.5f * direction);
        interceptor.transform.position = new Vector3(0f, interceptor.transform.position.y, -10f * direction);
        marker.transform.position = new Vector3(0f, marker.transform.position.y, -15f * direction);
        runner.transform.position = new Vector3(-3f, runner.transform.position.y, -16f * direction);
        runner.Body.linearVelocity = Vector3.right * 7f;
        ball.ResetBall(new Vector3(0f, .2f, 0f));
        ball.Body.linearVelocity = Vector3.back * (16f * direction);
        ball.SetIntendedReceiver(runner);

        foreach (var defender in new[] { interceptor, marker })
        {
            var ai = defender.GetComponent<SimpleFootballAI>();
            ai.enabled = true;
            ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        }
        Assert.That(interceptor.Body.linearVelocity.z * direction, Is.Positive,
            "The defender ahead of the pass should step out to intercept");
        Assert.That(marker.Body.linearVelocity.x, Is.Positive,
            "The covering defender should anticipate the runner crossing to the right");
        Assert.That(marker.Body.linearVelocity.z * direction, Is.Negative,
            "Cover should stay goal-side instead of chasing the same pass");

        // Identical closing momentum gives both players a zero arrival estimate.
        // Keep the rebound above their reach while checking the movement decision.
        ball.ResetBall(new Vector3(0f, 3f, 35.4f * direction));
        var tied = new[] { interceptor, marker };
        foreach (var defender in tied)
        {
            defender.transform.position = new Vector3(0f, defender.transform.position.y, 35f * direction);
            defender.Body.linearVelocity = Vector3.forward * (3f * direction);
        }
        foreach (var defender in tied)
            defender.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(tied.Count(p => p.Body.linearVelocity.z * direction > 3f), Is.EqualTo(1),
            "Exactly one defender should accelerate toward a tied rebound");
    }

    private static void CheckReceptionPose(FootballPlayerController receiver, BallController ball)
    {
        var motion = receiver.GetComponent<FootballMotionAnimator>();
        var rig = receiver.GetComponent<ProceduralHumanoidRig>();
        var root = receiver.transform;
        var previous = receiver.Body.linearVelocity;
        receiver.Body.linearVelocity = Vector3.zero;
        motion.SendMessage("UpdatePose", 3f, SendMessageOptions.RequireReceiver);
        foreach (var side in new[] { -1, 1 })
        foreach (var height in new[] { 0.2f, 1f })
        {
            var foot = side < 0 ? rig.LeftFoot : rig.RightFoot;
            var support = side < 0 ? rig.RightFoot : rig.LeftFoot;
            ball.ResetBall(root.TransformPoint(new Vector3(side * 0.26f, height, 0.46f)));
            ball.Body.linearVelocity = -root.forward * 5f;
            ball.Claim(receiver);
            Assert.That(ball.Owner, Is.EqualTo(receiver));
            motion.SendMessage("UpdatePose", 0.02f, SendMessageOptions.RequireReceiver);
            var raised = root.InverseTransformPoint(foot.position);
            Assert.That(raised.z, Is.GreaterThan(0.14f));
            Assert.That(raised.y, Is.InRange(height < 0.5f ? 0.1f : 0.4f, height < 0.5f ? 0.3f : 0.7f));
            Assert.That(root.InverseTransformPoint(support.position).y, Is.LessThan(0.12f));
            motion.SendMessage("UpdatePose", 0.35f, SendMessageOptions.RequireReceiver);
            Assert.That(root.InverseTransformPoint(foot.position).y, Is.LessThan(0.12f));
        }
        receiver.Body.linearVelocity = previous;
    }

    private static void CheckReceiverControl(FootballPlayerController[] players, BallController ball)
    {
        var passer = players.Single(p => p.IsUserControlled);
        var teammates = players.Where(p => p.TeamId == passer.TeamId && !p.IsGoalkeeper && p != passer).ToArray();
        var receiver = teammates[0];
        var other = teammates[1];
        var spot = new Vector3(0f, 0.2f, -10f * passer.TeamDirection);
        receiver.transform.position = new Vector3(0f, receiver.transform.position.y, spot.z);
        other.transform.position = new Vector3(3f, other.transform.position.y, spot.z);

        CheckReceptionPose(receiver, ball);

        // A different teammate picking up a deflected pass must not force a switch.
        ball.ResetBall(spot);
        ball.Kick(Vector3.right, 5f, 0f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        passer.QueueThroughBall();
        ball.Claim(other);
        Assert.That(ball.Owner, Is.EqualTo(other));
        Assert.That(passer.IsUserControlled, Is.True);

        ball.ResetBall(spot);
        ball.Kick(Vector3.forward * passer.TeamDirection, 5f, 0f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        receiver.GetComponent<SimpleFootballAI>().enabled = true;
        passer.transform.position = new Vector3(0f, passer.transform.position.y, spot.z - 8f * passer.TeamDirection);
        foreach (var opponent in players.Where(p => p.TeamId != passer.TeamId))
            opponent.transform.position = new Vector3(-7f, opponent.transform.position.y, spot.z);
        ball.Claim(receiver);
        Assert.That(ball.Owner, Is.EqualTo(receiver));
        Assert.That(FootballPlayerController.ActiveUserPlayer, Is.EqualTo(receiver));
        Assert.That(players.Count(p => p.IsUserControlled), Is.EqualTo(1));
        Assert.That(receiver.GetComponent<SimpleFootballAI>().enabled, Is.False);
        Assert.That(passer.GetComponent<SimpleFootballAI>().enabled, Is.True);

        passer.Body.linearVelocity = Vector3.zero;
        passer.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(passer.Body.linearVelocity.x, Is.Positive, "Offer a return pass on the unmarked right side");

        // Lead a moving loose ball instead of choosing the player behind it.
        ball.ResetBall(spot);
        foreach (var mate in players.Where(p => p.TeamId == receiver.TeamId && p != receiver))
            mate.transform.position = new Vector3(-15f, mate.transform.position.y, spot.z);
        passer.transform.position = new Vector3(-0.5f, passer.transform.position.y, spot.z);
        other.transform.position = new Vector3(3f, other.transform.position.y, spot.z);
        ball.Body.linearVelocity = Vector3.right * 12f;
        Assert.That(receiver.SwitchToNearestTeammate(), Is.EqualTo(other));

        // Give the receiving player one legal forward outlet. A later ground-pass
        // command supersedes an earlier lob before the ball reaches their feet.
        foreach (var mate in players.Where(p => p.TeamId == receiver.TeamId && p != receiver && p != passer))
            mate.transform.position = new Vector3(-30f, mate.transform.position.y, spot.z - 20f * receiver.TeamDirection);
        receiver.transform.position = new Vector3(0f, receiver.transform.position.y, spot.z);
        passer.transform.position = new Vector3(0f, passer.transform.position.y, spot.z + 7f * receiver.TeamDirection);
        passer.Body.linearVelocity = Vector3.zero;
        // All opponents are behind the outlet, but it is still in its own half.
        foreach (var opponent in players.Where(p => p.TeamId != passer.TeamId))
            opponent.transform.position = new Vector3(-7f, opponent.transform.position.y, -20f * passer.TeamDirection);
        ball.ResetBall(spot);
        ball.Kick(Vector3.forward * other.TeamDirection, 5f, 0f, other.transform);
        ball.SetIntendedReceiver(receiver);
        other.QueueLoftedPass();
        other.QueueChipShot();
        other.QueuePass();
        ball.Claim(receiver);
        Assert.That(receiver.IsUserControlled, Is.True);
        Assert.That(ball.Owner, Is.Null, "The receiver should play the ball immediately");
        Assert.That(ball.LastKicker, Is.EqualTo(receiver.transform));
        Assert.That(ball.IntendedReceiver, Is.EqualTo(passer));
        Assert.That(ball.Velocity.y, Is.InRange(0f, 1f), "Only the final ground pass should fire");

        // Use a fresh shooter for each delivery so the previous kick lock cannot expire early.
        var supplier = receiver;
        var finishSpot = new Vector3(0f, .2f, 40f * receiver.TeamDirection);
        for (var i = 0; i < 4; i++)
        {
            var shooter = teammates[i + 2];
            shooter.transform.position = new Vector3(0f, shooter.transform.position.y, finishSpot.z);
            ball.ResetBall(finishSpot);
            ball.Kick(Vector3.right, 5f, 0f, supplier.transform);
            ball.SetIntendedReceiver(shooter);
            supplier.QueuePass();
            switch (i)
            {
                case 0: supplier.QueueLowDrivenShot(); break;
                case 1: supplier.QueueChipShot(); break;
                case 2: supplier.QueueFinesseShot(); break;
                default: supplier.QueueShot(); break;
            }
            ball.Claim(shooter);
            Assert.That(shooter.IsUserControlled, Is.True);
            Assert.That(ball.Owner, Is.Null);
            Assert.That(ball.LastKicker, Is.EqualTo(shooter.transform));
            Assert.That(ball.IntendedReceiver, Is.Null, "The shot replaces the pass");
            Assert.That(ball.Velocity.z * shooter.TeamDirection, Is.Positive);
            var lift = ball.Velocity.y / ball.Speed;
            if (i == 0) Assert.That(lift, Is.EqualTo(.02f).Within(.001f));
            if (i == 1) Assert.That(lift, Is.EqualTo(.5f).Within(.001f));
            if (i == 2) Assert.That(Mathf.Abs(ball.Body.angularVelocity.y), Is.Positive);
            if (i == 3) Assert.That(lift, Is.InRange(.09f, .12f));
            supplier = shooter;
        }
    }

    private static IEnumerator CheckPassDeflections(FootballPlayerController[] players,
        BallController ball, FootballPlayerController passer, FootballPlayerController lastCpuKicker)
    {
        var steps = Mathf.CeilToInt(.12f / Time.fixedDeltaTime);
        var receiver = players.First(p => p.TeamId == passer.TeamId && p != passer && !p.IsGoalkeeper);
        var blocker = players.First(p => p.TeamId != passer.TeamId && !p.IsGoalkeeper && p != lastCpuKicker);

        // Keep the ball away from the kickoff formation and use actual physics contacts.
        ball.ResetBall(new Vector3(30f, .16f, -4f));
        ball.Kick(Vector3.forward, 12f, -.15f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        for (var step = 0; step < steps; step++)
            yield return new WaitForFixedUpdate();
        Assert.That(ball.IntendedReceiver, Is.EqualTo(receiver), "A bounce keeps the pass active");
        Assert.That(ball.IsFree, Is.False, "The normal reclaim delay is still active");
        var receiverStart = receiver.transform.position;
        var blockerStart = blocker.transform.position;
        var passerStart = passer.transform.position;
        var runnerVelocity = receiver.Body.linearVelocity;
        ball.Body.linearVelocity = Vector3.forward * 16f;
        receiver.transform.position = ball.Position + Vector3.forward * 0.85f;
        receiver.Body.linearVelocity = Vector3.zero;
        Assert.That(receiver.CanControlLooseBall(ball), Is.False, "A driven pass needs a closer trap");
        receiver.Body.linearVelocity = Vector3.forward * 8f;
        Assert.That(receiver.CanControlLooseBall(ball), Is.True, "Match the pace of a through ball");
        receiver.Body.linearVelocity = Vector3.back * 8f;
        Assert.That(receiver.CanControlLooseBall(ball), Is.False, "Running against the pass gives no bonus");
        blocker.transform.position = ball.Position + Vector3.left * 0.4f;
        passer.transform.position = ball.Position + Vector3.right * 0.4f;
        Assert.That(blocker.CanControlLooseBall(ball), Is.True, "A defender can cut out a short pass");
        Assert.That(passer.CanControlLooseBall(ball), Is.False, "The kicker cannot reclaim early");
        receiver.transform.position = receiverStart;
        receiver.Body.linearVelocity = runnerVelocity;
        blocker.transform.position = blockerStart;
        passer.transform.position = passerStart;

        foreach (var start in new[] { new Vector3(3.72f, 1f, 51f), new Vector3(0f, 2.5f, 51f) })
        {
            ball.ResetBall(start);
            ball.Kick(Vector3.forward, 20f, 0f, passer.transform);
            ball.SetIntendedReceiver(receiver);
            for (var step = 0; step < steps; step++)
                yield return new WaitForFixedUpdate();
            Assert.That(ball.IntendedReceiver, Is.Null, "Frame rebound releases the receiver");
            Assert.That(ball.LastKicker, Is.EqualTo(passer.transform), "The frame is not a player touch");
            Assert.That(ball.Velocity.z, Is.LessThan(5f), "Ball struck the frame");
        }

        blocker.Body.position = new Vector3(30f, 0f, 0f);
        blocker.Body.linearVelocity = Vector3.zero;
        ball.ResetBall(new Vector3(30f, .85f, -2f));
        ball.Kick(Vector3.forward, 20f, 0f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        for (var step = 0; step < steps; step++)
            yield return new WaitForFixedUpdate();
        Assert.That(ball.LastKicker, Is.EqualTo(blocker.transform));
        Assert.That(ball.Owner, Is.Null);
        Assert.That(ball.IntendedReceiver, Is.Null, "Blocked passes become loose balls");
    }

    private static void CheckOffsideRebound(FootballPlayerController[] players, BallController ball,
        MatchManager3D match, FootballPlayerController shooter)
    {
        var direction = shooter.TeamDirection;
        var runner = players.First(p => p.TeamDirection == direction && !p.IsGoalkeeper && p != shooter);
        var keeper = players.Single(p => p.TeamDirection != direction && p.IsGoalkeeper);
        runner.transform.position = new Vector3(2f, runner.transform.position.y, 50f * direction);
        ball.ResetBall(new Vector3(0f, .2f, 30f * direction));
        match.RegisterPassForOffside(shooter);
        Assert.That(match.IsPendingOffside(runner), Is.True);
        Assert.That(match.IsPendingOffside(shooter), Is.False);

        ball.ResetBall(new Vector3(2f, .2f, 50f * direction));
        ball.Body.linearVelocity = Vector3.forward * (26f * direction);
        ball.Claim(keeper);
        Assert.That(ball.Owner, Is.Null);
        Assert.That(match.IsPendingOffside(runner), Is.True, "A parry preserves the original phase");

        // Place the loose rebound at the runner's feet without waiting for cooldown.
        ball.ResetBall(new Vector3(2f, .2f, 50f * direction));
        ball.SetIntendedReceiver(runner);
        runner.GetComponent<SimpleFootballAI>().enabled = true;
        runner.Body.linearVelocity = Vector3.zero;
        runner.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(Mathf.Abs(runner.Body.linearVelocity.x), Is.Positive, "Step out of the lane");
        Assert.That(match.Live, Is.True, "The flagged AI runner must leave the ball");
        Assert.That(ball.Owner, Is.Null);
        Assert.That(match.IsPendingOffside(runner), Is.True);

        shooter.transform.position = new Vector3(2f, shooter.transform.position.y, 46f * direction);
        shooter.Body.linearVelocity = Vector3.zero;
        shooter.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(shooter.Body.linearVelocity.z * direction, Is.Positive,
            "The eligible shooter should follow up despite the nearer offside runner");
        ball.Claim(keeper);
        Assert.That(ball.Owner, Is.EqualTo(keeper));
        Assert.That(match.IsPendingOffside(runner), Is.False, "A clean catch ends the phase");
    }

    private static void CheckKeeperSaves(FootballPlayerController[] players, BallController ball)
    {
        foreach (var keeper in players.Where(p => p.IsGoalkeeper))
        {
            var direction = keeper.TeamDirection;
            ball.ResetBall(new Vector3(0f, 2.2f, -36f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.True, "Penalty-area line");
            ball.ResetBall(new Vector3(0f, 2.2f, -35.95f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.True, "Ball overlaps line");
            ball.ResetBall(new Vector3(20.26f, 2.2f, -35.90f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Ball clear of box corner");
            ball.ResetBall(new Vector3(0f, 2.2f, -35f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Outside penalty area");
            ball.ResetBall(new Vector3(21f, 2.2f, -49f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Beyond side of box");
            ball.ResetBall(new Vector3(0f, 2.2f, 49f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Opposite penalty area");

            // Start a dive, then deliver a reachable shot before the action timer expires.
            var ai = keeper.GetComponent<SimpleFootballAI>();
            var previousPosition = keeper.transform.position;
            keeper.transform.position = new Vector3(0f, previousPosition.y, -50f * direction);
            ai.enabled = true;
            ball.ResetBall(new Vector3(2.5f, .2f, -44f * direction));
            ball.Body.linearVelocity = Vector3.back * (direction * 20f);
            ai.SendMessage("UpdateGoalkeeper", ball, SendMessageOptions.RequireReceiver);
            var motion = keeper.GetComponent<FootballMotionAnimator>();
            Assert.That(motion.IsDiving, Is.True, "Commit to a reachable shot");
            motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
            var rig = keeper.GetComponent<ProceduralHumanoidRig>();
            var glove = direction > 0 ? rig.RightHand : rig.LeftHand;
            Assert.That(glove.position.x, Is.GreaterThan(keeper.transform.position.x + 0.8f));
            ball.ResetBall(new Vector3(1.2f, .2f, -50f * direction));
            ball.Body.linearVelocity = Vector3.back * (direction * 6f);
            ai.SendMessage("UpdateGoalkeeper", ball, SendMessageOptions.RequireReceiver);
            Assert.That(ball.Owner, Is.EqualTo(keeper), "Diving must not disable saves");
            Assert.That(ball.IsHeldByKeeper, Is.True);
            var attacker = players.First(p => p.TeamId != keeper.TeamId && !p.IsGoalkeeper);
            ball.Steal(attacker);
            ball.Claim(attacker);
            Assert.That(ball.Owner, Is.EqualTo(keeper));
            foreach (var step in new[] { 0.05f, 0.25f, 0.4f })
            {
                motion.SendMessage("UpdatePose", step, SendMessageOptions.RequireReceiver);
                var centre = (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
                Assert.That(Vector3.Distance(ball.Body.position, centre), Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(rig.LeftHand.position, rig.RightHand.position),
                    Is.EqualTo(0.33f).Within(0.015f));
            }
            ball.Kick(Vector3.forward * direction, 12f, 0f, keeper.transform);
            Assert.That(ball.IsHeldByKeeper, Is.False);
            Assert.That(ball.Body.detectCollisions && ball.Body.useGravity, Is.True);
            Assert.That(ball.Body.position.y, Is.LessThan(0.15f));
            Assert.That(ball.Velocity.z * direction, Is.Positive);
            ai.enabled = false;
            keeper.transform.position = previousPosition;

            // Above 24 m/s the low shot must spill regardless of keeper rating.
            foreach (var side in new[] { -1, 1 })
            foreach (var lateralSpeed in new[] { -4f, 4f })
            {
                ball.ResetBall(new Vector3(2f * side, 0.2f, -50f * direction));
                ball.Body.linearVelocity = new Vector3(lateralSpeed, 0f, -26f * direction);
                ball.Claim(keeper);
                Assert.That(ball.Owner, Is.Null);
                Assert.That(ball.LastKicker, Is.EqualTo(keeper.transform));
                Assert.That(ball.IsHeldByKeeper, Is.False);
                Assert.That(ball.Velocity.x * side, Is.Positive, "Spill must go wide");
                Assert.That(ball.Velocity.z * direction, Is.Positive, "Spill must travel upfield");
                Assert.That(ball.IsFree, Is.False, "Prevent immediate reclaim");
            }
        }
    }

    private static void CheckKickoff(FootballPlayerController[] players, BallController ball, MatchManager3D match)
    {
        Assert.That(new Vector2(ball.Position.x, ball.Position.z).magnitude, Is.LessThan(0.05f));
        Assert.That(match.IsKickoffTaker(ball.Owner));
        foreach (var player in players)
        {
            var position = player.transform.position;
            Assert.That(position.z * player.TeamDirection, Is.LessThanOrEqualTo(0f));
            Assert.That(match.ShouldHoldForSetPiece(player), Is.EqualTo(player != ball.Owner));
            if (player.TeamId != ball.Owner.TeamId)
                Assert.That(new Vector2(position.x, position.z).magnitude, Is.GreaterThanOrEqualTo(9.15f));
        }
    }

    private static IEnumerator WaitForLive(MatchManager3D match)
    {
        var deadline = Time.realtimeSinceStartup + 15f;
        while (!match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.Live, "Timed out waiting for kickoff");
    }
}
