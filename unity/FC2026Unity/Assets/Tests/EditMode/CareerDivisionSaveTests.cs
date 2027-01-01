using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using League = FC2026.Core.CareerLeagueSystem;

namespace FC2026.Tests
{
    public sealed class CareerDivisionSaveTests : CareerSaveTestBase
    {
        private static CareerSaveData Start(bool lower)
        {
            var league = lower ? WorldDatabase.GetSecondLeagueForCountry("uga") : WorldDatabase.GetDefaultLeague();
            var save = new CareerSaveData
            {
                twoDivisions = true,
                leagueId = league.Id,
                managedClubId = WorldDatabase.GetLeagueClubs(league.Id)[0].Id
            };
            League.EnsureStandings(save);
            return Reload(save);
        }

        private static CareerSaveData Reload(CareerSaveData save)
        {
            Assert.IsTrue(CareerSaveSystem.Save(save));
            var loaded = CareerSaveSystem.Load();
            Assert.IsNotNull(loaded);
            return loaded;
        }

        [Test]
        public void VersionThirteenKeepsTheExistingSingleDivisionSeasonAndNationalRecord()
        {
            string league = WorldDatabase.DefaultLeagueId;
            string club = WorldDatabase.GetLeagueClubs(league)[4].Id;
            PlayerPrefs.SetString(SaveKey,
                "{\"schemaVersion\":13,\"season\":3,\"ageBaselineSeason\":1,\"matchweek\":6," +
                "\"played\":5,\"wins\":2,\"draws\":1,\"losses\":2,\"transferBudget\":3500000," +
                "\"nations\":{\"starters\":[],\"results\":[],\"titles\":1,\"lastTitleSeason\":2}," +
                $"\"leagueId\":\"{league}\",\"managedClubId\":\"{club}\"}}");

            var save = CareerSaveSystem.Load();
            Assert.IsNotNull(save);
            Assert.AreEqual(CareerSchema.Version, save.schemaVersion);
            Assert.IsFalse(save.twoDivisions);
            Assert.IsEmpty(save.otherStandings);
            Assert.AreEqual(club, save.managedClubId);
            Assert.AreEqual(3, save.season);
            Assert.AreEqual(6, save.matchweek);
            Assert.AreEqual(3500000, save.transferBudget);
            Assert.AreEqual(1, save.nations.titles);
            Assert.AreEqual(WorldDatabase.GetFixtureForClub(league, club, 6), League.GetUserFixture(save));
            Assert.IsTrue(League.CompleteNextFixture(save, 1, 0));
            var loaded = Reload(save);
            Assert.IsFalse(loaded.twoDivisions);
            Assert.AreEqual(7, loaded.matchweek);
            Assert.AreEqual(3, loaded.wins);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PromotionOrRelegationKeepsClubSquadAndPreviousDivisionReports(bool promoted)
        {
            var save = Start(promoted);
            string club = save.managedClubId;
            var players = CareerTransferSystem.GetSquad(save, club).Select(p => p.Id).ToArray();
            var goals = new MatchGoalLog();
            int side = promoted ? 1 : -1;
            goals.Record(side, 0, 12, new GoalPlayer(side, 9, "Kato", 1, 2), default, "Header");
            // The winning club plays every cup round. The losing club exits in round one.
            int games = WorldDatabase.MatchweeksPerSeason + (promoted ? CareerCupSystem.Rounds : 1);
            for (int i = 0; i < games; i++)
            {
                var next = League.GetNextFixture(save);
                var report = CareerMatchReport.Capture(save, next, goals.Goals, 50, 4, 4, 2, 2, 6, 6);
                Assert.IsNotNull(report);
                Assert.IsTrue(report.TryApply(save));
                if (save.cupPending && save.cupRound == 1)
                {
                    save = Reload(save);
                    Assert.AreEqual(CareerFixtureKind.Cup, League.GetNextFixture(save).Kind);
                    Assert.IsTrue(save.otherStandings.All(row => row.played == save.matchweek));
                }
            }

            save = Reload(save);
            Assert.IsTrue(save.twoDivisions);
            Assert.AreEqual(promoted ? "uga-top" : "uga-d2", save.leagueId);
            Assert.AreEqual(club, save.managedClubId);
            Assert.AreEqual(2, save.season);
            Assert.AreEqual(1, save.matchweek);
            Assert.IsTrue(CareerDivisions.HasHistory(save));
            Assert.AreEqual(promoted ? "uga-d2" : "uga-top", CareerDivisions.TableLeague(save, true, false).Id);
            var final = CareerDivisions.Table(save, true, false);
            Assert.AreEqual(club, final[promoted ? 0 : final.Length - 1].clubId);
            Assert.IsTrue(final.All(row => row.played == 30));
            Assert.AreEqual(30, promoted ? save.wins : save.losses);
            CollectionAssert.AreEquivalent(players, CareerTransferSystem.GetSquad(save, club).Select(p => p.Id));
            Assert.AreEqual(games, save.matchReports.Length);
            Assert.IsTrue(save.matchReports.All(r => r.season == 1 && r.managedClubId == club));
            Assert.AreEqual("Kato", save.matchReports.Last().ReadGoals().Single().Scorer.Name);
            Assert.IsTrue(save.standings.Concat(save.otherStandings).All(row => row.played == 0));
            var current = League.GetClubs(save).Select(c => c.Id).ToArray();
            var other = League.GetClubs(save, true).Select(c => c.Id).ToArray();
            CollectionAssert.Contains(current, club);
            Assert.AreEqual(32, current.Union(other).Count());
            CollectionAssert.Contains(current, League.GetNextFixture(save).OpponentClubId);
            Assert.IsTrue(League.CompleteNextFixture(save, 1, 1));
            save = Reload(save);
            Assert.IsTrue(save.standings.Concat(save.otherStandings).All(row => row.played == 1));
            Assert.IsTrue(save.lastDivision1.Concat(save.lastDivision2).All(row => row.played == 30));
            save.lastDivision2[0].clubId = "bad-id";
            save = Reload(save);
            Assert.IsFalse(CareerDivisions.HasHistory(save));
            Assert.AreEqual(2, save.matchweek);
        }

        [Test]
        public void ClubInBothDivisionsCannotReplaceTheLastValidSave()
        {
            var save = Start(false);
            Assert.IsTrue(League.CompleteNextFixture(save, 2, 0));
            save = Reload(save);
            string before = PlayerPrefs.GetString(SaveKey);
            save.otherStandings[0].clubId = save.standings[0].clubId;
            Assert.IsFalse(CareerSaveSystem.Save(save));
            Assert.AreEqual(before, PlayerPrefs.GetString(SaveKey));
            var recovered = CareerSaveSystem.Load();
            Assert.AreEqual(2, recovered.matchweek);
            Assert.AreEqual(32, recovered.standings.Concat(recovered.otherStandings)
                .Select(row => row.clubId).Distinct().Count());
        }

        [Test]
        public void MissingMidseasonTableRestoresBothTablesFromTheBackup()
        {
            var save = Start(true);
            Assert.IsTrue(League.CompleteNextFixture(save, 2, 1));
            save = Reload(save);
            Assert.IsTrue(League.CompleteNextFixture(save, 0, 0));
            Assert.IsTrue(CareerSaveSystem.Save(save));
            // Damage only the primary slot. The backup still has one game played in each division.
            save.otherStandings = System.Array.Empty<CareerClubStanding>();
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));

            var recovered = CareerSaveSystem.Load();
            Assert.IsNotNull(recovered);
            Assert.AreEqual(2, recovered.matchweek);
            Assert.AreEqual("uga-d2", recovered.leagueId);
            Assert.AreEqual(16, recovered.otherStandings.Length);
            Assert.IsTrue(recovered.standings.Concat(recovered.otherStandings).All(row => row.played == 1));
            Assert.AreEqual(2, CareerSaveSystem.Load().matchweek);
        }
    }
}
