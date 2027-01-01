using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;

namespace FC2026.Tests
{
    public sealed class CareerDevelopmentSystemTests : CareerSaveTestBase
    {
        [Test]
        public void FourTrainingSessionsImproveFocusedAttributeWithoutMutatingWorldData()
        {
            var save = CreateCareer();
            CareerDevelopmentSystem.EnsureDevelopment(save);
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Where(item => item.Age <= 29 && item.Pace < 99)
                .OrderBy(item => item.Age)
                .First();
            var worldPlayer = WorldDatabase.GetPlayer(player.Id);
            var originalPace = worldPlayer.Pace;
            var record = save.playerDevelopment.Single(item => item.playerId == player.Id);

            Assert.Greater(record.potential, worldPlayer.Overall);
            for (var week = 1; week <= 4; week++)
            {
                save.matchweek = week;
                Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(
                    save, player.Id, CareerTrainingFocus.Pace, out var message), message);
            }

            record = save.playerDevelopment.Single(item => item.playerId == player.Id);
            Assert.AreEqual(1, record.paceBonus);
            Assert.AreEqual(0, record.trainingPoints);
            Assert.AreEqual(originalPace, worldPlayer.Pace);
            Assert.AreEqual(originalPace + 1,
                CareerTransferSystem.GetSquad(save, save.managedClubId).Single(item => item.Id == player.Id).Pace);
            Assert.IsTrue(CareerDevelopmentSystem.DataIsValid(save));
        }

        [Test]
        public void PlayerCannotTrainTwiceInTheSameMatchweek()
        {
            var save = CreateCareer();
            CareerDevelopmentSystem.EnsureDevelopment(save);
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .First(item => item.Age <= 29);

            Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(
                save, player.Id, CareerTrainingFocus.Passing, out var firstMessage), firstMessage);
            Assert.IsFalse(CareerDevelopmentSystem.TrainPlayer(
                save, player.Id, CareerTrainingFocus.Passing, out _));
            Assert.AreEqual(CareerDevelopmentSystem.TrainingPointsPerSession,
                save.playerDevelopment.Single(item => item.playerId == player.Id).trainingPoints);
        }

        [Test]
        public void FailedTrainingSavePreservesProgressAndAllowsExactlyOneRetry()
        {
            var save = CreateCareer();
            CareerDevelopmentSystem.EnsureDevelopment(save);
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .First(item => item.Age <= 29 && item.Pace < 99 && item.Passing < 99);
            for (int week = 1; week <= 3; week++)
            {
                save.matchweek = week;
                Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Pace, out _));
            }

            // At 75 pace points the next session can change focus or earn a bonus. Both changes must roll back.
            save.matchweek = 4;
            foreach (var focus in new[] { CareerTrainingFocus.Passing, CareerTrainingFocus.Pace })
            {
                Assert.IsFalse(CareerDevelopmentSystem.TrainAndSave(save, player.Id, focus, _ => false, out _));
                var restored = save.playerDevelopment.Single(item => item.playerId == player.Id);
                Assert.AreEqual(3, restored.lastTrainedMatchweek);
                Assert.AreEqual((int)CareerTrainingFocus.Pace, restored.focus);
                Assert.AreEqual(75, restored.trainingPoints);
                Assert.AreEqual(0, restored.paceBonus);
                Assert.AreEqual(player.Pace,
                    CareerTransferSystem.GetSquad(save, save.managedClubId).Single(item => item.Id == player.Id).Pace);
            }

            Assert.IsTrue(CareerDevelopmentSystem.TrainAndSave(save, player.Id,
                CareerTrainingFocus.Pace, CareerSaveSystem.Save, out _));
            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(1, loaded.playerDevelopment.Single(item => item.playerId == player.Id).paceBonus);
            Assert.IsFalse(CareerDevelopmentSystem.TrainPlayer(loaded, player.Id, CareerTrainingFocus.Pace, out _));
        }

        [Test]
        public void SaveLoadPreservesPartialTrainingProgress()
        {
            var save = CreateCareer();
            CareerDevelopmentSystem.EnsureDevelopment(save);
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .First(item => item.Age <= 29);
            Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(
                save, player.Id, CareerTrainingFocus.Dribbling, out var message), message);

            Assert.IsTrue(CareerSaveSystem.Save(save));
            var loaded = CareerSaveSystem.Load();

            Assert.IsNotNull(loaded);
            Assert.AreEqual(CareerDevelopmentSystem.TrainingPointsPerSession,
                loaded.playerDevelopment.Single(item => item.playerId == player.Id).trainingPoints);
            Assert.IsTrue(CareerDevelopmentSystem.DataIsValid(loaded));
        }

        private static CareerSaveData CreateCareer()
        {
            var club = WorldDatabase.GetLeagueClubs(WorldDatabase.DefaultLeagueId)[0];
            var save = new CareerSaveData
            {
                leagueId = WorldDatabase.DefaultLeagueId,
                managedClubId = club.Id,
                transferBudget = 15000000
            };
            CareerLeagueSystem.EnsureStandings(save);
            CareerTransferSystem.EnsureContracts(save);
            return save;
        }
    }
}
