using System.Collections.Generic;
using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using Training = FC2026.Core.CareerDevelopmentSystem;
using Fitness = FC2026.Core.CareerFitnessSystem;

namespace FC2026.Tests
{
    public sealed class CareerFitnessTests : CareerSaveTestBase
    {
        private static CareerSaveData Career()
        {
            var league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                leagueId = league,
                managedClubId = WorldDatabase.GetLeagueClubs(league)[0].Id,
                matchweek = CareerCupSystem.WeekForRound(1)
            };
            Assert.IsTrue(CareerSaveSystem.Save(save));
            return save;
        }

        [TestCase(CareerTrainingLoad.Light, 15, 97)]
        [TestCase(CareerTrainingLoad.Normal, 25, 92)]
        [TestCase(CareerTrainingLoad.Intense, 35, 85)]
        public void LoadPreviewMatchesSavedSessionAndAllLoadsShareOneLimit(
            CareerTrainingLoad load, int points, int stamina)
        {
            var save = Career();
            var before = JsonUtility.ToJson(save);
            var session = Training.TrainingPlan(save, load).First(s => s.Eligible);
            string id = session.Player.Id;
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            Assert.AreEqual(100, session.Fitness);
            Assert.AreEqual(stamina, session.ResultFitness);
            Assert.AreEqual(points, session.ResultPoints);
            Assert.IsTrue(Training.TrainPlayer(save, id, session.Focus, out _, load));
            Assert.IsTrue(CareerSaveSystem.Save(save));

            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(stamina, Fitness.StaminaPercent(loaded, id));
            Assert.AreEqual(points, loaded.playerDevelopment.Single(r => r.playerId == id).trainingPoints);
            Assert.IsFalse(Training.TrainPlayer(loaded, id, CareerTrainingFocus.Pace, out _, CareerTrainingLoad.Light));
            Assert.AreEqual(stamina, Fitness.StaminaPercent(loaded, id));
        }

        [Test]
        public void SquadRetryChargesFitnessOnceAndKeepsRestedPlayersAvailable()
        {
            var save = Career();
            var eligible = Training.TrainingPlan(save, CareerTrainingLoad.Intense).Where(s => s.Eligible).ToArray();
            string id = eligible[0].Player.Id;
            var resting = new HashSet<string> { id };
            var before = JsonUtility.ToJson(save);
            Assert.IsFalse(Training.TrainPlayer(save, id, eligible[0].Focus, out _, (CareerTrainingLoad)999));
            Assert.IsFalse(Training.TrainSquadAndSave(save, _ => false, out _, CareerTrainingLoad.Intense, resting));
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            Assert.IsTrue(Training.TrainSquadAndSave(save, CareerSaveSystem.Save, out _,
                CareerTrainingLoad.Intense, resting));

            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(100, Fitness.StaminaPercent(loaded, id));
            foreach (var trained in eligible.Skip(1))
                Assert.AreEqual(85, Fitness.StaminaPercent(loaded, trained.Player.Id));
            Assert.IsFalse(Training.TrainSquadAndSave(loaded, _ => throw new AssertionException("Empty session"),
                out _, CareerTrainingLoad.Normal, resting));
            Assert.IsTrue(Training.TrainPlayer(loaded, id, eligible[0].Focus, out _));
            Assert.AreEqual(92, Fitness.StaminaPercent(loaded, id));
        }

        [Test]
        public void NominatedReservePlaysBothCupWeekFixturesBeforeRecoveringOnce()
        {
            var save = Career();
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var starters = CareerLineup.Select(squad, save.formationId);
            var reserve = squad.First(p => p.Age <= 29 && !starters.Contains(p));
            string id = reserve.Id;
            var selected = CareerLineup.Select(squad, save.formationId, id);
            var omitted = starters.Single(p => !selected.Contains(p));
            Assert.IsTrue(Training.TrainPlayer(save, id, CareerTrainingFocus.Passing, out _, CareerTrainingLoad.Intense));
            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            Assert.IsFalse(CareerLeagueSystem.CompleteNextFixture(save, -1, 0));
            Assert.AreEqual(85, Fitness.StaminaPercent(save, id));
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.IsTrue(save.cupPending);
            Assert.AreEqual(100, Fitness.StaminaPercent(save, omitted.Id));
            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            save = CareerSaveSystem.Load();
            // Training cost 15 points and the league match cost 5. Recovery waits until the cup tie ends the week.
            Assert.AreEqual(80, Fitness.StaminaPercent(save, id));
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.AreEqual(87, Fitness.StaminaPercent(save, id));

            // 13 fatigue plus 15 from training and 5 from playing hits the 30 cap before recovery.
            Assert.IsTrue(Training.TrainPlayer(save, id, CareerTrainingFocus.Passing, out _, CareerTrainingLoad.Intense));
            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.AreEqual(82, Fitness.StaminaPercent(save, id));
            Assert.IsFalse(Training.TrainPlayer(save, id, CareerTrainingFocus.Passing, out _, CareerTrainingLoad.Intense));
            Assert.IsTrue(Training.TrainPlayer(save, id, CareerTrainingFocus.Passing, out _, CareerTrainingLoad.Light));
            Assert.AreEqual(79, Fitness.StaminaPercent(save, id));
        }

        [TestCase(31, 1, 1)]
        [TestCase(-1, 1, 1)]
        [TestCase(5, 0, 0)]
        [TestCase(0, 1, 0)]
        [TestCase(5, 2, 1)]
        [TestCase(5, 1, 30)]
        public void InvalidFitnessCannotOverwriteTheLastGoodSave(int fatigue, int season, int week)
        {
            var save = Career();
            var record = save.playerDevelopment[0];
            record.fatigue = fatigue;
            record.fitnessSeason = season;
            record.fitnessWeek = week;
            Assert.IsFalse(CareerSaveSystem.Save(save));
            var loaded = CareerSaveSystem.Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(0, Training.Find(loaded, record.playerId).fatigue);
        }

        [Test]
        public void GraduateRecoversInTheOffSeasonWithoutLosingTrainingProgress()
        {
            var save = Career();
            save.matchweek = WorldDatabase.MatchweeksPerSeason;
            var id = CareerAcademySystem.Intake(save)[0].Player.Id;
            Assert.IsTrue(CareerAcademySystem.Promote(save, id, out _));
            Assert.IsTrue(Training.TrainPlayer(save, id, CareerTrainingFocus.Passing, out _, CareerTrainingLoad.Intense));
            Assert.AreEqual(85, Fitness.StaminaPercent(save, id));
            CareerLeagueSystem.AdvanceCalendar(save);
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(2, loaded.season);
            Assert.AreEqual(100, Fitness.StaminaPercent(loaded, id));
            Assert.AreEqual(35, loaded.playerDevelopment.Single(r => r.playerId == id).trainingPoints);
        }
    }
}
