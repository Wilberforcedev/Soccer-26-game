using System.Text.Json;
using FC2026.Core;
using FC2026.World;
using Cup = FC2026.Core.CareerNationsCup;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerNationsCupTests
{
    private static readonly JsonSerializerOptions Fields = new() { IncludeFields = true };
    private static string Snapshot(CareerSaveData save) => JsonSerializer.Serialize(save, Fields);
    private static CareerSaveData Reload(CareerSaveData save) =>
        JsonSerializer.Deserialize<CareerSaveData>(Snapshot(save), Fields)!;

    private static CareerSaveData Career(int week = 1) =>
        new() { leagueId = "uga-top", managedClubId = "uga-00", matchweek = week };

    private static CareerNationalMatch Prepare(CareerSaveData save)
    {
        var match = CareerNationalMatch.Prepare(save);
        Assert.NotNull(match);
        return match;
    }

    private static void Win(CareerSaveData save) =>
        Assert.True(Prepare(save).SaveResult(save, 2, 0, false, _ => true));

    [Fact]
    public void OpeningOpponentVariesAcrossNationalTeamChoices()
    {
        var opponents = new HashSet<string>();
        foreach (var country in WorldDatabase.GetCountries())
        {
            var save = Career();
            save.leagueId = WorldDatabase.GetLeagueForCountry(country.Id).Id;
            save.managedClubId = WorldDatabase.GetLeagueClubs(save.leagueId)[0].Id;
            var opener = Cup.Draw(save)[0][0];
            Assert.NotEqual(country.Id, opener.Away.Id);
            opponents.Add(opener.Away.Id);
        }
        Assert.True(opponents.Count > 32, "The draw should depend on the managed country as well as season.");
    }

    [Fact]
    public void SeasonDrawContainsEightDifferentCountriesAndSurvivesReload()
    {
        static string[] Entrants(CareerSaveData data) => Cup.Draw(data)[0]
            .SelectMany(t => new[] { t.Home.Id, t.Away.Id }).ToArray();

        var save = Career();
        var before = Snapshot(save);
        var countries = Entrants(save);
        Assert.Equal("uga", countries[0]);
        Assert.Equal(8, countries.Distinct().Count());
        Assert.Equal(countries, Entrants(Reload(save)));
        var draw = Cup.Draw(save);
        Assert.Equal(new[] { 4, 2, 1 }, draw.Select(stage => stage.Length));
        Assert.Null(draw[0][0].Result);
        Assert.All(draw[0].Skip(1), tie => Assert.True(tie.Result.simulated));
        Assert.All(draw.Skip(1).SelectMany(stage => stage), tie => Assert.Null(tie.Result));
        Assert.Equal(before, Snapshot(save));

        save.matchweek = 30;
        Assert.Equal(countries, Entrants(save));
        save.season++;
        Assert.NotEqual(countries, Entrants(save));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ADefeatEndsTheCampaignAndTheOtherTeamsFinishTheBracket(int losingRound)
    {
        var save = Career();
        Assert.Equal(new[] { 1, 11, 21 }, Enumerable.Range(1, 3).Select(Cup.Opens));
        for (int round = 1; round <= losingRound; round++)
        {
            if (round > 1)
            {
                save.matchweek = Cup.Opens(round) - 1;
                Assert.False(Cup.Ready(save));
                Assert.Null(CareerNationalMatch.Prepare(save));
            }
            save.matchweek = Cup.Opens(round);
            Assert.True(Cup.Ready(save));
            var tie = Cup.Draw(save)[round - 1][0];
            Assert.Equal("uga", tie.Home.Id);
            Assert.True(Prepare(save).SaveResult(save, round == losingRound ? 0 : 2, 1, false, _ => true));
            Assert.Equal(tie.Away.Id, save.nations.results[^1].opponentId);
            Assert.True(Cup.Valid(save));
        }

        // All rounds are open by week 30. A missing winner here points to a broken draw after elimination.
        save.matchweek = 30;
        Assert.True(Cup.Eliminated(save.nations));
        Assert.False(Cup.Ready(save));
        Assert.Null(CareerNationalMatch.Prepare(save));
        Assert.Equal(0, save.nations.titles);
        var draw = Cup.Draw(save);
        Assert.All(draw.SelectMany(stage => stage), tie => Assert.NotNull(tie.Winner));
        Assert.NotEqual("uga", draw[^1][0].Winner.Id);
        Assert.Equal(draw[^1][0].Winner.Id, Cup.Draw(Reload(save))[^1][0].Winner.Id);
    }

    [Fact]
    public void LateStarterCanWinAllRoundsInOneWeekAndCarryTheTitleIntoNextSeason()
    {
        var save = Career(WorldDatabase.MatchweeksPerSeason);
        var ids = Prepare(save).HomeXI.Select(p => p.Id).ToArray();
        Assert.True(Cup.SaveStarters(save, ids, _ => true));
        Win(save);
        Win(save);
        var final = Prepare(save);
        var before = Snapshot(save);
        Assert.False(final.SaveResult(save, 1, 0, false, _ => false));
        Assert.Equal(before, Snapshot(save));
        Assert.True(final.SaveResult(save, 1, 0, false, _ => true));
        save = Reload(save);
        Assert.All(save.nations.results, r => Assert.Equal(30, r.week));
        Assert.Equal("uga", Cup.Draw(save)[2][0].Winner.Id);
        Assert.True(Cup.Valid(save));
        Assert.Null(CareerNationalMatch.Prepare(save));
        Assert.Equal((1, 1), (save.nations.titles, save.nations.lastTitleSeason));
        Assert.Equal((1, 30, 0), (save.season, save.matchweek, save.played));
        Assert.Empty(save.matchReports);

        CareerLeagueSystem.AdvanceCalendar(save);
        Assert.Equal((2, 1), (save.season, save.matchweek));
        Assert.Equal((1, 1), (save.nations.titles, save.nations.lastTitleSeason));
        Assert.Empty(save.nations.results);
        Assert.Empty(save.nations.starters);
        Assert.True(Cup.Valid(save));
        Assert.True(Cup.Ready(save));
    }

    [Fact]
    public void TiedMatchUsesTheSameShootoutBeforeAndAfterSaving()
    {
        var save = Career();
        var match = Prepare(save);
        var penalties = match.Penalties;
        Assert.NotEqual(penalties.UserScore, penalties.OpponentScore);
        Assert.Equal(penalties, Prepare(Reload(save)).Penalties);
        Assert.True(match.SaveResult(save, 1, 1, false, _ => true));
        save = Reload(save);
        var result = Assert.Single(save.nations.results);
        Assert.Equal((1, 1), (result.goalsFor, result.goalsAgainst));
        Assert.Equal((penalties.UserScore, penalties.OpponentScore), (result.pensFor, result.pensAgainst));
        Assert.Equal(penalties.UserWon, result.Won);
        Assert.True(Cup.Valid(save));
        result.pensFor++;
        Assert.False(Cup.Valid(save));
    }

    [Fact]
    public void SimulationIsRepeatableAndCannotRecordADifferentScore()
    {
        var save = Career();
        var before = Snapshot(save);
        var match = Prepare(save);
        var score = match.Simulate();
        Assert.Equal(score, match.Simulate());
        var replay = Prepare(Reload(save));
        Assert.Equal(score, replay.Simulate());
        Assert.Equal(match.AwayXI.Select(p => p.Id), replay.AwayXI.Select(p => p.Id));
        Assert.False(match.SaveResult(save, -1, 0, false, _ => true));
        Assert.False(match.SaveResult(save, 0, -1, false, _ => true));
        Assert.False(match.SaveResult(save, score.HomeGoals + 1, score.AwayGoals, true, _ => true));
        Assert.Equal(before, Snapshot(save));

        Assert.True(match.SaveResult(save, score.HomeGoals, score.AwayGoals, true, _ => true));
        var result = Assert.Single(save.nations.results);
        Assert.True(result.simulated);
        Assert.Equal((score.HomeGoals, score.AwayGoals), (result.goalsFor, result.goalsAgainst));
        Assert.True(Cup.Valid(save));
    }

    [Fact]
    public void PreparedResultRejectsStaleAndDuplicateFixturesWithoutWriting()
    {
        var save = Career(24);
        var prepared = Prepare(save);
        void Reject(CareerSaveData target)
        {
            var before = Snapshot(target);
            // Throw on any write so a rejected result cannot pass by saving and then rolling back.
            Assert.False(prepared.SaveResult(target, 1, 0, false, _ => throw new InvalidOperationException()));
            Assert.Equal(before, Snapshot(target));
        }

        var other = Reload(save);
        other.managedClubId = "uga-01";
        Reject(other);
        other = Reload(save);
        other.worldSeed++;
        Reject(other);
        other = Reload(save);
        other.season++;
        Reject(other);
        Reject(Career(25));
        other = Reload(save);
        other.cupPending = true;
        Reject(other);

        // Same country and draw, but the manager saved a different starting goalkeeper.
        other = Reload(save);
        var ids = prepared.HomeXI.Select(player => player.Id).ToArray();
        ids[0] = CareerNationalSelection.Pool(other, "uga")
            .First(p => p.Position == PlayerPosition.Goalkeeper && p.Id != ids[0]).Id;
        Assert.True(Cup.SaveStarters(other, ids, _ => true));
        Reject(other);

        var current = Reload(save);
        Assert.True(prepared.SaveResult(current, 1, 0, false, _ => true));
        Assert.True(Cup.Ready(current)); // The next round is already open.
        Reject(Reload(current));
        Assert.Empty(save.nations.results);
    }

    [Fact]
    public void InvalidHistoriesCannotSkipRoundsBackdateResultsOrClaimAnUnearnedTitle()
    {
        var save = Career(25);
        Win(save);
        Win(save);
        Assert.True(Cup.Valid(save));

        void Invalid(Action<NationalCampaign> change)
        {
            var copy = Reload(save);
            change(copy.nations);
            Assert.False(Cup.Valid(copy));
        }

        Invalid(c => c.results[1].week = 10);
        Invalid(c => c.results[1].week = 24);
        Invalid(c => c.results[1].week = 26);
        Invalid(c => c.results[0].goalsFor = -1);
        Invalid(c => c.results[0].goalsAgainst = 3);
        Invalid(c => c.results[0].opponentId = c.results[1].opponentId);
        Invalid(c => c.results = c.results.Skip(1).ToArray());
        Invalid(c => c.results = c.results.Concat(c.results).ToArray());
        Invalid(c => c.titles = c.lastTitleSeason = 1);
    }
}
