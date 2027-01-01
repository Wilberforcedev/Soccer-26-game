using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using Training = FC2026.Core.CareerDevelopmentSystem;

namespace FC2026.Tests
{
    public sealed class CareerSquadTrainingTests : CareerSaveTestBase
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

        private static CareerPlayerDevelopment Record(CareerSaveData save, string id) =>
            save.playerDevelopment.Single(r => r.playerId == id);

        [Test]
        public void PreviewMatchesOneSavedSessionAndFailureRestoresEveryPlayer()
        {
            var save = Career();
            save.trainingGroundLevel = 2;
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId).First(p => p.Age <= 29);
            var record = Record(save, player.Id);
            record.focus = (int)CareerTrainingFocus.Pace;
            // Level two adds 35 points, leaving 25 after the gain. Two passing bonuses make pace the third gain.
            record.trainingPoints = 90;
            record.passingBonus = 2;
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var before = JsonUtility.ToJson(save);

            var plan = Training.TrainingPlan(save);
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            CollectionAssert.AreEquivalent(save.playerDevelopment.Select(r => r.playerId), plan.Select(s => s.Player.Id));
            var session = plan.Single(s => s.Player.Id == player.Id);
            Assert.IsTrue(session.Eligible);
            Assert.AreEqual(CareerTrainingFocus.Pace, session.Focus);
            Assert.AreEqual(90, session.Points);
            Assert.AreEqual(25, session.ResultPoints);
            Assert.IsTrue(session.AttributeGain);
            Assert.IsTrue(session.OverallGain);

            Assert.IsFalse(Training.TrainSquadAndSave(save, _ => false, out _));
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            Assert.AreEqual(before, JsonUtility.ToJson(CareerSaveSystem.Load()));
            int writes = 0;
            Assert.IsTrue(Training.TrainSquadAndSave(save, data =>
            {
                writes++;
                return CareerSaveSystem.Save(data);
            }, out var message), message);
            Assert.AreEqual(1, writes);

            var loaded = CareerSaveSystem.Load();
            foreach (var item in plan.Where(s => s.Eligible))
            {
                var updated = Record(loaded, item.Player.Id);
                Assert.AreEqual((int)item.Focus, updated.focus);
                Assert.AreEqual(item.ResultPoints, updated.trainingPoints);
                Assert.AreEqual(save.matchweek, updated.lastTrainedMatchweek);
                Assert.AreEqual(save.season, updated.lastTrainedSeason);
            }
            var improved = CareerTransferSystem.GetSquad(loaded, loaded.managedClubId).Single(p => p.Id == player.Id);
            Assert.AreEqual(player.Pace + 1, improved.Pace);
            Assert.AreEqual(player.Overall + 1, improved.Overall);
        }

        [Test]
        public void IndividualTrainingCapsAndCupTiesShareTheWeeklyLimit()
        {
            var save = Career();
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var young = squad.Where(p => p.Age <= 29).ToArray();
            Assert.IsTrue(Training.TrainPlayer(save, young[0].Id, CareerTrainingFocus.Shooting, out _));
            Record(save, young[1].Id).potential = young[1].Overall;
            Record(save, young[2].Id).passingBonus = 99 - young[2].Passing;
            CareerTransferSystem.Invalidate();

            var plan = Training.TrainingPlan(save);
            var skipped = squad.Where(p => p.Age > 29).Concat(young.Take(3))
                .ToDictionary(p => p.Id, p => JsonUtility.ToJson(Record(save, p.Id)));
            CollectionAssert.AreEquivalent(skipped.Keys, plan.Where(s => !s.Eligible).Select(s => s.Player.Id));
            var eligible = plan.First(s => s.Eligible);
            Assert.IsTrue(Training.TrainSquadAndSave(save, CareerSaveSystem.Save, out _));
            foreach (var pair in skipped)
                Assert.AreEqual(pair.Value, JsonUtility.ToJson(Record(save, pair.Key)));

            Assert.IsFalse(Training.TrainPlayer(save, eligible.Player.Id, eligible.Focus, out _));
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.IsTrue(save.cupPending);
            Assert.IsFalse(Training.TrainingPlan(save).Any(s => s.Eligible));
            Assert.IsFalse(Training.TrainSquadAndSave(save, _ => throw new AssertionException("Redundant save"), out _));
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.IsTrue(Training.TrainingPlan(save).Single(s => s.Player.Id == eligible.Player.Id).Eligible);
        }
    }
}
