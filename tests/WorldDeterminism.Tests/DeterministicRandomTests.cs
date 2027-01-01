using FC2026.World;

namespace WorldDeterminism.Tests;

public sealed class DeterministicRandomTests
{
    [Fact]
    public void SameSeedProducesSameSequence()
    {
        var first = new DeterministicRandom(123456u);
        var second = new DeterministicRandom(123456u);

        for (var i = 0; i < 1000; i++)
            Assert.Equal(first.NextUInt(), second.NextUInt());
    }

    [Fact]
    public void ZeroSeedUsesStableNonZeroFallback()
    {
        var zeroSeed = new DeterministicRandom(0u);
        // Pin the fallback seed so a change to worlds generated with seed zero fails on the first differing draw.
        var fallbackSeed = new DeterministicRandom(0x9E3779B9u);

        for (var i = 0; i < 100; i++)
            Assert.Equal(zeroSeed.NextUInt(), fallbackSeed.NextUInt());
    }

    [Fact]
    public void RangeAlwaysReturnsValueInsideHalfOpenInterval()
    {
        var random = new DeterministicRandom(42u);

        for (var i = 0; i < 10000; i++)
        {
            var value = random.Range(-7, 13);
            Assert.InRange(value, -7, 12);
        }
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(9, 3)]
    public void InvalidRangeReturnsMinimum(int minimum, int maximum)
    {
        var random = new DeterministicRandom(7u);
        Assert.Equal(minimum, random.Range(minimum, maximum));
    }

    [Fact]
    public void PickSelectsAnElementFromTheInput()
    {
        var random = new DeterministicRandom(99u);
        var values = new[] { "GK", "DF", "MF", "FW" };

        for (var i = 0; i < 100; i++)
            Assert.Contains(random.Pick(values), values);
    }

    [Fact]
    public void PickRejectsNullArray()
    {
        var random = new DeterministicRandom(1u);
        Assert.Throws<ArgumentException>(() => random.Pick<string>(null!));
    }

    [Fact]
    public void PickRejectsEmptyArray()
    {
        var random = new DeterministicRandom(1u);
        Assert.Throws<ArgumentException>(() => random.Pick(Array.Empty<int>()));
    }

    [Fact]
    public void WorldHashIsStableAndHandlesNull()
    {
        Assert.Equal(WorldHash.Combine("kampala_city"), WorldHash.Combine("kampala_city"));
        Assert.Equal(0u, WorldHash.Combine(null));
    }

    [Fact]
    public void IndexHandlesEmptyCollectionsAndStaysInBounds()
    {
        Assert.Equal(0, WorldHash.Index("league", 0));
        Assert.Equal(0, WorldHash.Index("league", -4));

        for (var i = 0; i < 100; i++)
            Assert.InRange(WorldHash.Index("league-" + i, 18), 0, 17);
    }
}
