using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class CareerAcademyTests : CareerSaveTestBase
    {
        private static CareerSaveData CreateCareer()
        {
            var league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                leagueId = league,
                managedClubId = WorldDatabase.GetLeagueClubs(league)[0].Id
            };
            Assert.IsTrue(CareerSaveSystem.Save(save));
            return save;
        }

        [Test]
        public void FailedPromotionSaveRestoresTheSquadAndAllowsOneRetry()
        {
            var save = CreateCareer();
            var id = CareerAcademySystem.Intake(save)[0].Player.Id;
            Assert.IsFalse(CareerAcademySystem.PromoteAndSave(save, id, _ => false, out _));

            // Check the live career first. Reloading alone could hide a leftover contract or development record.
            foreach (var career in new[] { save, CareerSaveSystem.Load() })
            {
                Assert.IsTrue(CareerAcademySystem.Intake(career).Any(p => p.Player.Id == id));
                Assert.IsFalse(CareerTransferSystem.GetSquad(career, career.managedClubId).Any(p => p.Id == id));
                Assert.AreEqual(0, CareerTransferSystem.ContractExpiry(career, id));
                Assert.AreEqual(0, CareerDevelopmentSystem.Potential(career, id));
            }

            Assert.IsTrue(CareerAcademySystem.PromoteAndSave(save, id, CareerSaveSystem.Save, out var message), message);
            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(1, CareerTransferSystem.GetSquad(loaded, loaded.managedClubId).Count(p => p.Id == id));
            Assert.IsFalse(CareerAcademySystem.Promote(loaded, id, out _));
        }

        [Test]
        public void NewSeasonRefreshesTheIntakeAndPreservesTrainingBonuses()
        {
            var save = CreateCareer();
            var intake = CareerAcademySystem.Intake(save);
            var player = intake[0].Player;
            Assert.IsTrue(CareerAcademySystem.Promote(save, player.Id, out var message), message);
            for (int week = 1; week <= 4; week++)
            {
                save.matchweek = week;
                Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Passing, out _));
            }

            save.matchweek = WorldDatabase.MatchweeksPerSeason;
            CareerLeagueSystem.AdvanceCalendar(save);
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(2, loaded.season);
            var next = CareerAcademySystem.Intake(loaded);
            Assert.AreEqual(4, next.Length);
            Assert.IsEmpty(next.Select(p => p.Player.Id).Intersect(intake.Select(p => p.Player.Id)));
            Assert.IsFalse(CareerAcademySystem.Promote(loaded, intake[1].Player.Id, out _));
            var graduate = CareerTransferSystem.GetSquad(loaded, loaded.managedClubId).Single(p => p.Id == player.Id);
            Assert.AreEqual(player.Name, graduate.Name);
            Assert.AreEqual(player.FaceVariant, graduate.FaceVariant);
            Assert.AreEqual(player.Passing + 1, graduate.Passing);
            Assert.AreEqual(intake[0].Potential, CareerDevelopmentSystem.Potential(loaded, player.Id));
        }

        [Test]
        public void VersionNineKeepsResultsAndTrainingWithAnUnclaimedIntake()
        {
            var save = CreateCareer();
            var report = CareerMatchReport.Capture(save, CareerLeagueSystem.GetNextFixture(save),
                new MatchGoalLog().Goals, 50, 1, 1, 0, 0, 2, 3);
            Assert.IsTrue(report.TryApply(save));
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId).First(p => p.Age <= 29);
            Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(save, player.Id, CareerTrainingFocus.Pace, out _));
            save.schemaVersion = 9;
            var oldJson = JsonUtility.ToJson(save).Replace("\"nextStarterId\":\"\",", "");
            PlayerPrefs.SetString(SaveKey, oldJson);

            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(CareerSchema.Version, loaded.schemaVersion);
            Assert.IsEmpty(loaded.nextStarterId);
            Assert.AreEqual(2, loaded.matchweek);
            Assert.AreEqual(1, loaded.matchReports.Length);
            Assert.AreEqual(25, loaded.playerDevelopment.Single(p => p.playerId == player.Id).trainingPoints);
            Assert.AreEqual(4, CareerAcademySystem.Intake(loaded).Length);
        }

        [Test]
        public void NextStarterSurvivesReloadAndIsConsumedOncePerFixtureEvenOnCupWeeks()
        {
            var save = CreateCareer();
            save.matchweek = CareerCupSystem.WeekForRound(1);
            var id = CareerAcademySystem.Intake(save)[3].Player.Id;
            Assert.IsFalse(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            Assert.IsTrue(CareerAcademySystem.Promote(save, id, out _));
            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            save = CareerSaveSystem.Load();
            Assert.AreEqual(id, save.nextStarterId);
            Assert.IsFalse(CareerLineup.SetNextStarter(save, string.Empty, _ => false, out _));
            Assert.AreEqual(id, save.nextStarterId);
            Assert.IsFalse(CareerLeagueSystem.CompleteNextFixture(save, -1, 0));
            Assert.AreEqual(id, save.nextStarterId);

            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.IsTrue(save.cupPending);
            Assert.IsEmpty(save.nextStarterId);
            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
            Assert.IsEmpty(save.nextStarterId);

            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            Assert.IsTrue(CareerTransferSystem.ReleasePlayer(save, id, out _));
            Assert.IsEmpty(save.nextStarterId);
        }
    }
}
