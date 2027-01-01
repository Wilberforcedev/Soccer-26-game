using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class CareerMatchReportTests : CareerSaveTestBase
    {
        private static readonly GoalPlayer Striker = new(1, 9, "Kato", 8, 3);
        private static readonly GoalPlayer Winger = new(1, 7, "Nsubuga", 21, 2);

        private static CareerSaveData CreateCareer(int week = 1)
        {
            CareerTransferSystem.Invalidate();
            var league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                leagueId = league,
                managedClubId = WorldDatabase.GetFixtures(league)[0].AwayClubId,
                matchweek = week
            };
            CareerLeagueSystem.EnsureStandings(save);
            CareerCupSystem.ResetForSeason(save);
            return save;
        }

        private static CareerMatchReport Capture(CareerSaveData save, MatchGoalLog log)
        {
            var report = CareerMatchReport.Capture(save, CareerLeagueSystem.GetNextFixture(save), log.Goals,
                58, 11, 7, 5, 3, 8, 10);
            Assert.IsNotNull(report);
            return report;
        }

        [TestCase(3, 1, 0, 0, "W")]
        [TestCase(0, 2, 0, 0, "L")]
        [TestCase(1, 1, 0, 0, "D")]
        [TestCase(0, 0, 5, 4, "W")]
        [TestCase(2, 2, 3, 4, "L")]
        public void FormUsesTheManagedSideAndIncludesShootouts(int scored, int conceded,
            int penalties, int opponentPenalties, string expected)
        {
            var report = new CareerMatchReport
            {
                userIsHome = false,
                cupRound = penalties == 0 ? 0 : 1,
                userGoals = scored,
                opponentGoals = conceded,
                userPenalties = penalties,
                opponentPenalties = opponentPenalties
            };
            Assert.AreEqual(expected, report.ResultLetter);
        }

        [Test]
        public void VersionEightCareerStartsWithNoInventedResults()
        {
            var save = CreateCareer();
            string legacy = "{\"schemaVersion\":8,\"season\":3,\"matchweek\":4,\"played\":3,\"wins\":2,\"draws\":1," +
                $"\"leagueId\":\"{save.leagueId}\",\"managedClubId\":\"{save.managedClubId}\"}}";
            PlayerPrefs.SetString(SaveKey, legacy);

            var loaded = CareerSaveSystem.Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(CareerSchema.Version, loaded.schemaVersion);
            Assert.AreEqual(save.managedClubId, loaded.managedClubId);
            Assert.AreEqual(3, loaded.season);
            Assert.AreEqual(4, loaded.matchweek);
            Assert.AreEqual(2, loaded.wins);
            Assert.IsEmpty(loaded.matchReports);
        }

        [Test]
        public void AwayWinRoundTripsWithTheManagedClubOnTheLeftAndOriginalGoalDetails()
        {
            var save = CreateCareer();
            var defender = new GoalPlayer(1, 4, "Okello", 4, 1);
            var log = new MatchGoalLog();
            log.Record(1, 0, 7, Striker, Winger, "Header");
            log.Record(-1, 1, 58, defender, default, "");
            log.Record(1, 1, 89, Striker, default, "Penalty");
            var report = Capture(save, log);
            // Clear the live log before applying the report to expose any shared goal list.
            log.Clear();
            Assert.IsTrue(report.TryApply(save));
            Assert.IsTrue(CareerSaveSystem.Save(save));

            var loaded = CareerSaveSystem.Load();
            var saved = loaded.matchReports.Single();
            Assert.IsFalse(saved.userIsHome);
            Assert.AreEqual(2, saved.userGoals);
            Assert.AreEqual(1, saved.opponentGoals);
            Assert.AreEqual(3, loaded.standings.Single(t => t.clubId == saved.managedClubId).Points);
            Assert.AreEqual(1, loaded.standings.Single(t => t.clubId == saved.opponentClubId).goalsFor);
            CollectionAssert.AreEqual(new[] { 58, 11, 7, 5, 3, 8, 10 }, new[] {
                saved.possession, saved.userShots, saved.opponentShots, saved.userOnTarget,
                saved.opponentOnTarget, saved.userTackles, saved.opponentTackles });

            var goals = saved.ReadGoals();
            CollectionAssert.AreEqual(new[] { 8, 59, 90 }, goals.Select(g => g.Minute));
            Assert.AreEqual(Striker, goals[0].Scorer);
            Assert.AreEqual(Winger, goals[0].Assist);
            Assert.AreEqual("Header", goals[0].Detail);
            Assert.IsTrue(goals[1].OwnGoal);
            Assert.AreEqual(defender, goals[1].Scorer);
            Assert.IsFalse(goals[1].Assist.Known);
            Assert.AreEqual(1, goals[1].HomeScore);
            Assert.AreEqual(1, goals[1].AwayScore);
            Assert.AreEqual("Penalty", goals[2].Detail);
        }

        [Test]
        public void SameWeekLeagueAndCupRemainSeparateAndCannotBeAppliedTwice()
        {
            int week = CareerCupSystem.WeekForRound(1);
            var save = CreateCareer(week);
            var log = new MatchGoalLog();
            var league = Capture(save, log);
            Assert.IsTrue(league.TryApply(save));
            Assert.IsTrue(save.cupPending);
            Assert.IsFalse(league.TryApply(save));
            Assert.IsTrue(save.cupPending);

            var cup = Capture(save, log);
            Assert.IsTrue(cup.TryApply(save));
            Assert.IsFalse(cup.TryApply(save));
            Assert.AreEqual(week + 1, save.matchweek);
            Assert.AreEqual(1, save.played);
            Assert.AreEqual(2, save.matchReports.Length);
            Assert.AreEqual(1, save.matchReports[0].cupRound);
            Assert.AreEqual(0, save.matchReports[1].cupRound);
            Assert.IsTrue(save.matchReports.All(r => r.matchweek == week && r.ReadGoals().Count == 0));
            Assert.AreNotEqual(cup.userPenalties, cup.opponentPenalties);
            Assert.AreEqual(save.cupUserPenalties[0], cup.userPenalties);
            Assert.AreEqual(save.cupOpponentPenalties[0], cup.opponentPenalties);
            Assert.AreEqual(0, league.userPenalties + league.opponentPenalties);
        }

        [Test]
        public void CupFinalSurvivesSeasonRolloverAndOnlyTheOldestResultDropsOff()
        {
            var save = CreateCareer();
            var log = new MatchGoalLog();
            log.Record(1, 0, 14, Striker, Winger, "");
            int fixtures = WorldDatabase.MatchweeksPerSeason + CareerCupSystem.Rounds;
            for (int i = 1; i < fixtures; i++)
                Assert.IsTrue(Capture(save, log).TryApply(save));

            var tie = CareerCupSystem.GetUserTie(save);
            Assert.AreEqual(CareerCupSystem.Rounds, tie.Round);
            var expected = CareerCupSystem.SimulateShootout(save, tie, tie.Round);
            // An empty goal log makes the final a draw, forcing the shootout across the season boundary.
            Assert.IsTrue(Capture(save, new MatchGoalLog()).TryApply(save));
            Assert.AreEqual(2, save.season);
            Assert.AreEqual(1, save.matchweek);
            Assert.AreEqual(1, save.matchReports.Last().matchweek);
            Assert.IsTrue(Capture(save, log).TryApply(save));
            Assert.AreEqual(CareerMatchReport.MaxReports, save.matchReports.Length);
            Assert.AreEqual(2, save.matchReports.Last().matchweek);
            Assert.AreEqual(2, save.matchReports[0].season);
            var final = save.matchReports[1];
            Assert.AreEqual(1, final.season);
            Assert.AreEqual(WorldDatabase.MatchweeksPerSeason, final.matchweek);
            Assert.AreEqual(tie.Round, final.cupRound);
            Assert.AreEqual(tie.OpponentFor(save.managedClubId), final.opponentClubId);
            Assert.AreEqual(expected.UserScore, final.userPenalties);
            Assert.AreEqual(expected.OpponentScore, final.opponentPenalties);
        }

        [Test]
        public void StaleOrInconsistentResultCannotAdvanceTheCalendar()
        {
            var save = CreateCareer();
            var report = Capture(save, new MatchGoalLog());
            report.season++;
            Assert.IsFalse(report.TryApply(save));
            report.season--;
            report.userGoals++;
            Assert.IsFalse(report.TryApply(save));
            Assert.IsEmpty(save.matchReports);
            Assert.AreEqual(1, save.matchweek);
            Assert.IsTrue(save.standings.All(t => t.played == 0));
        }

        [Test]
        public void MalformedReportDoesNotEraseOtherResultsOrChangeTheTable()
        {
            var save = CreateCareer();
            var log = new MatchGoalLog();
            Assert.IsTrue(Capture(save, log).TryApply(save));
            Assert.IsTrue(Capture(save, log).TryApply(save));
            save.matchReports[0].userGoals = -1;
            CareerMatchReport.Normalize(save);
            Assert.AreEqual(1, save.matchReports.Single().matchweek);
            Assert.AreEqual(2, save.played);
            Assert.AreEqual(3, save.matchweek);
        }
    }
}
