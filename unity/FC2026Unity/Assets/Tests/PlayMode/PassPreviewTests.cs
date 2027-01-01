using System.Collections;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class PassPreviewTests
{
    private GameObject root;
    private BallController ball;
    private FootballPlayerController passer;
    private Random.State randomState;

    [SetUp]
    public void SetUp()
    {
        randomState = Random.state;
        root = new GameObject("Pass preview");
        var ballObject = new GameObject("Ball");
        ballObject.transform.SetParent(root.transform);
        ball = ballObject.AddComponent<BallController>();
        passer = PlayerAt(0f, 0f);
        passer.SetUserControlled(true);
        ball.ForcePossession(passer);
    }

    [UnityTearDown]
    public IEnumerator CleanUp()
    {
        Random.state = randomState;
        Object.Destroy(root);
        yield return null;
    }

    private FootballPlayerController PlayerAt(float x, float z, int direction = 1)
    {
        var player = new GameObject("Player");
        player.transform.SetParent(root.transform);
        player.transform.position = new Vector3(x, 0f, z);
        var controller = player.AddComponent<FootballPlayerController>();
        controller.Configure(PlayerRole.Midfielder, player.transform.position, direction, default);
        controller.SetUserControlled(false);
        return controller;
    }

    [Test]
    public void TakingPossessionEndsTheThrowInAndClearsTheIntendedReceiver()
    {
        var receiver = PlayerAt(4f, 8f);
        ball.ThrowIn(Vector3.forward, 10f, 0.25f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        Assert.That(ball.IsDirectThrowInDelivery, Is.True);
        Assert.That(ball.IntendedReceiver, Is.SameAs(receiver));

        ball.ForcePossession(receiver);

        Assert.That(ball.Owner, Is.SameAs(receiver));
        Assert.That(ball.IntendedReceiver, Is.Null);
        Assert.That(ball.IsDirectThrowInDelivery, Is.False);
    }

    [Test]
    public void ChangingAimUpdatesThePreviewWithoutKickingOrConsumingRandomness()
    {
        var left = PlayerAt(-10f, 6f);
        var right = PlayerAt(10f, 6f);
        // Take the random state after setup so only target previews can affect the comparison.
        var before = Random.state;
        Assert.That(passer.PreviewPassTarget(false, Vector2.left), Is.SameAs(left));
        Assert.That(passer.PreviewPassTarget(false, Vector2.right), Is.SameAs(right));
        Assert.That(Random.state, Is.EqualTo(before));
        Assert.That(ball.Owner, Is.SameAs(passer));
        Assert.That(ball.IntendedReceiver, Is.Null);
        Assert.That(ball.Velocity, Is.EqualTo(Vector3.zero));

        Assert.That(passer.AttemptPass(false, aimOverride: Vector2.right), Is.True);
        Assert.That(ball.IntendedReceiver, Is.SameAs(right));
        Assert.That(passer.PreviewPassTarget(false, Vector2.left), Is.Null);
        Assert.That(ball.IntendedReceiver, Is.SameAs(right));
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void LongOutletNeedsALobAndAnOnsideRunnerAtEitherEnd(int direction)
    {
        var runner = PlayerAt(0f, 29f * direction);
        PlayerAt(8f, 37f * direction, -1);
        var defender = PlayerAt(-6f, 26f * direction, -1);
        if (direction < 0)
            foreach (var player in root.GetComponentsInChildren<FootballPlayerController>())
                player.FlipSides();
        var aim = Vector2.up * direction;
        Assert.That(passer.PreviewPassTarget(true, aim), Is.Null, "Runner is offside");

        // Moving the second-last defender past the runner changes offside status without altering pass distance.
        defender.transform.position = new Vector3(-6f, 0f, 31f * direction);
        Assert.That(passer.PreviewPassTarget(false, aim), Is.Null, "Outside ground pass range");
        Assert.That(passer.PreviewPassTarget(true, aim), Is.SameAs(runner));
        Assert.That(passer.AttemptPass(false, true, aimOverride: aim), Is.True);
        Assert.That(ball.IntendedReceiver, Is.SameAs(runner));
    }
}
