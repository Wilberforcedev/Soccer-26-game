using System.Collections;
using System.Linq;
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

    [UnityTest]
    public IEnumerator QuickMatchPlaysBallScoresAndRestarts()
    {
        var hub = Object.FindFirstObjectByType<CareerHubManager>();
        Assert.That(hub, Is.Not.Null, "Bootstrap did not start the career hub");
        root = hub.gameObject;
        hub.SendMessage("StartQuickMatch", SendMessageOptions.RequireReceiver);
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
        var ball = root.GetComponentInChildren<BallController>();
        Assert.That(ball.Body.isKinematic, Is.False);
        var screen = camera.WorldToViewportPoint(ball.Position);
        Assert.That(screen.z, Is.Positive);
        Assert.That(screen.x, Is.InRange(0f, 1f));
        Assert.That(screen.y, Is.InRange(0f, 1f));

        var taker = ball.Owner;
        Assert.That(taker, Is.Not.Null);
        Assert.That(taker.TeamId, Is.EqualTo(1));
        var origin = ball.Body.position;
        Assert.That(taker.AttemptClearance(), Is.True);
        Assert.That(ball.Owner, Is.Null);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Assert.That(Vector3.Distance(origin, ball.Body.position), Is.GreaterThan(0.1f));

        // Isolate the goal line from keeper and defender decisions.
        foreach (var ai in root.GetComponentsInChildren<SimpleFootballAI>())
            ai.enabled = false;
        ball.ResetBall(new Vector3(2.9f, 1f, 51.5f));
        Physics.SyncTransforms();
        yield return null;
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.Zero);
        ball.Kick(Vector3.forward, 15f, 0f, taker.transform);
        var deadline = Time.realtimeSinceStartup + 5f;
        while (match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.Live, Is.False, "Goal did not stop play");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.EqualTo(1));
        yield return WaitForLive(match);
        Assert.That(ball.Owner, Is.Not.Null);
        Assert.That(ball.Owner.TeamId, Is.EqualTo(-1));
        Assert.That(ball.Position.magnitude, Is.LessThan(1.5f));
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.EqualTo(1));
    }

    private static IEnumerator WaitForLive(MatchManager3D match)
    {
        var deadline = Time.realtimeSinceStartup + 15f;
        while (!match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.Live, "Timed out waiting for kickoff");
    }
}
