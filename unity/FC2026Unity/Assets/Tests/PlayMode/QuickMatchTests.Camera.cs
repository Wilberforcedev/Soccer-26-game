using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed partial class QuickMatchTests
{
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
        // The radar uses GUI coordinates, where moving north decreases y and ball height has no effect.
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
                            // Reset between positions so camera smoothing cannot carry over from the previous wing.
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
}
