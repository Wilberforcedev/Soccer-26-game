using System.Collections.Generic;
using System.Reflection;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class FootballAIDecisionTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();

        private FootballPlayerController Player(string name, int team, float x)
        {
            var go = new GameObject(name);
            objects.Add(go);
            go.transform.position = new Vector3(x, 0f, 0f);
            var player = go.AddComponent<FootballPlayerController>();
            player.Configure(PlayerRole.Midfielder, go.transform.position, team, default);
            var ai = go.AddComponent<SimpleFootballAI>();
            ai.Configure(go.transform.position, team, PlayerRole.Midfielder);
            return player;
        }

        private BallController Ball(FootballPlayerController owner)
        {
            var go = new GameObject("Test ball");
            objects.Add(go);
            var ball = go.AddComponent<BallController>();
            typeof(BallController).GetField("owner", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(ball, owner);
            return ball;
        }

        private static void SetPresser(FootballPlayerController player)
        {
            typeof(FootballPlayerController).GetProperty("SecondaryPressPlayer")
                .GetSetMethod(true).Invoke(null, new object[] { player });
        }

        private static bool IsClosest(FootballPlayerController player)
        {
            return (bool)typeof(SimpleFootballAI)
                .GetMethod("IsClosestToBall", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(player.GetComponent<SimpleFootballAI>(), new object[] { Vector3.zero });
        }

        [TearDown]
        public void TearDown()
        {
            SetPresser(null);
            for (var i = objects.Count - 1; i >= 0; i--)
                Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void HeldPressDoesNotSuppressLooseBallPursuit()
        {
            var nearest = Player("Nearest", 1, 1f);
            var presser = Player("Presser", 1, 8f);
            Ball(null);
            SetPresser(presser);
            Assert.That(IsClosest(nearest), Is.True);
            Assert.That(IsClosest(presser), Is.False);
        }

        [Test]
        public void HeldPressReplacesNormalPresserAgainstOpponentPossession()
        {
            var nearest = Player("Nearest", 1, 1f);
            var presser = Player("Presser", 1, 8f);
            var opponent = Player("Opponent", -1, 0f);
            Ball(opponent);
            SetPresser(presser);
            Assert.That(IsClosest(nearest), Is.False);
        }

        [Test]
        public void PressCommandDoesNotSuppressOpposingTeam()
        {
            var nearest = Player("Nearest opponent", -1, 1f);
            var presser = Player("Presser", 1, 8f);
            Ball(presser);
            SetPresser(presser);
            Assert.That(IsClosest(nearest), Is.True);
        }

        [TestCase(20f, 50f, 52.5f, false)]
        [TestCase(-20f, 50f, 52.5f, false)]
        [TestCase(20f, -50f, -52.5f, false)]
        [TestCase(2f, 52f, 52.5f, true)]
        [TestCase(10f, 40f, 52.5f, true)]
        public void ShootingAngleRespectsWidthAndAttackDirection(float x, float z, float goalZ, bool expected)
        {
            var result = (bool)typeof(SimpleFootballAI)
                .GetMethod("HasViableShotAngle", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { new Vector3(x, 0f, z), goalZ });
            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
