using FC2026.Gameplay;

namespace WorldDeterminism.Tests;

public sealed class PitchBoundaryTests
{
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void WholeBallMustClearLine(float sign)
    {
        var limit = 52.5f + 0.11f;
        Assert.Equal(PitchExit.InPlay, PitchBoundary.Classify(0, 1, sign * 52, 0, 1, sign * limit, .11f, out _));
        Assert.Equal(PitchExit.Goal, PitchBoundary.Classify(0, 1, sign * limit, 0, 1, sign * (limit + .001f), .11f, out _));
    }

    [Theory]
    [InlineData(3.54f, 1f, true)]
    [InlineData(-3.56f, 1f, false)]
    [InlineData(0f, 2.34f, false)]
    [InlineData(0f, 2.32f, true)]
    [InlineData(0f, .11f, true)]
    public void OpeningAccountsForBallSize(float x, float y, bool scores)
    {
        Assert.Equal(scores ? PitchExit.Goal : PitchExit.GoalLine,
            PitchBoundary.Classify(x, y, 52, x, y, 53, .11f, out _));
    }

    [Fact]
    public void FastShotUsesHeightAndWidthAtCrossing()
    {
        var result = PitchBoundary.Classify(3, 2, 52, 4, 2.6f, 54, .11f, out var x);
        Assert.Equal(PitchExit.Goal, result);
        Assert.InRange(x, 3.30f, 3.31f);
    }

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(-1f, 1f)]
    [InlineData(1f, -1f)]
    [InlineData(-1f, -1f)]
    public void FirstExitWinsAtEveryCorner(float side, float end)
    {
        Assert.Equal(PitchExit.Touchline, PitchBoundary.Classify(34*side, 1, 52*end,
            35*side, 1, 53*end, .11f, out var z));
        Assert.InRange(z*end, 52.10f, 52.12f);
        Assert.Equal(PitchExit.GoalLine, PitchBoundary.Classify(33*side, 1, 52.5f*end,
            35*side, 1, 53*end, .11f, out _));
    }
}
