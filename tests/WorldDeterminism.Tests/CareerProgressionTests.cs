using System.Text.Json;
using FC2026.Core;
using FC2026.World;

namespace WorldDeterminism.Tests;

public sealed class CareerProgressionTests
{
    // Round-trip the public save fields without storing computed properties.
    private static readonly JsonSerializerOptions Fields = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };
    private static string Snapshot(CareerSaveData save) => JsonSerializer.Serialize(save, Fields);

    private static CareerSaveData Reload(CareerSaveData save)
    {
        var loaded = JsonSerializer.Deserialize<CareerSaveData>(Snapshot(save), Fields)!;
        CareerLeagueSystem.EnsureStandings(loaded);
        CareerCupSystem.Normalize(loaded);
        CareerTransferSystem.Normalize(loaded);
        CareerDevelopmentSystem.Normalize(loaded);
        CareerMatchReport.Normalize(loaded);
        return loaded;
    }

    private static CareerSaveData NewCareer()
    {
        var league = WorldDatabase.DefaultLeagueId;
        return Reload(new CareerSaveData
        {
            leagueId = league,
            managedClubId = WorldDatabase.GetFixtures(league)[0].AwayClubId
        });
    }

    private static void Play(CareerSaveData save)
    {
        var next = CareerLeagueSystem.GetNextFixture(save);
        var goals = new MatchGoalLog();
        // Win every game except the final, which must be decided by a shootout.
        if (next.Kind != CareerFixtureKind.Cup || next.Round != CareerCupSystem.Rounds)
            goals.Record(1, 1, 72, new GoalPlayer(1, 9, "Kato", 7, 3),
                new GoalPlayer(1, 11, "Okello", 4, 2), "Header");

        var report = CareerMatchReport.Capture(save, next, goals.Goals, 54, 8, 4, 3, 2, 5, 6);
        Assert.NotNull(report);
        Assert.True(report.TryApply(save));
    }

    [Fact]
    public void ReloadAfterEveryMatchPreservesSeasonOutcomeAndNewestReports()
    {
        var continuous = NewCareer();
        var resumed = NewCareer();
        // Thirty league games, four cup rounds and the next season's opening match.
        for (int i = 0; i < 35; i++)
        {
            Play(continuous);
            Play(resumed);
            resumed = Reload(resumed);
        }

        Assert.Equal(Snapshot(continuous), Snapshot(resumed));
        Assert.Equal((2, 2), (resumed.season, resumed.matchweek));
        var history = resumed.matchReports;
        Assert.Equal(34, history.Length);
        Assert.Equal((2, 1), (history[0].season, history[0].matchweek));
        Assert.Equal((1, 2), (history[^1].season, history[^1].matchweek));
        var final = history[1];
        Assert.Equal((1, 30, 4), (final.season, final.matchweek, final.cupRound));
        Assert.NotEqual(final.userPenalties, final.opponentPenalties);
        Assert.Empty(final.ReadGoals());
        var goal = Assert.Single(history[2].ReadGoals());
        Assert.Equal((73, "Header", "Kato", "Okello"),
            (goal.Minute, goal.Detail, goal.Scorer.Name, goal.Assist.Name));
    }

    [Fact]
    public void ReplayingASavedLeagueResultCannotConsumeAPendingCupTie()
    {
        var save = NewCareer();
        for (int i = 0; i < CareerCupSystem.WeekForRound(1); i++)
            Play(save);
        save = Reload(save);
        Assert.True(save.cupPending);
        var before = Snapshot(save);
        Assert.False(save.matchReports[0].TryApply(save));
        Assert.Equal(before, Snapshot(save));
        Play(save);
        Assert.Equal(9, save.matchweek);
        Assert.Equal(8, save.played);
    }

    [Fact]
    public void TrainingSurvivesReloadsAndCupGamesDoNotGrantAnExtraSession()
    {
        var save = NewCareer();
        var player = WorldDatabase.GetSquad(save.managedClubId)
            .First(p => p.Age <= 29 && p.Overall < 99 && p.Passing < 98);
        int initial = player.Passing;
        for (int week = 1; week <= 8; week++)
        {
            Assert.True(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Passing, out _));
            save = Reload(save);
            Assert.False(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Shooting, out _));
            var trained = CareerTransferSystem.GetSquad(save, save.managedClubId).Single(p => p.Id == player.Id);
            Assert.Equal(initial + week / 4, trained.Passing);
            Play(save);
        }
        save = Reload(save);
        Assert.True(save.cupPending);
        Assert.False(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Passing, out _));
        Play(save);
        Assert.True(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Passing, out _));
        Assert.Equal(initial, WorldDatabase.GetPlayer(player.Id).Passing);
    }
}
