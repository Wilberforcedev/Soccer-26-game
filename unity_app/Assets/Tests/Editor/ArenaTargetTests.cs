using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class ArenaTargetTests
    {
        private readonly List<FootballerController> team = new();

        private FootballerController Player(float x, float z, bool keeper = false)
        {
            var player = new GameObject("Teammate").AddComponent<FootballerController>();
            player.transform.position = new Vector3(x, 1, z);
            player.Initialize(new PlayerData { isGoalkeeper = keeper });
            team.Add(player);
            return player;
        }

        [TearDown]
        public void ClearTeam()
        {
            foreach (var player in team)
                Object.DestroyImmediate(player.gameObject);
            team.Clear();
        }

        [Test]
        public void AimingAtTheWingChoosesThatLaneOverANearerTeammate()
        {
            var passer = Player(0, 0);
            var shortOption = Player(0, 6);
            var winger = Player(-14, 3);
            Assert.That(ArenaTargets.PassReceiver(team, passer, new Vector2(-1, 0)), Is.SameAs(winger));
            Assert.That(ArenaTargets.PassReceiver(team, passer, Vector2.zero), Is.SameAs(shortOption));
        }

        [Test]
        public void NoPassIsAvailableWhenOnlyThePasserAndDistantTeammatesRemain()
        {
            var passer = Player(0, 0);
            Player(0, 42);
            Assert.That(ArenaTargets.PassReceiver(team, passer, Vector2.up), Is.Null);
        }

        [Test]
        public void SwitchCanSkipTheCurrentPlayerAndLeavesTheKeeperInGoal()
        {
            var current = Player(1, -40);
            // Put the keeper directly under the ball so distance alone would select
            // the wrong player on both switches.
            Player(0, -40, true);
            var defender = Player(4, -38);
            var ball = new Vector3(0, .3f, -40);
            Assert.That(ArenaTargets.ClosestOutfielder(team, ball), Is.SameAs(current));
            Assert.That(ArenaTargets.ClosestOutfielder(team, ball, current), Is.SameAs(defender));
        }

        [TestCase(-2f, true)]
        [TestCase(0f, true)]
        [TestCase(2f, false)]
        public void ShotAimStaysInsideTheSelectedGoal(float aim, bool home)
        {
            var target = ArenaTargets.ShotTarget(aim, home);
            Assert.That(target.z, Is.EqualTo(home ? ArenaBoundary.HalfLength : -ArenaBoundary.HalfLength));
            Assert.That(Mathf.Abs(target.x) + ArenaBoundary.BallRadius, Is.LessThan(ArenaBoundary.GoalHalfWidth));
            Assert.That(target.x * aim, Is.GreaterThanOrEqualTo(0));
        }
    }
}
