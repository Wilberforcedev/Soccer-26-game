using FC2026.Gameplay;

namespace WorldDeterminism.Tests;

public sealed class PitchBoundaryTests
{
    [Theory]
    [InlineData(5f)]
    [InlineData(8f)]
    [InlineData(11f)]
    [InlineData(16f)]
    [InlineData(20f)]
    public void ShotsThatLandBeforeTheLineRemainOnTarget(float metres)
    {
        foreach (var side in new[] { -1, 1 })
        {
            var distance = metres - 0.1f;
            var speed = 24.3f * (0.92f + 0.15f * distance / 36f);
            foreach (var lift in new[] { 0.02f, 0.085f + distance * 0.0014f })
            {
                var vz = side * speed * MathF.Sqrt(1f - lift * lift);
                var flight = new ShotFlight((0f, 0.14f, side * (52.5f - metres)),
                    (0f, speed * lift, vz), 0.11f, -9.81f);
                Assert.True(flight.TryAtGoal(side, out _));
            }
        }
    }

    [Theory]
    [InlineData(3.56f, 0f, 0f, 20f, 0.11f, false)]
    [InlineData(3.54f, 0f, 0f, 20f, 0.11f, true)]
    [InlineData(3.54f, 0f, 0f, 20f, 0.15f, false)]
    [InlineData(0f, 7f, 0f, 20f, 0.11f, false)]
    [InlineData(0f, 0f, 9f, 20f, 0.11f, false)]
    [InlineData(0f, 0f, 0f, -20f, 0.11f, false)]
    [InlineData(0f, 0f, 0f, 0f, 0.11f, false)]
    public void ProjectionChecksDirectionPostsAndCrossbar(
        float x, float vx, float vy, float vz, float radius, bool expected)
    {
        var flight = new ShotFlight((x, 0.14f, 41.5f), (vx, vy, vz), radius, -9.81f);
        Assert.Equal(expected, flight.TryAtGoal(1, out _));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void WholeBallMustClearLine(float sign)
    {
        // At this centre position the trailing edge still touches the line. The next millimetre clears it.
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

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void KeeperTracksRollingShotsAtTheWholeBallCrossing(int direction)
    {
        // A lateral shot reaches the scoring plane in half a second, after landing.
        var start = (1f, .14f, direction * 42.61f);
        var flight = new ShotFlight(start, (4f, 0f, direction * 20f), .11f, -9.81f);
        Assert.True(flight.TryAtGoal(direction, out var goal));
        Assert.InRange(goal.time, .4999f, .5001f);
        Assert.InRange(goal.x, 2.999f, 3.001f);
        Assert.Equal(.11f, goal.height);
        foreach (var (vx, vy, vz) in new[] { (6f, 0f, 20f), (0f, 8f, 20f), (0f, 0f, -20f) })
        {
            var miss = new ShotFlight(start, (vx, vy, direction * vz), .11f, -9.81f);
            Assert.False(miss.TryAtGoal(direction, out _));
        }
    }

    [Theory]
    [InlineData(1f, -1f, -3f)]
    [InlineData(-1f, 1f, 3f)]
    [InlineData(1f, -0.5f, -2.25f)]
    [InlineData(-1f, 0.2f, -2.6f)]
    [InlineData(1f, 0f, 2.6f)]
    public void ShotSteeringOverridesAssistanceOutsideDeadZone(float side, float aim, float expected)
    {
        Assert.Equal(expected, PitchBoundary.ShotTargetX(side, aim));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void DiagonalShotReachesKeeperBeforeCrossingTheGoalLine(int direction)
    {
        var flight = new ShotFlight((-6f, .2f, direction * 42.61f), (16f, 0f, direction * 20f), .11f, -9.81f);
        Assert.True(flight.TryAtGoal(direction, out var goal));
        Assert.True(flight.TryAtDepth(direction * 49.61f, out var save));
        Assert.InRange(goal.x, 1.999f, 2.001f);
        Assert.InRange(save.x, -.401f, -.399f);
        Assert.True(save.time < goal.time);
        Assert.False(flight.TryAtDepth(direction * 41f, out _));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, 1)]
    [InlineData(-1, -1)]
    public void FinesseCanBendInsideAPostOrCurlWide(int direction, int side)
    {
        var velocity = (0f, 3f, 20f * direction);
        var spin = 7f * side * direction;
        var curlingIn = new ShotFlight((4f * side, .2f, 39f * direction), velocity, .11f, -9.81f, -spin);
        var curlingOut = new ShotFlight((3f * side, .2f, 39f * direction), velocity, .11f, -9.81f, spin);
        Assert.True(curlingIn.TryAtGoal(direction, out var goal));
        Assert.False(curlingOut.TryAtGoal(direction, out _));
        Assert.InRange(side * goal.x, 3.1f, 3.3f);

        // The ball is still outside the upright at the keeper's depth.
        Assert.True(curlingIn.TryAtDepth(48f * direction, out var save));
        Assert.InRange(side * save.x, 3.56f, 3.75f);
        Assert.InRange(save.height, .53f, .6f);
        Assert.True(save.time < goal.time);
    }

    [Theory]
    [InlineData(1f, 8f)]
    [InlineData(-.25f, 8f)]
    [InlineData(.125f, 4f)]
    [InlineData(-.125f, 4f)]
    [InlineData(0f, 0f)]
    public void ShotsAcrossGoalUseLessCurlNearTheByline(float forward, float expected)
    {
        Assert.Equal(expected, ShotFlight.FinesseSpin(8f, forward));
        Assert.Equal(-expected, ShotFlight.FinesseSpin(-8f, forward));
    }

    [Fact]
    public void ASpinningRollBendsLessThanAnAirborneShot()
    {
        var start = (0f, .115f, 42.61f);
        var ground = new ShotFlight(start, (0f, 0f, 20f), .11f, -9.81f, 7f);
        var air = new ShotFlight(start, (0f, 3f, 20f), .11f, -9.81f, 7f);
        Assert.True(ground.TryAtGoal(1, out var roll));
        Assert.True(air.TryAtGoal(1, out var curl));
        Assert.InRange(roll.x, .03f, .06f);
        Assert.Equal(.11f, roll.height);
        Assert.InRange(curl.x, .4f, .5f);
    }

    [Fact]
    public void AShotTurningBackCannotReachTheKeeperOrGoal()
    {
        var flight = new ShotFlight((-3f, 1f, 50f), (25f, 1f, .5f), .11f, -9.81f, 7f);
        Assert.False(flight.TryAtDepth(51f, out _));
        Assert.False(flight.TryAtGoal(1, out _));
    }

    [Fact]
    public void FastShotUsesHeightAndWidthAtCrossing()
    {
        // The shot ends high and wide but passes inside both limits at the scoring plane.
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
        Assert.Equal(PitchExit.Touchline, PitchBoundary.Classify(34 * side, 1, 52 * end,
            35 * side, 1, 53 * end, .11f, out var z));
        Assert.InRange(z * end, 52.10f, 52.12f);
        Assert.Equal(PitchExit.GoalLine, PitchBoundary.Classify(33 * side, 1, 52.5f * end,
            35 * side, 1, 53 * end, .11f, out _));
    }
}
