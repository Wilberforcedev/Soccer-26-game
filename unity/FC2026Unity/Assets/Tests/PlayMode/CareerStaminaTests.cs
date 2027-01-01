using System.Reflection;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed class CareerStaminaTests
{
    [TestCase(70)]
    [TestCase(92)]
    public void SprintAndRecoveryRespectFitnessAfterChangingEnds(int fitness)
    {
        var root = new GameObject("Fitness test");
        try
        {
            var controller = root.AddComponent<FootballPlayerController>();
            controller.Configure(PlayerRole.Midfielder, Vector3.zero, 1, default, fitness);
            float limit = fitness / 100f;
            Assert.That(controller.Stamina01, Is.EqualTo(limit).Within(.0001f));

            var tick = typeof(FootballPlayerController).GetMethod("UpdateStamina",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(tick);
            tick.Invoke(controller, new object[] { true, 9f });
            float afterSprint = controller.Stamina01;
            Assert.That(afterSprint, Is.LessThan(limit));
            // The sprint cost survives half-time. Later recovery should stop at the player's starting fitness.
            controller.FlipSides();
            Assert.That(controller.Stamina01, Is.EqualTo(afterSprint));

            for (int i = 0; i < 10; i++)
                tick.Invoke(controller, new object[] { false, 0f });
            Assert.That(controller.Stamina01, Is.EqualTo(limit).Within(.0001f));

            controller.Configure(PlayerRole.Midfielder, Vector3.zero, -1, default);
            Assert.That(controller.Stamina01, Is.EqualTo(1f));
        }
        finally
        {
            Object.Destroy(root);
        }
    }
}
