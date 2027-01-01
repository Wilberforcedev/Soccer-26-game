using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    // Editor tests share the game's preferences. Restore both existing slots
    // after each case, including when an assertion fails.
    [NonParallelizable]
    public abstract class CareerSaveTestBase
    {
        protected const string SaveKey = "fc2026.career.save.v1";
        private const string BackupKey = SaveKey + ".backup";
        private string primary, backup;

        [SetUp]
        public void SetUp()
        {
            primary = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            backup = PlayerPrefs.HasKey(BackupKey) ? PlayerPrefs.GetString(BackupKey) : null;
            CareerSaveSystem.Delete();
        }

        [TearDown]
        public void TearDown()
        {
            CareerSaveSystem.Delete();
            if (primary != null)
                PlayerPrefs.SetString(SaveKey, primary);
            if (backup != null)
                PlayerPrefs.SetString(BackupKey, backup);
            PlayerPrefs.Save();
        }
    }

    public sealed class CareerSaveSystemTests : CareerSaveTestBase
    {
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

            // The second save puts 8 million in the backup. The recovered balance tells us which slot was read.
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
