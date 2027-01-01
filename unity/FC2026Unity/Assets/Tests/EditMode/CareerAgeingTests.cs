using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using Transfers = FC2026.Core.CareerTransferSystem;

namespace FC2026.Tests
{
    public sealed class CareerAgeingTests : CareerSaveTestBase
    {
        private static CareerSaveData Career(int season, int baseline = 1)
        {
            var league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                leagueId = league,
                managedClubId = WorldDatabase.GetLeagueClubs(league)[0].Id,
                season = season,
                ageBaselineSeason = baseline,
                transferBudget = 100000000
            };
            Assert.IsTrue(CareerSaveSystem.Save(save));
            return save;
        }

        private static CareerSaveData NextSeason(CareerSaveData save)
        {
            int previous = save.season;
            save.matchweek = WorldDatabase.MatchweeksPerSeason;
            CareerLeagueSystem.AdvanceCalendar(save);
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var loaded = CareerSaveSystem.Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(previous + 1, loaded.season);
            Assert.IsTrue(Transfers.DataIsValid(loaded));
            Assert.IsTrue(CareerDevelopmentSystem.DataIsValid(loaded));
            return loaded;
        }

        private static void AssertRetired(CareerSaveData save, string id)
        {
            Assert.IsNull(Transfers.ResolvePlayer(save, id));
            Assert.IsFalse(save.playerMoves.Any(move => move.playerId == id));
            Assert.IsFalse(save.contracts.Any(contract => contract.playerId == id));
            Assert.IsFalse(save.playerDevelopment.Any(record => record.playerId == id));
            Assert.AreNotEqual(id, save.nextStarterId);
            Assert.IsFalse(Transfers.SignPlayer(save, id, out _));
        }

        [Test]
        public void VersionElevenStartsAgeingAtMigrationAndPersistsThatSeason()
        {
            var save = Career(38, 38);
            var original = WorldDatabase.GetSquad(save.managedClubId);
            save.schemaVersion = 11;
            // Remove the field entirely so the loader has to infer the baseline from the old save.
            var legacy = JsonUtility.ToJson(save).Replace("\"ageBaselineSeason\":38,", "");
            StringAssert.DoesNotContain("ageBaselineSeason", legacy);
            PlayerPrefs.SetString(SaveKey, legacy);

            var migrated = CareerSaveSystem.Load();
            Assert.IsNotNull(migrated);
            Assert.AreEqual(CareerSchema.Version, migrated.schemaVersion);
            Assert.AreEqual(38, migrated.ageBaselineSeason);
            var squad = Transfers.GetSquad(migrated, migrated.managedClubId);
            foreach (var source in original)
            {
                var player = squad.Single(p => p.Id == source.Id);
                Assert.AreEqual(source.Age, player.Age);
                Assert.AreEqual(source.Pace, player.Pace);
                Assert.AreEqual(source.Overall, player.Overall);
            }

            var next = NextSeason(migrated);
            Assert.AreEqual(38, next.ageBaselineSeason);
            var older = Transfers.GetSquad(next, next.managedClubId);
            foreach (var source in original)
                Assert.AreEqual(source.Age + 1, older.Single(p => p.Id == source.Id).Age);
        }

