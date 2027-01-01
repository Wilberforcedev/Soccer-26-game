using FC2026.Gameplay;

namespace WorldDeterminism.Tests;

public sealed class GoalAttributionTests
{
    private sealed record Player(int Team, int Shirt);
    private readonly Player passer = new(1, 7);
    private readonly Player striker = new(1, 9);
    private readonly Player defender = new(-1, 4);
    private readonly Player keeper = new(-1, 1);
    private readonly GoalAttribution<Player> play = new(p => p.Team);

    [Fact]
    public void CleanPassSurvivesContactControlAndAnOnTargetDeflection()
    {
        play.Pass(passer);
        play.Contact(striker);
        play.Control(striker);
        play.Shot(striker, true, "");
        // These are deflections. A keeper taking control would end the striker's claim to the goal.
        play.Contact(defender);
        play.Contact(keeper);
        play.FrameContact();
        Assert.Equal((striker, passer, ""), play.Credit(1, keeper));
    }

    [Theory]
    [InlineData(true, "Header")]
    [InlineData(false, "")]
    public void FinishCanSkipPossessionOrFollowAnImmediateClaim(bool header, string detail)
    {
        play.Pass(passer);
        if (!header)
            play.Control(striker);
        play.Shot(striker, true, detail);
        Assert.Equal((striker, passer, detail), play.Credit(1, striker));
    }

    [Fact]
    public void OnlyTheLastPassBeforeTheGoalCounts()
    {
        play.Pass(new Player(1, 8));
        play.Control(passer);
        play.Pass(passer);
        play.Shot(striker, true, "");
        Assert.Same(passer, play.Credit(1, striker).assist);
    }

    [Fact]
    public void OffTargetShotTurnedInByDefenderIsUnassistedOwnGoal()
    {
        play.Pass(passer);
        play.Shot(striker, false, "Header");
        play.Contact(defender);
        var goal = play.Credit(1, defender);
        Assert.Same(defender, goal.scorer);
        Assert.Null(goal.assist);
        Assert.Empty(goal.detail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReboundFinishStartsAFreshPlay(bool post)
    {
        play.Pass(passer);
        play.Shot(striker, true, "Free kick");
        if (post)
            play.FrameContact();
        else
            play.Contact(keeper);
        var substitute = new Player(1, 10);
        play.Shot(substitute, true, "");
        var goal = play.Credit(1, substitute);
        Assert.Same(substitute, goal.scorer);
        Assert.Null(goal.assist);
        Assert.Empty(goal.detail);
    }

    [Fact]
    public void AControlledSaveEndsShotProtection()
    {
        play.Shot(striker, true, "Penalty");
        Assert.Equal("Penalty", play.Credit(1, keeper).detail);
        play.Control(keeper);
        Assert.Same(keeper, play.Credit(1, keeper).scorer);
        Assert.Empty(play.Credit(1, keeper).detail);
    }

    [Fact]
    public void NoAssistForAnInterceptionReclaimedBallOrSelfPass()
    {
        play.Pass(passer);
        play.Control(defender);
        play.Shot(striker, true, "");
        Assert.Null(play.Credit(1, striker).assist);
        play.Pass(striker);
        play.Shot(striker, true, "Header");
        Assert.Null(play.Credit(1, striker).assist);
        play.Pass(passer);
        play.FrameContact();
        play.Shot(striker, true, "");
        Assert.Null(play.Credit(1, striker).assist);
    }

    [Fact]
    public void CreditIsForTheScoringTeamAndOnlyUntilReset()
    {
        play.Pass(keeper);
        play.Shot(defender, true, "Free kick");
        play.Contact(striker);
        Assert.Equal((defender, keeper, "Free kick"), play.Credit(-1, striker));
        Assert.Same(striker, play.Credit(1, striker).scorer);
        play.Reset();
        Assert.Null(play.Credit(-1, null).scorer);
        Assert.Null(play.Credit(-1, defender).assist);
        Assert.Empty(play.Credit(-1, defender).detail);
    }
}
