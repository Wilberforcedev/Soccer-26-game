using FC2026.Core;

public class MatchGoalLogTests
{
    private readonly MatchGoalLog log = new();
    private readonly GoalPlayer striker = new(1, 9, "Kato", 10, 2);
    private readonly GoalPlayer winger = new(1, 7, "Musa", 3, 1);
    private readonly GoalPlayer opponent = new(-1, 9, "Silva", 7, 4);

    [Theory]
    [InlineData(false, 0, 1)]
    [InlineData(true, 0, -1)]
    [InlineData(false, 1, -1)]
    [InlineData(true, 1, 1)]
    public void ScoresForTheCorrectSideAfterTheTeamsChangeEnds(bool southEnd, int half, int team)
    {
        Assert.Equal(team, MatchGoalLog.ScoringTeam(southEnd, half));
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(0, 44, 45)]
    [InlineData(0, 45, 45)]
    [InlineData(1, 45, 46)]
    [InlineData(1, 89, 90)]
    [InlineData(1, 90, 90)]
    public void ReportsThePlayingMinuteWithinEachHalf(int half, int clock, int minute)
    {
        // A clock reading of 45 can mean minute 45 or 46, depending on which half is active.
        var goal = log.Record(1, half, clock, striker, winger, "Header");
        Assert.Equal(minute, goal.Minute);
        Assert.Equal(7, goal.Assist.Number);
        Assert.Equal(10, goal.Scorer.FaceVariant);
        Assert.Equal("Header", goal.Detail);
    }

    [Fact]
    public void KeepsTheRunningScoreAndClearsBothTotalsOnRestart()
    {
        var goals = log.Goals;
        log.Record(1, 0, 10, striker, winger, "");
        log.Record(-1, 0, 10, opponent, default, "Penalty");
        log.Record(1, 1, 71, striker, default, "");
        Assert.Equal(3, goals.Count);
        Assert.Equal((1, 0), (goals[0].HomeScore, goals[0].AwayScore));
        Assert.Equal((1, 1), (goals[1].HomeScore, goals[1].AwayScore));
        Assert.Equal((2, 1), (log.HomeScore, log.AwayScore));
        Assert.Same(goals[2], log.Latest);
        log.Clear();
        Assert.Empty(goals);
        Assert.Null(log.Latest);
        Assert.Equal((0, 0), (log.HomeScore, log.AwayScore));
    }

    [Fact]
    public void OwnGoalCreditsTheBeneficiaryButKeepsTheDefendersIdentity()
    {
        var goal = log.Record(1, 1, 60, opponent, winger, "Header");
        Assert.Equal(1, goal.HomeScore);
        Assert.True(goal.OwnGoal);
        Assert.Equal("Own goal", goal.Detail);
        Assert.Equal("Silva", goal.Scorer.Name);
        Assert.False(goal.Assist.Known);
    }

    [Fact]
    public void UnknownScorerAndInvalidAssistsCannotInventPlayerCredit()
    {
        Assert.False(log.Record(1, 0, 2, default, winger, "").Assist.Known);
        Assert.False(log.Record(1, 0, 6, striker, striker, "").Assist.Known);
        Assert.False(log.Record(1, 0, 7, winger, opponent, "").Assist.Known);
        Assert.Equal(3, log.HomeScore);
    }
}
