using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class CareerSaveSystemTests
    {
        private const string SaveKey = "fc2026.career.save.v1";

        [SetUp]
        public void SetUp()
        {
            CareerSaveSystem.Delete();
        }

        [TearDown]
        public void TearDown()
        {
            CareerSaveSystem.Delete();
        }

        [Test]
        public void SaveAndLoadPreserveCareerProgressAndContracts()
        {
            var save = CreateCareer();
            save.transferBudget = 1234567;
            Assert.IsTrue(CareerSaveSystem.Save(save));

            var loaded = CareerSaveSystem.Load();

            Assert.IsNotNull(loaded);
            Assert.AreEqual(save.managedClubId, loaded.managedClubId);
            Assert.AreEqual(1234567, loaded.transferBudget);
            Assert.AreEqual(save.season, loaded.season);
            Assert.AreEqual(save.contracts.Length, loaded.contracts.Length);
            Assert.IsTrue(CareerTransferSystem.DataIsValid(loaded));
        }

        [Test]
        public void CorruptPrimarySaveRestoresPreviousBackup()
        {
            var save = CreateCareer();
            save.transferBudget = 8000000;
            Assert.IsTrue(CareerSaveSystem.Save(save));

            save.transferBudget = 3000000;
            Assert.IsTrue(CareerSaveSystem.Save(save));

            PlayerPrefs.SetString(SaveKey, "{corrupt-json");
            PlayerPrefs.Save();

            var recovered = CareerSaveSystem.Load();

            Assert.IsNotNull(recovered);
            Assert.AreEqual(8000000, recovered.transferBudget);
            Assert.IsTrue(CareerTransferSystem.DataIsValid(recovered));
        }


        [Test]
        public void NewerSchemaSaveIsPreservedWithoutDowngradeOrBackupRestore()
        {
            const string futureSave = "{\"schemaVersion\":999}";
            PlayerPrefs.SetString(SaveKey, futureSave);
            PlayerPrefs.Save();

            var loaded = CareerSaveSystem.Load();

            Assert.IsNull(loaded);
            Assert.AreEqual(futureSave, PlayerPrefs.GetString(SaveKey));
        }


        [Test]
        public void VersionSevenSaveMigratesWithInitializedPlayerDevelopment()
        {
            var save = CreateCareer();
            save.schemaVersion = 7;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
            PlayerPrefs.Save();

            var loaded = CareerSaveSystem.Load();

            Assert.IsNotNull(loaded);
            Assert.AreEqual(CareerSchema.Version, loaded.schemaVersion);
            Assert.AreEqual(CareerTransferSystem.GetSquad(loaded, loaded.managedClubId).Length,
                loaded.playerDevelopment.Length);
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
            return save;
        }
    }
}
