using System.Text.Json;
using FC2026.Core;
using FC2026.World;
using Cup = FC2026.Core.CareerCupSystem;
using League = FC2026.Core.CareerLeagueSystem;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerClubSimulationTests
{
    private static readonly JsonSerializerOptions Fields = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };
    private static string Snapshot<T>(T value) => JsonSerializer.Serialize(value, Fields);

    private static CareerSaveData Career(int seed, bool home = true, bool divisions = false)
    {
        var save = new CareerSaveData
        {
            leagueId = "uga-top",
            managedClubId = home ? "uga-00" : "uga-15",
            worldSeed = seed,
            twoDivisions = divisions
        };
        League.EnsureStandings(save);
        Cup.Normalize(save);
        CareerTransferSystem.Normalize(save);
        CareerDevelopmentSystem.Normalize(save);
        return save;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RepeatedSimulationIsReadOnlyAndCreditsTheActualStartingElevens(bool home)
    {
        var scored = new HashSet<int>();
        int assists = 0;
        bool nomineeScored = false;
        for (int seed = 1; seed <= 16; seed++)
        {
            var save = Career(seed, home);
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var automatic = CareerLineup.Select(squad, save.formationId);
            // A goal by this reserve will expose a scorer lookup that still uses the automatic XI.
            save.nextStarterId = squad.First(p => p.Position == PlayerPosition.Forward && !automatic.Contains(p)).Id;
            var before = Snapshot(save);
            var preview = CareerClubSimulation.Prepare(save);
            var report = preview.Simulate(save);
            Assert.True(report.simulated);
            Assert.Equal(Snapshot(report), Snapshot(preview.Simulate(save)));
            Assert.Equal(Snapshot(report), Snapshot(CareerClubSimulation.Prepare(save).Simulate(save)));
            Assert.Equal(before, Snapshot(save));
            Assert.Equal(home, report.userIsHome);
            Assert.Equal(home ? "uga-15" : "uga-00", report.opponentClubId);
            Assert.InRange(report.possession, 0, 100);
            Assert.InRange(report.userOnTarget, report.userGoals, report.userShots);
            Assert.InRange(report.opponentOnTarget, report.opponentGoals, report.opponentShots);
            Assert.True(report.userTackles >= 0 && report.opponentTackles >= 0);
            Assert.Equal(report.userGoals, report.goals.Count(g => g.teamId == 1));
            Assert.Equal(report.opponentGoals, report.goals.Count(g => g.teamId == -1));

            int minute = 1;
            foreach (var goal in report.ReadGoals())
            {
                Assert.InRange(goal.Minute, minute, 90);
                minute = goal.Minute;
                scored.Add(goal.TeamId);
                var club = goal.TeamId == 1 ? save.managedClubId : report.opponentClubId;
                var lineup = CareerLineup.Select(CareerTransferSystem.GetSquad(save, club), save.formationId,
                    goal.TeamId == 1 ? save.nextStarterId : null);
                var numbers = CareerLineup.MatchNumbers(lineup);
                void CheckPlayer(GoalPlayer actor)
                {
                    Assert.Contains(actor.Number, numbers);
                    var p = lineup[Array.IndexOf(numbers, actor.Number)];
                    Assert.Equal(new GoalPlayer(goal.TeamId, actor.Number, p.Name, p.FaceVariant, p.SkinTone), actor);
                }
                CheckPlayer(goal.Scorer);
                nomineeScored |= lineup[Array.IndexOf(numbers, goal.Scorer.Number)].Id == save.nextStarterId;
                if (!goal.Assist.Known)
                    continue;
                CheckPlayer(goal.Assist);
                Assert.NotEqual(goal.Scorer.Number, goal.Assist.Number);
                assists++;
            }

            Assert.True(report.TryApply(save));
            Assert.False(report.TryApply(save));
            var row = save.standings.Single(r => r.clubId == save.managedClubId);
            Assert.Equal((report.userGoals, report.opponentGoals), (row.goalsFor, row.goalsAgainst));
            var loaded = JsonSerializer.Deserialize<CareerSaveData>(Snapshot(save), Fields)!;
            CareerMatchReport.Normalize(loaded);
            Assert.Equal(Snapshot(report), Snapshot(Assert.Single(loaded.matchReports)));
        }
        Assert.True(scored.SetEquals(new[] { 1, -1 }));
        Assert.True(assists > 0);
        Assert.True(nomineeScored);
    }

    [Fact]
    public void LeagueChargesTheNominatedStarterBeforeTheSameWeekCupShootout()
    {
        int week = Cup.WeekForRound(1);
        for (int seed = 1; seed <= 128; seed++)
        {
            var save = Career(seed);
            for (int i = 1; i < week; i++)
                Assert.True(League.CompleteNextFixture(save, 1, 0));
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var starter = CareerLineup.Select(squad, save.formationId)[0];
            var reserve = squad.First(p => p.Position == PlayerPosition.Goalkeeper && p.Id != starter.Id);
            save.nextStarterId = reserve.Id;
            var preview = CareerClubSimulation.Prepare(save);
            Assert.True(preview.Simulate(save).TryApply(save));
            Assert.True(save.cupPending);
            Assert.Equal(week, save.matchweek);
            Assert.Null(preview.Simulate(save));
            Assert.Empty(save.nextStarterId);
            Assert.Equal(100, CareerFitnessSystem.StaminaPercent(save, starter.Id));
            Assert.Equal(100 - CareerFitnessSystem.StarterCost, CareerFitnessSystem.StaminaPercent(save, reserve.Id));

            var cup = CareerClubSimulation.Prepare(save).Simulate(save);
            if (cup.userGoals != cup.opponentGoals)
                continue;
            var pens = Cup.SimulateShootout(save, Cup.GetUserTie(save), 1);
            Assert.Equal((pens.UserScore, pens.OpponentScore), (cup.userPenalties, cup.opponentPenalties));
            Assert.Equal(cup.userGoals + cup.opponentGoals, cup.goals.Length);
            Assert.True(cup.TryApply(save));
            Assert.False(cup.TryApply(save));
            Assert.Equal((pens.UserScore, pens.OpponentScore), (save.cupUserPenalties[0], save.cupOpponentPenalties[0]));
            Assert.Equal(week + 1, save.matchweek);
            Assert.Equal(week, save.played);
            Assert.Equal(new[] { 1, 0 }, save.matchReports.Select(r => r.cupRound));
            return;
        }
        Assert.Fail("No drawn first-round cup match across 128 seeds.");
    }

    [Fact]
    public void AShortSquadUsesRealReservesAndUniqueShirtsInEveryFormation()
    {
        var save = Career(17);
        var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
        // Keep every keeper. With only nine outfield players, one keeper must fill an outfield slot.
        foreach (var player in squad.Where(p => p.Position != PlayerPosition.Goalkeeper)
                     .Take(squad.Length - CareerTransferSystem.MinimumSquadSize))
            Assert.True(CareerTransferSystem.ReleasePlayer(save, player.Id, out _));

        squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
        Assert.Equal(9, squad.Count(p => p.Position != PlayerPosition.Goalkeeper));
        save.nextStarterId = squad.Last(p => p.Position == PlayerPosition.Goalkeeper).Id;
        foreach (var formation in new[] { "4-3-3", "4-4-2", "3-5-2", "4-2-3-1" })
        {
            save.formationId = formation;
            var starters = CareerLineup.Select(squad, formation, save.nextStarterId);
            Assert.Equal(save.nextStarterId, starters[0].Id);
            Assert.All(starters, p => Assert.Contains(p, squad));
            Assert.Equal(11, starters.Select(p => p.Id).Distinct().Count());
            Assert.NotNull(CareerClubSimulation.Prepare(save).Simulate(save));
        }

        var duplicated = new[] { 7, 7, 0, 1, 99, 100 }.Select(n => new WorldPlayer { ShirtNumber = n }).ToArray();
        Assert.Equal(new[] { 7, 2, 3, 1, 99, 4 }, CareerLineup.MatchNumbers(duplicated));
    }

    [Fact]
    public void AttackingOpensTheGameAndFatigueReducesChancesOverTheSameFixtureSeeds()
    {
        var save = Career(1);
        (int shots, int conceded, int possession) Sample(string tactic)
        {
            save.tacticalStyle = tactic;
            int shots = 0, against = 0, possession = 0;
            // Replay the same seeds for each tactic so the totals reflect the change in tactics.
            for (int i = 1; i <= 256; i++)
            {
                save.worldSeed = i;
                var report = CareerClubSimulation.Prepare(save).Simulate(save);
                shots += report.userShots;
                against += report.opponentShots;
                possession += report.possession;
            }
            return (shots, against, possession);
        }

        var attack = Sample("Attacking");
        var defend = Sample("Defensive");
        var fit = Sample("Balanced");
        Assert.True(attack.shots > fit.shots && fit.shots > defend.shots);
        Assert.True(attack.conceded > defend.conceded);
        Assert.True(attack.possession > fit.possession && fit.possession > defend.possession);
        foreach (var record in save.playerDevelopment)
            CareerFitnessSystem.AddLoad(save, record, CareerFitnessSystem.MaxFatigue);
        var tired = Sample("Balanced");
        Assert.True(tired.shots < fit.shots && tired.conceded > fit.conceded);
        Assert.True(tired.possession < fit.possession);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeasonEndWarningWaitsForAnyRemainingCupTie(bool reachCupFinal)
    {
        var save = Career(27);
        while (save.matchweek < WorldDatabase.MatchweeksPerSeason)
        {
            bool loseCup = save.cupPending && !reachCupFinal;
            Assert.True(League.CompleteNextFixture(save, loseCup ? 0 : 1, loseCup ? 1 : 0));
        }
        var lastLeague = CareerClubSimulation.Prepare(save);
        Assert.Equal(!reachCupFinal, lastLeague.EndsSeason);
        Assert.Equal(!reachCupFinal, lastLeague.ClosesNationsCup);
        if (reachCupFinal)
            Assert.True(League.CompleteNextFixture(save, 1, 1));
        var lastFixture = CareerClubSimulation.Prepare(save);
        Assert.True(lastFixture.EndsSeason);
        Assert.True(lastFixture.ClosesNationsCup);
        Assert.True(CareerNationalMatch.Prepare(save).SaveResult(save, 0, 1, false, _ => true));
        Assert.Null(lastFixture.Simulate(save));
        var afterElimination = CareerClubSimulation.Prepare(save);
        Assert.True(afterElimination.EndsSeason);
        Assert.False(afterElimination.ClosesNationsCup);
        Assert.True(afterElimination.Simulate(save).TryApply(save));
        Assert.Equal(2, save.season);
    }

    [Fact]
    public void StaleFixtureOrSelectionCannotBeSimulated()
    {
        void Reject(Action<CareerSaveData> change)
        {
            var save = Career(1, divisions: true);
            var preview = CareerClubSimulation.Prepare(save);
            change(save);
            var before = Snapshot(save);
            Assert.Null(preview.Simulate(save));
            Assert.Equal(before, Snapshot(save));
        }

        Reject(s => s.season++);
        Reject(s => s.matchweek++);
        Reject(s => s.worldSeed++);
        Reject(s => s.managedClubId = "uga-02");
        Reject(s => (s.standings[0], s.standings[15]) = (s.standings[15], s.standings[0]));
        Reject(s => (s.standings[14], s.standings[15]) = (s.standings[15], s.standings[14]));
        Reject(s => s.formationId = "3-5-2");
        Reject(s => s.tacticalStyle = "Attacking");
        var squad = WorldDatabase.GetSquad("uga-00");
        var starter = CareerLineup.Select(squad, "4-3-3")[0];
        Reject(s => s.nextStarterId = squad.First(p => p.Position == PlayerPosition.Goalkeeper && p.Id != starter.Id).Id);
        Reject(s => CareerFitnessSystem.AddLoad(s, CareerDevelopmentSystem.Find(s, starter.Id), 15));
    }
}
