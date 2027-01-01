using FC2026.Core;
using FC2026.World;
using Facilities = FC2026.Core.CareerFacilitySystem;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerFacilityTests
{
    private static CareerSaveData Career()
    {
        var save = new CareerSaveData { leagueId = WorldDatabase.DefaultLeagueId, transferBudget = 30_000_000 };
        CareerLeagueSystem.EnsureStandings(save);
        CareerCupSystem.Normalize(save);
        CareerTransferSystem.Normalize(save);
        CareerDevelopmentSystem.Normalize(save);
        return save;
    }

    [Theory]
    [InlineData(ClubFacility.TrainingGround, 1_500_000)]
    [InlineData(ClubFacility.YouthAcademy, 2_000_000)]
    public void EachUpgradeRequiresTheCurrentQuoteAndSufficientFunds(ClubFacility facility, int firstCost)
    {
        var save = Career();
        for (int level = 0; level < 3; level++)
        {
            int cost = firstCost << level;
            Assert.Equal(cost, Facilities.NextCost(facility, level));
            save.transferBudget = cost - 1;
            Assert.False(Facilities.Upgrade(save, facility, level, out _));
            Assert.Equal(cost - 1, save.transferBudget);
            Assert.Equal(level, Facilities.Level(save, facility));

            save.transferBudget = cost;
            Assert.True(Facilities.Upgrade(save, facility, level, out var message), message);
            Assert.Equal(0, save.transferBudget);
            Assert.Equal(level + 1, Facilities.Level(save, facility));
        }

        save.transferBudget = 20_000_000;
        Assert.Equal(0, Facilities.NextCost(facility, 3));
        Assert.False(Facilities.Upgrade(save, facility, 3, out _));
        Assert.False(Facilities.Upgrade(save, (ClubFacility)99, 0, out _));
        Assert.Equal(20_000_000, save.transferBudget);
        Assert.Equal(3, Facilities.Level(save, facility));
    }

    [Fact]
    public void TrainingUpgradeKeepsPartialProgressAndDoesNotResetTheWeeklyLimit()
    {
        var save = Career();
        var player = CareerTransferSystem.GetSquad(save, save.managedClubId).First(p => p.Age <= 29);
        var focus = CareerTrainingFocus.Passing;
        for (int level = 0; level < 3; level++)
        {
            Assert.Equal(25 + 5 * level, Facilities.TrainingPoints(save));
            Assert.True(CareerDevelopmentSystem.TrainPlayer(save, player.Id, focus, out _));
            Assert.True(Facilities.Upgrade(save, ClubFacility.TrainingGround, level, out _));
            Assert.False(CareerDevelopmentSystem.TrainPlayer(save, player.Id, focus, out _));
            save.matchweek++;
        }

        // 25 + 30 + 35 leaves 90. The next 40 must award a point and carry 30 forward.
        Assert.Equal(40, Facilities.TrainingPoints(save));
        Assert.False(CareerDevelopmentSystem.TrainAndSave(save, player.Id, focus, _ => false, out _));
        var progress = save.playerDevelopment.Single(p => p.playerId == player.Id);
        Assert.Equal(90, progress.trainingPoints);
        Assert.Equal(0, progress.passingBonus);
        Assert.True(CareerDevelopmentSystem.TrainPlayer(save, player.Id, focus, out _));
        progress = save.playerDevelopment.Single(p => p.playerId == player.Id);
        Assert.Equal(30, progress.trainingPoints);
        Assert.Equal(1, progress.passingBonus);
    }

    [Theory]
    [InlineData(CareerTrainingLoad.Light, 30, 3)]
    [InlineData(CareerTrainingLoad.Normal, 40, 8)]
    [InlineData(CareerTrainingLoad.Intense, 50, 15)]
    public void UpgradesIncreaseTrainingPointsWithoutIncreasingFitnessCost(CareerTrainingLoad load,
        int points, int cost)
    {
        var save = Career();
        for (int level = 0; level < 3; level++)
            Assert.True(Facilities.Upgrade(save, ClubFacility.TrainingGround, level, out _));

        var session = CareerDevelopmentSystem.TrainingPlan(save, load).First(s => s.Eligible);
        var player = session.Player;
        var record = CareerDevelopmentSystem.Find(save, player.Id);
        record.fitnessSeason = save.season;
        record.fitnessWeek = save.matchweek;
        record.fatigue = CareerFitnessSystem.MaxFatigue - cost + 1;
        Assert.False(CareerDevelopmentSystem.TrainPlayer(save, player.Id, session.Focus, out _, load));
        Assert.Equal(0, record.trainingPoints);

        // A session can end at exactly 70% fitness. A preview never spends the session.
        record.fatigue--;
        var plan = CareerDevelopmentSystem.TrainingPlan(save, load);
        var preview = Assert.Single(plan, item => item.Player.Id == player.Id);
        Assert.True(preview.Eligible);
        Assert.Equal(70, preview.ResultFitness);
        Assert.Equal(points, preview.ResultPoints);
        Assert.Equal(70 + cost, CareerFitnessSystem.StaminaPercent(save, player.Id));
        Assert.True(CareerDevelopmentSystem.TrainSquadAndSave(save, _ => true, out _, load));
        Assert.Equal(points, CareerDevelopmentSystem.Find(save, player.Id).trainingPoints);
        Assert.Equal(70, CareerFitnessSystem.StaminaPercent(save, player.Id));
        for (int week = 2; week <= 5; week++)
        {
            save.matchweek = week;
            Assert.Equal(Math.Min(100, 70 + (week - 1) * 12), CareerFitnessSystem.StaminaPercent(save, player.Id));
        }
    }

    [Fact]
    public void SquadTrainingMatchesIndividualSessionsAcrossAllFourTrainingLevels()
    {
        var group = Career();
        var single = Career();
        for (int week = 1; week <= 16; week++)
        {
            foreach (var save in new[] { group, single })
            {
                save.matchweek = week;
                if (week % 4 == 1 && week > 1)
                    Assert.True(Facilities.Upgrade(save, ClubFacility.TrainingGround, week / 4 - 1, out _));
            }

            foreach (var player in CareerTransferSystem.GetSquad(single, single.managedClubId))
                CareerDevelopmentSystem.TrainPlayer(single, player.Id, CareerTrainingFocus.Passing, out _);
            Assert.True(CareerDevelopmentSystem.TrainSquadAndSave(group, _ => true, out _));
            Assert.Equal(single.playerDevelopment.Select(Progress), group.playerDevelopment.Select(Progress));
        }

        static (string, int, int, int, int) Progress(CareerPlayerDevelopment record) =>
            (record.playerId, record.trainingPoints, record.passingBonus, record.overallBonus, record.lastTrainedMatchweek);
    }

    [Fact]
    public void AcademyUsesTheIntakeYearEvenAfterAGraduateIsSoldAndBoughtBack()
    {
        var save = Career();
        var control = Career();
        void CompareIntakes(int level)
        {
            // Match the intake year so both academies generate the same players before level bonuses.
            control.season = save.season;
            var baseline = CareerAcademySystem.Intake(control);
            var upgraded = CareerAcademySystem.Intake(save);
            Assert.Equal(level, Facilities.AcademyLevelFor(save, save.season));
            Assert.Equal(baseline.Length, upgraded.Length);
            for (int i = 0; i < upgraded.Length; i++)
            {
                Assert.Equal(baseline[i].Player.Id, upgraded[i].Player.Id);
                Assert.Equal(baseline[i].Player.Name, upgraded[i].Player.Name);
                Assert.Equal(baseline[i].Player.Overall + level, upgraded[i].Player.Overall);
                Assert.Equal(Math.Min(99, baseline[i].Potential + 2 * level), upgraded[i].Potential);
            }
        }

        Assert.True(Facilities.Upgrade(save, ClubFacility.YouthAcademy, 0, out _));
        CompareIntakes(0);
        save.matchweek = WorldDatabase.MatchweeksPerSeason;
        CareerLeagueSystem.AdvanceCalendar(save);
        Assert.True(Facilities.Upgrade(save, ClubFacility.YouthAcademy, 1, out _));
        Assert.True(Facilities.Upgrade(save, ClubFacility.YouthAcademy, 2, out _));
        CompareIntakes(1);

        var graduate = CareerAcademySystem.Intake(save)[0];
        var id = graduate.Player.Id;
        Assert.True(CareerAcademySystem.Promote(save, id, out _));
        save.matchweek = WorldDatabase.MatchweeksPerSeason;
        CareerLeagueSystem.AdvanceCalendar(save);
        CompareIntakes(3);
        Assert.True(CareerTransferSystem.SellPlayer(save, id, out _));
        CareerDevelopmentSystem.Normalize(save);
        Assert.True(CareerTransferSystem.SignPlayer(save, id, out _));
        CareerDevelopmentSystem.Normalize(save);
        var signed = CareerTransferSystem.GetSquad(save, save.managedClubId).Single(p => p.Id == id);
        Assert.Equal(graduate.Player.Overall, signed.Overall);
        Assert.Equal(graduate.Potential, CareerDevelopmentSystem.Potential(save, id));
    }
}
