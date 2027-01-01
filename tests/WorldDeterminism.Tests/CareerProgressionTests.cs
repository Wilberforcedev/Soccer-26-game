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

    private static readonly JsonSerializerOptions ProspectFields = new() { IncludeFields = true };
    private static string IntakeSnapshot(IEnumerable<AcademyProspect> prospects) =>
        JsonSerializer.Serialize(prospects, ProspectFields);

    [Fact]
    public void TwoSeasonsOfInternationalDutyLeaveTheEntireClubCareerUnchanged()
    {
        var club = NewCareer();
        var dual = Reload(club);
        int clubMatches = 0;
        while (club.season <= 2)
        {
            if (CareerNationsCup.Ready(dual))
            {
                var match = CareerNationalMatch.Prepare(dual);
                var ids = match.HomeXI.Select(player => player.Id).ToArray();
                Assert.True(CareerNationsCup.SaveStarters(dual, ids, _ => true));
                Assert.True(match.SaveResult(dual, 2, 1, false, _ => true));
                dual = Reload(dual);
                Assert.True(CareerNationsCup.Valid(dual));
            }
            Play(club);
            Play(dual);
            club = Reload(club);
            dual = Reload(dual);
            Assert.True(++clubMatches <= 68);
            // Compare every saved field except the separate international record.
            var copy = Reload(dual);
            copy.nations = new NationalCampaign();
            Assert.Equal(Snapshot(club), Snapshot(copy));
        }
        Assert.Equal(68, clubMatches);
        Assert.Equal(2, dual.nations.titles);
        Assert.Equal(0, club.nations.titles);
    }

    [Fact]
    public void AcademyIntakeIsStableAcrossReloadsAndSpecificToTheClub()
    {
        var save = NewCareer();
        var intake = CareerAcademySystem.Intake(save);
        Assert.Equal(Enum.GetValues<PlayerPosition>(), intake.Select(p => p.Player.Position).OrderBy(p => p));
        Assert.Equal(4, intake.Select(p => p.Player.Id).Distinct().Count());
        Assert.All(intake, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Player.Name));
            Assert.InRange(p.Player.Age, 16, 18);
            Assert.InRange(p.Player.Overall, 1, 98);
            Assert.InRange(p.Potential, p.Player.Overall + 1, 99);
            Assert.Null(WorldDatabase.GetPlayer(p.Player.Id));
        });
        var original = IntakeSnapshot(intake);
        Assert.Equal(original,
            IntakeSnapshot(CareerAcademySystem.Intake(Reload(save))));
        var otherSeed = NewCareer();
        otherSeed.worldSeed++;
        Assert.NotEqual(original, IntakeSnapshot(CareerAcademySystem.Intake(otherSeed)));

        var other = NewCareer();
        other.managedClubId = WorldDatabase.GetFixtures(other.leagueId)[0].HomeClubId;
        var otherIds = CareerAcademySystem.Intake(Reload(other)).Select(p => p.Player.Id).ToArray();
        Assert.Empty(otherIds.Intersect(intake.Select(p => p.Player.Id)));

        var before = Snapshot(save);
        Assert.False(CareerAcademySystem.Promote(save, otherIds[0], out _));
        Assert.False(CareerAcademySystem.Promote(save, intake[0].Player.Id + "?", out _));
        Assert.False(CareerTransferSystem.SignPlayer(save, intake[0].Player.Id, out _));
        Assert.Equal(before, Snapshot(save));
    }

    [Fact]
    public void SixteenIntakesAvoidRepeatingNamesAndRejectInvalidRegistrations()
    {
        var save = NewCareer();
        var names = WorldDatabase.GetSquad(save.managedClubId).Select(p => p.Name).ToHashSet();
        for (int season = 1; season <= 16; season++)
        {
            save.season = season;
            foreach (var prospect in CareerAcademySystem.Intake(save))
                Assert.True(names.Add(prospect.Player.Name));
        }

        // The current intake is season 16. Even 016-0 must fail or the same graduate could have two IDs.
        foreach (string suffix in new[] { "16-4", "17-0", "016-0", "-1-0", "1--1", "0-0", "1-0-0" })
        {
            var id = save.managedClubId + "-YA-" + suffix;
            save.playerMoves = new[] { new CareerPlayerMove { playerId = id, season = 16 } };
            Assert.False(CareerTransferSystem.DataIsValid(save));
            Assert.False(CareerTransferSystem.SignPlayer(save, id, out _));
        }
    }

    [Fact]
    public void PromotionRegistersOnePlayerAndRespectsTheSquadLimit()
    {
        var save = NewCareer();
        var intake = CareerAcademySystem.Intake(save);
        var player = intake[0].Player;
        var wageBill = CareerTransferSystem.WageBill(save);
        save.transferBudget = 0;
        Assert.True(CareerAcademySystem.Promote(save, player.Id, out var message), message);
        Assert.Equal(0, save.transferBudget);
        Assert.Equal(wageBill + CareerTransferSystem.Wage(player), CareerTransferSystem.WageBill(save));
        Assert.Equal(save.season + CareerTransferSystem.ContractYears,
            CareerTransferSystem.ContractExpiry(save, player.Id));
        Assert.Equal(intake[0].Potential, CareerDevelopmentSystem.Potential(save, player.Id));
        Assert.Equal(CareerTransferSystem.MaxSquadSize, CareerTransferSystem.GetSquad(save, save.managedClubId).Length);
        Assert.True(CareerTransferSystem.DataIsValid(save));
        Assert.True(CareerDevelopmentSystem.DataIsValid(save));

        var full = Snapshot(save);
        Assert.False(CareerAcademySystem.Promote(save, intake[1].Player.Id, out _));
        Assert.Equal(full, Snapshot(save));
        Assert.Equal(IntakeSnapshot(intake.Skip(1)),
            IntakeSnapshot(CareerAcademySystem.Intake(save)));
    }

    [Fact]
    public void PromotionCannotExceedTheWageBudgetEvenWithSpaceInTheSquad()
    {
        var save = NewCareer();
        // Simulate a highly developed squad without editing the shared world players.
        foreach (var record in save.playerDevelopment)
        {
            record.potential = 99;
            record.overallBonus = 99 - WorldDatabase.GetPlayer(record.playerId).Overall;
        }
        CareerTransferSystem.Invalidate();
        var club = CareerLeagueSystem.GetManagedClub(save);
        Assert.True(CareerTransferSystem.WageBill(save) > CareerTransferSystem.WageBudget(club));
        var before = Snapshot(save);
        Assert.False(CareerAcademySystem.Promote(save, CareerAcademySystem.Intake(save)[0].Player.Id, out _));
        Assert.Equal(before, Snapshot(save));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DepartingGraduateRemainsInTheMarketAndCannotBePromotedAgain(bool sell)
    {
        var save = NewCareer();
        var prospect = CareerAcademySystem.Intake(save)[0];
        string id = prospect.Player.Id;
        Assert.True(CareerAcademySystem.Promote(save, id, out _));
        Assert.True(sell ? CareerTransferSystem.SellPlayer(save, id, out _)
                         : CareerTransferSystem.ReleasePlayer(save, id, out _));
        save = Reload(save);
        Assert.Equal(0, CareerTransferSystem.ContractExpiry(save, id));
        Assert.DoesNotContain(CareerTransferSystem.GetSquad(save, save.managedClubId), p => p.Id == id);
        Assert.DoesNotContain(CareerAcademySystem.Intake(save), p => p.Player.Id == id);
        Assert.False(CareerAcademySystem.Promote(save, id, out _));
        if (sell)
        {
            string buyer = CareerTransferSystem.ClubOf(save, id);
            Assert.True(CareerTransferSystem.PriceFor(save, id) > 0);
            Assert.Contains(CareerTransferSystem.GetSquad(save, buyer), p => p.Id == id);
        }
        else
        {
            Assert.Contains(CareerTransferSystem.GetMarket(save), t => t.Player.Id == id && t.Price == 0);
            Assert.True(CareerTransferSystem.SignPlayer(save, id, out _));
            Assert.Equal(prospect.Potential, CareerDevelopmentSystem.Potential(Reload(save), id));
        }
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
        // The league report and pending cup tie share week 8. Matching on week alone would accept the replay.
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
