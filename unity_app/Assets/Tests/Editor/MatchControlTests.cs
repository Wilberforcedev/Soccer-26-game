using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class MatchControlTests
    {
        private GameObject playerObject;
        private GameObject ballObject;
        private FootballerController footballer;

        [SetUp]
        public void SetUp()
        {
            playerObject = new GameObject("Test player");
            footballer = playerObject.AddComponent<FootballerController>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(playerObject);
            if (ballObject != null)
                Object.DestroyImmediate(ballObject);
        }

        [Test]
        public void AssigningInputGivesThePlayerControl()
        {
            var input = playerObject.AddComponent<MobileInputController>();
            var player = new PlayerData { position = PlayerPosition.ST };
            footballer.Initialize(player, input);
            Assert.That(footballer.IsUserControlled, Is.True);

            footballer.Initialize(player);
            Assert.That(footballer.IsUserControlled, Is.False);
        }

        [Test]
        public void RuntimeAIUsesTheFootballerOnItsOwnObjectAndYieldsToTheUser()
        {
            ballObject = new GameObject("Test ball");
            var ball = ballObject.AddComponent<BallController>();
            footballer.Initialize(new PlayerData());
            // Add the AI at runtime with no inspector reference, as the arena builder
            // does. It must find the same footballer that receives user input.
            var ai = playerObject.AddComponent<TacticalAI>();
            ai.Initialize(ball, Vector3.zero);

            Assert.That(ai.CanMove, Is.True);
            footballer.IsUserControlled = true;
            Assert.That(ai.CanMove, Is.False);
        }
    }
}
