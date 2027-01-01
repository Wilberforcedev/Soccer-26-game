using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using Facilities = FC2026.Core.CareerFacilitySystem;

namespace FC2026.Tests
{
    public sealed class CareerFacilityTests : CareerSaveTestBase
    {
        [TestCase(ClubFacility.TrainingGround)]
        [TestCase(ClubFacility.YouthAcademy)]
        public void FailedUpgradeCanBeRetriedButTheSameQuoteCannotSpendTwice(ClubFacility facility)
        {
            var save = new CareerSaveData { leagueId = WorldDatabase.DefaultLeagueId };
            Assert.IsTrue(CareerSaveSystem.Save(save));
            Assert.IsTrue(Facilities.UpgradeAndSave(save, facility, 0, CareerSaveSystem.Save, out _));
            int budget = save.transferBudget;

            Assert.IsFalse(Facilities.UpgradeAndSave(save, facility, 1, _ => false, out _));
            foreach (var current in new[] { save, CareerSaveSystem.Load() })
            {
                Assert.AreEqual(1, Facilities.Level(current, facility));
                Assert.AreEqual(budget, current.transferBudget);
            }

            Assert.IsTrue(Facilities.UpgradeAndSave(save, facility, 1, CareerSaveSystem.Save, out _));
            // Reuse the level-one quote to reproduce a second tap after the first purchase succeeded.
            Assert.IsFalse(Facilities.UpgradeAndSave(save, facility, 1, CareerSaveSystem.Save, out _));
            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(2, Facilities.Level(loaded, facility));
            Assert.AreEqual(budget - Facilities.NextCost(facility, 1), loaded.transferBudget);
            Assert.AreEqual(0, Facilities.AcademyLevelFor(loaded, loaded.season));
            Assert.AreEqual(facility == ClubFacility.YouthAcademy ? 2 : 0,
                Facilities.AcademyLevelFor(loaded, loaded.season + 1));
            Assert.AreEqual(facility == ClubFacility.TrainingGround ? 35 : 25, Facilities.TrainingPoints(loaded));
        }

        [Test]
        public void InvalidFacilityLevelsAndIntakeDatesCannotOverwriteAValidCareer()
        {
            var save = new CareerSaveData { leagueId = WorldDatabase.DefaultLeagueId, season = 3 };
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var original = PlayerPrefs.GetString(SaveKey);
            save.trainingGroundLevel = 4;
            Assert.IsFalse(CareerSaveSystem.Save(save));
            save.trainingGroundLevel = 0;
            foreach (var dates in new[] { new[] { 1 }, new[] { 5 }, new[] { 3, 2 }, new[] { 2, 2, 2, 2 } })
            {
                save.academyUpgradeSeasons = dates;
                Assert.IsFalse(CareerSaveSystem.Save(save));
            }
            Assert.AreEqual(original, PlayerPrefs.GetString(SaveKey));
        }

        [Test]
        public void VersionTenSaveKeepsTheChosenStarterAndReceivesNoFreeUpgrades()
        {
            var league = WorldDatabase.DefaultLeagueId;
            var club = WorldDatabase.GetLeagueClubs(league)[0];
            var starter = WorldDatabase.GetSquad(club.Id).First().Id;
            var legacy = "{\"schemaVersion\":10,\"season\":4,\"matchweek\":7,\"transferBudget\":1234567," +
                $"\"leagueId\":\"{league}\",\"managedClubId\":\"{club.Id}\",\"nextStarterId\":\"{starter}\"}}";
            PlayerPrefs.SetString(SaveKey, legacy);

            var loaded = CareerSaveSystem.Load();
            Assert.AreEqual(CareerSchema.Version, loaded.schemaVersion);
            Assert.AreEqual(4, loaded.season);
            Assert.AreEqual(7, loaded.matchweek);
            Assert.AreEqual(1234567, loaded.transferBudget);
            Assert.AreEqual(starter, loaded.nextStarterId);
            Assert.AreEqual(0, Facilities.Level(loaded, ClubFacility.TrainingGround));
            Assert.AreEqual(0, Facilities.Level(loaded, ClubFacility.YouthAcademy));
            Assert.AreEqual(25, Facilities.TrainingPoints(loaded));
            Assert.AreEqual(CareerSchema.Version, JsonUtility.FromJson<CareerSaveData>(
                PlayerPrefs.GetString(SaveKey)).schemaVersion);
        }
    }
}
