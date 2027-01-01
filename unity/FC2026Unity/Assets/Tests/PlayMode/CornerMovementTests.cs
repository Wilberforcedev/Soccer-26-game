using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed class CornerMovementTests
{
    [Test]
    public void SteeringSetsVelocityWithoutMovingTheBodyBeforePhysics()
    {
        var runner = new GameObject("Corner runner");
        try
        {
            var player = runner.AddComponent<FootballPlayerController>();
            var start = new Vector3(0f, 1f, 42f);
            player.Body.position = start;
            player.MoveCornerRunner(Vector2.up, true, false);

            Assert.That(player.Body.linearVelocity.z, Is.Positive);
            Assert.That(player.Body.position, Is.EqualTo(start), "Only physics should advance the runner");
        }
        finally
        {
            Object.Destroy(runner);
        }
    }

    // Simulate the position change Unity applies after FixedUpdate.
    [TestCase(0.02f)]
    [TestCase(0.01f)]
    public void RunningAtPaceCoversTheSameDistanceAtDifferentPhysicsRates(float step)
    {
        var position = new Vector3(0f, 0f, 35f);
        var velocity = Vector3.forward * 8f;
        for (var tick = 0; tick < Mathf.RoundToInt(1f / step); tick++)
        {
            velocity = FootballPlayerController.CornerRunVelocity(position, velocity, Vector3.forward * 8f, 21f, step);
            position += velocity * step;
        }

        Assert.That(position.z, Is.EqualTo(43f).Within(0.001f));
    }

    [TestCase(1f, 1f)]
    [TestCase(1f, -1f)]
    [TestCase(-1f, 1f)]
    [TestCase(-1f, -1f)]
    public void BrakingNearEitherCornerKeepsTheRunnerInside(float side, float end)
    {
        var position = new Vector3(side * 32.46f, 0f, end * 51.43f);
        var velocity = new Vector3(side * 5f, -1.5f, end * 6f);
        var next = FootballPlayerController.CornerRunVelocity(position, velocity, Vector3.zero, 18f, 0.02f);
        var after = position + next * 0.02f;

        Assert.That(after.x, Is.EqualTo(side * 32.5f).Within(0.0001f));
        Assert.That(after.z, Is.EqualTo(end * 51.5f).Within(0.0001f));
        Assert.That(next.y, Is.EqualTo(velocity.y));
    }

    [Test]
    public void HittingTheSidelineStillAllowsMovementAlongIt()
    {
        var velocity = new Vector3(4f, 0f, -5f);
        var next = FootballPlayerController.CornerRunVelocity(
            new Vector3(32.5f, 0f, 42f), velocity, velocity, 21f, 0.02f);

        Assert.That(next, Is.EqualTo(Vector3.back * 5f));
    }

    [Test]
    public void ContactAcrossTheLineAllowsAControlledReturn()
    {
        var position = new Vector3(-33f, 0f, 39f);
        var stopped = FootballPlayerController.CornerRunVelocity(
            position, Vector3.left * 2f, Vector3.zero, 20f, 0.02f);
        var returning = FootballPlayerController.CornerRunVelocity(
            position, stopped, Vector3.right * 7f, 20f, 0.02f);

        Assert.That(stopped, Is.EqualTo(Vector3.zero));
        Assert.That(returning.x, Is.EqualTo(0.4f).Within(0.0001f));
    }
}
