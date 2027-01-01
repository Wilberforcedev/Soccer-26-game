using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class ArenaBoundaryTests
    {
        [TestCase(1f, ArenaExit.HomeGoal)]
        [TestCase(-1f, ArenaExit.AwayGoal)]
        public void RollingBallMustFullyClearTheGoalLineOnce(float end, ArenaExit goal)
        {
            var height = ArenaBoundary.GroundY + ArenaBoundary.BallRadius;
            var onLine = new Vector3(0f, height, end * ArenaBoundary.HalfLength);
            var touching = onLine + new Vector3(0f, 0f, end * ArenaBoundary.BallRadius);
            var clear = touching + new Vector3(0f, 0f, end * .001f);

            Assert.That(ArenaBoundary.Classify(onLine, touching), Is.EqualTo(ArenaExit.None));
            Assert.That(ArenaBoundary.Classify(touching, clear), Is.EqualTo(goal));
            Assert.That(ArenaBoundary.Classify(clear, clear), Is.EqualTo(ArenaExit.None));
            Assert.That(ArenaBoundary.Classify(clear, onLine), Is.EqualTo(ArenaExit.None));
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void TouchlinesAlsoRequireTheWholeBallToCross(float side)
        {
            var touching = new Vector3(side * (ArenaBoundary.HalfWidth + ArenaBoundary.BallRadius), 1f, 5f);
            var clear = touching + new Vector3(side * .001f, 0f, 0f);
            Assert.That(ArenaBoundary.Classify(Vector3.zero, touching), Is.EqualTo(ArenaExit.None));
            Assert.That(ArenaBoundary.Classify(touching, clear), Is.EqualTo(ArenaExit.Out));
        }

        [TestCase(3.43f, 1f, ArenaExit.HomeGoal)]
        [TestCase(3.44f, 1f, ArenaExit.Out)]
        [TestCase(-3.44f, 1f, ArenaExit.Out)]
        [TestCase(0f, 2.30f, ArenaExit.HomeGoal)]
        [TestCase(0f, 2.31f, ArenaExit.Out)]
        [TestCase(0f, 0f, ArenaExit.Out)]
        public void BallMustFitBetweenThePostsAndUnderTheBar(float x, float y, ArenaExit expected)
        {
            var result = ArenaBoundary.Classify(new Vector3(x, y, 52f), new Vector3(x, y, 53f));
            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public void FastShotsUseTheCrossingPointEvenWhenTheFinalPositionSuggestsOtherwise()
        {
            // The rising shot clears the line before it climbs above the bar. The falling
            // shot drops below the bar only after it has crossed the opposite line.
            var rising = ArenaBoundary.Classify(new Vector3(3f, 2f, 52f), new Vector3(4f, 2.6f, 54f));
            var falling = ArenaBoundary.Classify(new Vector3(0f, 3f, -52f), new Vector3(0f, 2f, -54f));
            Assert.That(rising, Is.EqualTo(ArenaExit.HomeGoal));
            Assert.That(falling, Is.EqualTo(ArenaExit.Out));
        }
    }
}
