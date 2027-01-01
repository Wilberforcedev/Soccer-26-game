using System;
using FC2026.Gameplay;
using FC2026.World;
using NUnit.Framework;

namespace FC2026.Tests
{
    public sealed class WorldRandomTests
    {
        [Test]
        public void SameSeedProducesSameSequence()
        {
            var first = new DeterministicRandom(2027);
            var second = new DeterministicRandom(2027);

            for (var i = 0; i < 128; i++)
                Assert.AreEqual(first.NextUInt(), second.NextUInt(), "Sequence diverged at index " + i);
        }

        [Test]
        public void ZeroSeedUsesStableNonZeroSequence()
        {
            var first = new DeterministicRandom(0);
            var second = new DeterministicRandom(0);

            for (var i = 0; i < 32; i++)
                Assert.AreEqual(first.NextUInt(), second.NextUInt());
        }

        [Test]
        public void RangeAlwaysStaysWithinHalfOpenInterval()
        {
            var random = new DeterministicRandom(71);

            for (var i = 0; i < 512; i++)
            {
                var value = random.Range(-4, 9);
                Assert.That(value, Is.GreaterThanOrEqualTo(-4));
                Assert.That(value, Is.LessThan(9));
            }
        }

        [Test]
        public void EmptyRangeReturnsItsLowerBound()
        {
            var random = new DeterministicRandom(5);

            Assert.AreEqual(12, random.Range(12, 12));
            Assert.AreEqual(12, random.Range(12, 3));
        }

        [Test]
        public void RangeHandlesFullSignedIntegerIntervalWithoutOverflow()
        {
            var random = new DeterministicRandom(2027);

            // Both endpoints fit in an int, but subtracting them in signed 32-bit arithmetic would overflow.
            for (var i = 0; i < 512; i++)
            {
                var value = random.Range(int.MinValue, int.MaxValue);
                Assert.That(value, Is.GreaterThanOrEqualTo(int.MinValue));
                Assert.That(value, Is.LessThan(int.MaxValue));
            }
        }

        [Test]
        public void Value01AlwaysStaysInZeroToOneExclusive()
        {
            var random = new DeterministicRandom(404);

            for (var i = 0; i < 512; i++)
            {
                var value = random.Value01;
                Assert.That(value, Is.GreaterThanOrEqualTo(0f));
                Assert.That(value, Is.LessThan(1f));
            }
        }

        [Test]
        public void PickRejectsNullAndEmptyArrays()
        {
            var random = new DeterministicRandom(9);

            Assert.Throws<ArgumentException>(() => random.Pick<string>(null));
            Assert.Throws<ArgumentException>(() => random.Pick(Array.Empty<string>()));
        }

        [Test]
        public void PickReturnsAnElementFromTheProvidedArray()
        {
            var values = new[] { "Kampala", "Nairobi", "Kigali" };
            var random = new DeterministicRandom(101);

            for (var i = 0; i < 64; i++)
                CollectionAssert.Contains(values, random.Pick(values));
        }

        [Test]
        public void WorldHashIsStableAndSaltSensitive()
        {
            Assert.AreEqual(WorldHash.Combine("Soccer27"), WorldHash.Combine("Soccer27"));
            Assert.AreNotEqual(WorldHash.Combine("Soccer27", 1), WorldHash.Combine("Soccer27", 2));
            Assert.AreEqual(0, WorldHash.Index("club", 0));
        }
    }

    public sealed class WorldSimulationTests
    {
        [Test]
        public void SameFixtureAndSeedProduceSameScoreline()
        {
            var home = new WorldClub { Id = "home", Strength = 4 };
            var away = new WorldClub { Id = "away", Strength = 3 };

            var first = WorldSimulation.Simulate(home, away, 2027);
            var second = WorldSimulation.Simulate(home, away, 2027);

            Assert.AreEqual(first.HomeGoals, second.HomeGoals);
            Assert.AreEqual(first.AwayGoals, second.AwayGoals);
        }

        [Test]
        public void SimulationHandlesMissingClubsSafely()
        {
            var result = WorldSimulation.Simulate(null, new WorldClub { Id = "away", Strength = 3 }, 7);

            Assert.AreEqual(0, result.HomeGoals);
            Assert.AreEqual(0, result.AwayGoals);
        }

        [Test]
        public void SimulatedScorelineStaysWithinConfiguredGoalCap()
        {
            var home = new WorldClub { Id = "home", Strength = int.MaxValue };
            var away = new WorldClub { Id = "away", Strength = int.MinValue };

            var result = WorldSimulation.Simulate(home, away, 99);

            Assert.That(result.HomeGoals, Is.InRange(0, 7));
            Assert.That(result.AwayGoals, Is.InRange(0, 7));
        }
    }

    public sealed class PlayerPlayStylesTests
    {
        [Test]
        public void RatingsAssignExpectedPlayStyles()
        {
            var styles = PlayerPlayStyles.FromRatings(
                1.02f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f);

            Assert.IsTrue(styles.Has(PlayerPlayStyle.Rapid));
            Assert.IsTrue(styles.Has(PlayerPlayStyle.Technical));
            Assert.IsTrue(styles.Has(PlayerPlayStyle.FinesseShot));
            Assert.IsTrue(styles.Has(PlayerPlayStyle.Intercept));
            Assert.IsTrue(styles.Has(PlayerPlayStyle.Aerial));
            Assert.IsTrue(styles.Has(PlayerPlayStyle.PingedPass));
        }

        [Test]
        public void LowRatingsDoNotAssignSpecialties()
        {
            var styles = PlayerPlayStyles.FromRatings(
                0.9f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f, 0.4f);

            Assert.AreEqual(PlayerPlayStyle.None, styles);
            Assert.AreEqual(string.Empty, styles.ToDisplayNames());
        }

        [Test]
        public void DisplayNamesIncludeOnlyAssignedStyles()
        {
            var styles = PlayerPlayStyle.Rapid | PlayerPlayStyle.PingedPass;

            Assert.AreEqual("Rapid · Pinged Pass", styles.ToDisplayNames());
        }
    }
}