        [Test]
        public void PromotedGraduateRetiresWithoutPassingOnTrainingOrAStarterSlot()
        {
            var save = Career(3);
            var graduate = CareerAcademySystem.Intake(save)[1].Player;
            Assert.IsTrue(CareerAcademySystem.Promote(save, graduate.Id, out var message), message);
            for (var week = 1; week <= 5; week++)
            {
                save.matchweek = week;
                Assert.IsTrue(CareerDevelopmentSystem.TrainPlayer(save, graduate.Id,
                    CareerTrainingFocus.Passing, out _));
            }

            // Jump to the final playing season, then use the normal calendar rollover.
            save.season += 39 - graduate.Age;
            save.nextStarterId = graduate.Id;
            Assert.IsTrue(CareerSaveSystem.Save(save));
            save = CareerSaveSystem.Load();
            var veteran = Transfers.GetSquad(save, save.managedClubId).Single(p => p.Id == graduate.Id);
            Assert.AreEqual(39, veteran.Age);
            Assert.AreEqual(graduate.Passing + 1, veteran.Passing);
            Assert.AreEqual(graduate.Id, save.nextStarterId);
            Assert.IsFalse(Transfers.RenewContract(save, graduate.Id, out _));
            Assert.AreEqual(save.season, Transfers.ContractExpiry(save, graduate.Id));

            var next = NextSeason(save);
            AssertRetired(next, graduate.Id);
            Assert.IsEmpty(next.nextStarterId);
            string id = graduate.Id + "-R1";
            var replacement = Transfers.GetSquad(next, next.managedClubId).Single(p => p.Id == id);
            Assert.AreEqual(19, replacement.Age);
            Assert.AreEqual(graduate.Position, replacement.Position);
            Assert.AreNotEqual(graduate.Name, replacement.Name);
            Assert.Greater(Transfers.ContractExpiry(next, id), next.season);
            var record = next.playerDevelopment.Single(entry => entry.playerId == id);
            Assert.AreEqual(0, record.passingBonus);
            Assert.AreEqual(0, record.trainingPoints);
            Assert.AreEqual(0, record.lastTrainedSeason);
            Assert.AreEqual(0, record.fatigue);
            Assert.AreEqual(CareerDevelopmentSystem.InitialPotential(replacement), record.potential);
            Assert.AreEqual(Transfers.ResolvePlayer(next, id).Passing, replacement.Passing);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReplacementKeepsTheTransferOrFreeAgentRegistration(bool release)
        {
            var sellingClub = WorldDatabase.GetLeagueClubs(WorldDatabase.DefaultLeagueId)[1];
            var source = WorldDatabase.GetSquad(sellingClub.Id).OrderByDescending(p => p.Age).First();
            string originalId = source.Id;
            int originalAge = source.Age;
            int originalPace = source.Pace;
            // Season one uses the generated age. This puts the signing at 39 just before the next rollover.
            var save = Career(40 - originalAge);
            Assert.IsTrue(Transfers.SignPlayer(save, originalId, out var message), message);
            if (release)
                Assert.IsTrue(Transfers.ReleasePlayer(save, originalId, out _));
            Assert.IsTrue(CareerSaveSystem.Save(save));
            save = CareerSaveSystem.Load();
            Assert.AreEqual(39, Transfers.ResolvePlayer(save, originalId).Age);
            Assert.AreEqual(release ? 0 : save.season, Transfers.ContractExpiry(save, originalId));

            var next = NextSeason(save);
            AssertRetired(next, originalId);
            string id = originalId + "-R1";
            var registration = next.playerMoves.Single(move => move.playerId == id);
            Assert.AreEqual(release ? string.Empty : next.managedClubId, registration.clubId);
            Assert.AreEqual(next.season, registration.season);
            Assert.AreEqual(0, registration.fee);
            Assert.AreEqual(19, Transfers.ResolvePlayer(next, id).Age);
            Assert.AreEqual(release, Transfers.IsFreeAgent(next, id));
            Assert.IsFalse(Transfers.GetSquad(next, sellingClub.Id).Any(p => p.Id == id));
            Assert.AreEqual(release ? 0 : 1, Transfers.GetSquad(next, next.managedClubId).Count(p => p.Id == id));
            Assert.AreEqual(release ? 1 : 0, Transfers.GetMarket(next).Count(t => t.Player.Id == id && t.Price == 0));

            var unchanged = WorldDatabase.GetPlayer(originalId);
            Assert.AreEqual(originalId, unchanged.Id);
            Assert.AreEqual(sellingClub.Id, unchanged.ClubId);
            Assert.AreEqual(originalAge, unchanged.Age);
            Assert.AreEqual(originalPace, unchanged.Pace);
        }
    }
}
