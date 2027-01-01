using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using Cup = FC2026.Core.CareerNationsCup;
using Selection = FC2026.Core.CareerNationalSelection;

namespace FC2026.Tests
{
    public sealed class CareerNationsCupTests : CareerSaveTestBase
    {
        private static CareerSaveData Career(int week = 1)
        {
            string league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                leagueId = league,
                managedClubId = WorldDatabase.GetLeagueClubs(league)[0].Id,
                matchweek = week
            };
            Assert.IsTrue(CareerSaveSystem.Save(save));
            return save;
        }

        [Test]
        public void VersionTwelveKeepsClubProgressAndStartsAnEmptyCampaign()
        {
            string league = WorldDatabase.DefaultLeagueId;
            string club = WorldDatabase.GetLeagueClubs(league)[0].Id;
            PlayerPrefs.SetString(SaveKey,
                "{\"schemaVersion\":12,\"season\":4,\"ageBaselineSeason\":2,\"matchweek\":13," +
                "\"played\":12,\"wins\":7,\"draws\":3,\"losses\":2,\"transferBudget\":2345678," +
                "\"trainingGroundLevel\":2,\"academyUpgradeSeasons\":[3],\"honours\":[\"League 3\"]," +
                $"\"leagueId\":\"{league}\",\"managedClubId\":\"{club}\"}}");

            var migrated = CareerSaveSystem.Load();
            Assert.IsNotNull(migrated);
            Assert.AreEqual(CareerSchema.Version, migrated.schemaVersion);
            Assert.AreEqual(club, migrated.managedClubId);
            Assert.AreEqual(4, migrated.season);
            Assert.AreEqual(2, migrated.ageBaselineSeason);
            Assert.AreEqual(13, migrated.matchweek);
            Assert.AreEqual(7, migrated.wins);
            Assert.AreEqual(2345678, migrated.transferBudget);
            Assert.AreEqual(2, migrated.trainingGroundLevel);
            Assert.AreEqual(3, migrated.academyUpgradeSeasons.Single());
            Assert.AreEqual("League 3", migrated.honours.Single());
            Assert.IsEmpty(migrated.nations.starters);
            Assert.IsEmpty(migrated.nations.results);
            Assert.AreEqual(0, migrated.nations.titles);
            Assert.IsTrue(Cup.Ready(migrated));
        }

        [Test]
        public void CallUpsSurviveReloadAndFailedChangesKeepTheLastSelection()
        {
            var save = Career();
            var oldMatch = CareerNationalMatch.Prepare(save);
            var pool = Selection.Pool(save, Cup.CountryId(save));
            var ids = Selection.Lineup(pool).Select(p => p.Id).ToArray();
            string reserve = pool.Last(p => p.Position == PlayerPosition.Goalkeeper).Id;
            ids[0] = reserve;
            Assert.IsTrue(Cup.SaveStarters(save, ids, CareerSaveSystem.Save));
            // Edit the caller's array before saving again. A shared array would silently undo the keeper change.
            ids[0] = pool.First(p => p.Position == PlayerPosition.Goalkeeper).Id;
            Assert.AreEqual(reserve, save.nations.starters[0]);
            Assert.IsFalse(Cup.SaveStarters(save, ids, _ => false));
            Assert.AreEqual(reserve, save.nations.starters[0]);
            ids[2] = ids[1];
            Assert.IsFalse(Cup.SaveStarters(save, ids, CareerSaveSystem.Save));
            var loaded = CareerSaveSystem.Load();
            CollectionAssert.AreEqual(save.nations.starters, loaded.nations.starters);
            Assert.AreEqual(reserve, CareerNationalMatch.Prepare(loaded).HomeXI[0].Id);
            Assert.IsFalse(oldMatch.SaveResult(loaded, 1, 0, false, CareerSaveSystem.Save));
            Assert.IsEmpty(loaded.nations.results);
        }

        [Test]
        public void SimulationAcceptsOnlyThePredictedScoreAndCannotBeAppliedTwice()
        {
            var save = Career();
            var match = CareerNationalMatch.Prepare(save);
            var score = match.Simulate();
            Assert.IsFalse(match.SaveResult(save, score.HomeGoals + 1, score.AwayGoals, true, CareerSaveSystem.Save));
            Assert.IsTrue(match.SaveResult(save, score.HomeGoals, score.AwayGoals, true, CareerSaveSystem.Save));
            var loaded = CareerSaveSystem.Load();
            Assert.IsFalse(match.SaveResult(loaded, score.HomeGoals, score.AwayGoals, true, CareerSaveSystem.Save));
            var result = loaded.nations.results.Single();
            Assert.IsTrue(result.simulated);
            Assert.AreEqual(score.HomeGoals, result.goalsFor);
            Assert.AreEqual(score.AwayGoals, result.goalsAgainst);
        }

        [Test]
        public void ShootoutSurvivesReloadWithoutConsumingThePendingClubCupTie()
        {
            var save = Career(CareerCupSystem.WeekForRound(1));
            Assert.IsTrue(CareerLeagueSystem.CompleteMatchweek(save, 2, 0));
            var fixture = CareerLeagueSystem.GetNextFixture(save);
            Assert.AreEqual(CareerFixtureKind.Cup, fixture.Kind);
            // Nominate a club starter so accidental consumption of the pending fixture is visible after reload.
            string id = CareerTransferSystem.GetSquad(save, save.managedClubId).Last().Id;
            Assert.IsTrue(CareerLineup.SetNextStarter(save, id, CareerSaveSystem.Save, out _));
            int fitness = CareerFitnessSystem.StaminaPercent(save, id);
            var tie = Cup.Draw(save)[0][0];
            var expected = Cup.Shootout(save, 1, tie.Home, tie.Away);
            var match = CareerNationalMatch.Prepare(save);
            Assert.IsTrue(match.SaveResult(save, 1, 1, false, CareerSaveSystem.Save));

            var loaded = CareerSaveSystem.Load();
            var result = loaded.nations.results.Single();
            Assert.AreEqual(tie.Away.Id, result.opponentId);
            Assert.AreEqual(expected.UserScore, result.pensFor);
            Assert.AreEqual(expected.OpponentScore, result.pensAgainst);
            Assert.IsFalse(result.simulated);
            Assert.AreEqual(CareerCupSystem.WeekForRound(1), loaded.matchweek);
            Assert.IsTrue(loaded.cupPending);
            Assert.AreEqual(fixture.OpponentClubId, CareerLeagueSystem.GetNextFixture(loaded).OpponentClubId);
            Assert.AreEqual(id, loaded.nextStarterId);
            Assert.AreEqual(fitness, CareerFitnessSystem.StaminaPercent(loaded, id));
            Assert.AreEqual(1, loaded.played);
            Assert.AreEqual(3, loaded.standings.Single(s => s.clubId == loaded.managedClubId).Points);
            Assert.IsEmpty(loaded.matchReports);
            Assert.IsNull(CareerNationalMatch.Prepare(loaded));
        }

        [Test]
        public void FailedFinalCanBeRetriedOnceAndTheTitleSurvivesSeasonRollover()
        {
            var save = Career(Cup.Opens(3));
            var ids = Selection.Lineup(Selection.Pool(save, Cup.CountryId(save))).Select(p => p.Id).ToArray();
            Assert.IsTrue(Cup.SaveStarters(save, ids, CareerSaveSystem.Save));
            for (int round = 1; round < Cup.Rounds; round++)
            {
                var match = CareerNationalMatch.Prepare(save);
                Assert.IsTrue(match.SaveResult(save, 2, 0, false, CareerSaveSystem.Save));
                save = CareerSaveSystem.Load();
                Assert.AreEqual(round, save.nations.results.Length);
            }

            var final = CareerNationalMatch.Prepare(save);
            var before = JsonUtility.ToJson(save);
            Assert.IsFalse(final.SaveResult(save, 1, 0, false, _ => false));
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            Assert.AreEqual(2, CareerSaveSystem.Load().nations.results.Length);
            Assert.IsTrue(final.SaveResult(save, 1, 0, false, CareerSaveSystem.Save));
            save = CareerSaveSystem.Load();
            Assert.IsFalse(final.SaveResult(save, 1, 0, false, CareerSaveSystem.Save));
            Assert.AreEqual(1, save.nations.titles);
            Assert.AreEqual(Cup.CountryId(save), Cup.Draw(save)[2][0].Winner.Id);
            Assert.IsFalse(Cup.Ready(save));

            save.matchweek = WorldDatabase.MatchweeksPerSeason;
            CareerLeagueSystem.AdvanceCalendar(save);
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var next = CareerSaveSystem.Load();
            Assert.AreEqual(2, next.season);
            Assert.AreEqual(1, next.nations.titles);
            Assert.AreEqual(1, next.nations.lastTitleSeason);
            Assert.IsEmpty(next.nations.results);
            Assert.IsEmpty(next.nations.starters);
            Assert.IsTrue(Cup.Ready(next));
        }
    }
}
