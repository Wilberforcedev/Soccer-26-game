using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using League = FC2026.Core.CareerLeagueSystem;
using Save = FC2026.Core.CareerSaveSystem;

namespace FC2026.Tests
{
    public sealed class CareerClubSimulationSaveTests : CareerSaveTestBase
    {
        private static CareerSaveData Start()
        {
            var league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                twoDivisions = true,
                leagueId = league,
                managedClubId = WorldDatabase.GetFixtures(league)[0].AwayClubId
            };
            League.EnsureStandings(save);
            Assert.IsTrue(Save.Save(save));
            return save;
        }

        private static void NominateReserve(CareerSaveData save)
        {
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var starters = CareerLineup.Select(squad, save.formationId);
            var reserve = squad.First(p => !starters.Contains(p));
            Assert.IsTrue(CareerLineup.SetNextStarter(save, reserve.Id, Save.Save, out _));
        }

        private static void RejectWithoutWriting(CareerClubSimulation preview)
        {
            // Compare the raw slot because loading it could repair data written by a stale preview.
            var before = PlayerPrefs.GetString(SaveKey);
            Assert.IsFalse(Save.TrySimulate(preview, out var updated));
            Assert.IsNull(updated);
            Assert.AreEqual(before, PlayerPrefs.GetString(SaveKey));
        }

        [Test]
        public void AwaySimulationArchivesThePreviewAndAdvancesBothTablesOnce()
        {
            var save = Start();
            NominateReserve(save);
            var before = JsonUtility.ToJson(save);
            var preview = CareerClubSimulation.Prepare(save);
            var expected = preview.Simulate(save);
            Assert.IsNotNull(expected);
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            Assert.IsTrue(Save.TrySimulate(preview, out var updated));
            Assert.AreEqual(2, updated.matchweek);
            RejectWithoutWriting(preview);

            var loaded = Save.Load();
            var report = loaded.matchReports.Single();
            Assert.AreEqual(JsonUtility.ToJson(expected), JsonUtility.ToJson(report));
            Assert.IsTrue(report.simulated);
            Assert.IsFalse(report.userIsHome);
            Assert.IsEmpty(loaded.nextStarterId);
            var row = loaded.standings.Single(r => r.clubId == loaded.managedClubId);
            Assert.AreEqual(report.userGoals, row.goalsFor);
            Assert.AreEqual(report.opponentGoals, row.goalsAgainst);
            Assert.IsTrue(loaded.standings.Concat(loaded.otherStandings).All(r => r.played == 1));
        }

        [Test]
        public void ExistingReportWithoutSimulationFlagStaysMarkedAsPlayed()
        {
            var save = Start();
            var report = CareerMatchReport.Capture(save, League.GetNextFixture(save),
                new MatchGoalLog().Goals, 54, 6, 5, 2, 2, 4, 8);
            Assert.IsTrue(report.TryApply(save));
            save.schemaVersion = 14;
            // Strip the flag in either JSON field position to reproduce reports saved before simulation existed.
            var legacy = JsonUtility.ToJson(save).Replace("\"simulated\":false,", "")
                .Replace(",\"simulated\":false", "");
            Assert.IsFalse(legacy.Contains("\"simulated\""));
            PlayerPrefs.SetString(SaveKey, legacy);

            var loaded = Save.Load();
            Assert.IsFalse(loaded.matchReports.Single().simulated);
            Assert.IsTrue(Save.TrySimulate(CareerClubSimulation.Prepare(loaded), out _));
            var history = Save.Load().matchReports;
            Assert.AreEqual(2, history.Length);
            Assert.IsTrue(history[0].simulated);
            Assert.IsFalse(history[1].simulated);
            Assert.AreEqual(54, history[1].possession);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LaterTeamChangesInvalidateTheOldPreview(bool changeTactics)
        {
            var preview = CareerClubSimulation.Prepare(Start());
            var newer = Save.Load();
            if (changeTactics)
            {
                newer.tacticalStyle = "Attacking";
                Assert.IsTrue(Save.Save(newer));
            }
            else
            {
                NominateReserve(newer);
            }

            Assert.IsNull(preview.Simulate(newer));
            RejectWithoutWriting(preview);
            Assert.IsTrue(Save.TrySimulate(CareerClubSimulation.Prepare(newer), out var updated));
            Assert.AreEqual(1, updated.played);
        }

        [Test]
        public void ReplayingLeagueSimulationCannotConsumeTheSameWeeksCupTie()
        {
            var save = Start();
            int week = CareerCupSystem.WeekForRound(1);
            for (int i = 1; i < week; i++)
                Assert.IsTrue(League.CompleteNextFixture(save, 1, 0));
            Assert.IsTrue(Save.Save(save));
            var league = CareerClubSimulation.Prepare(save);
            Assert.IsTrue(Save.TrySimulate(league, out _));
            RejectWithoutWriting(league);

            var pending = Save.Load();
            Assert.IsTrue(pending.cupPending);
            Assert.AreEqual(week, pending.matchweek);
            Assert.IsTrue(Save.TrySimulate(CareerClubSimulation.Prepare(pending), out _));
            var loaded = Save.Load();
            Assert.AreEqual(week + 1, loaded.matchweek);
            Assert.AreEqual(week, loaded.played);
            Assert.IsFalse(loaded.cupPending);
            Assert.IsTrue(loaded.matchReports.All(r => r.simulated && r.matchweek == week));
            CollectionAssert.AreEqual(new[] { 1, 0 }, loaded.matchReports.Select(r => r.cupRound));
            Assert.IsTrue(loaded.standings.Concat(loaded.otherStandings).All(r => r.played == week));
        }

        [Test]
        public void SimulatedFinalRemainsInTheArchiveAfterSeasonRollover()
        {
            var save = Start();
            int beforeFinal = WorldDatabase.MatchweeksPerSeason + CareerCupSystem.Rounds - 1;
            for (int i = 0; i < beforeFinal; i++)
                Assert.IsTrue(League.CompleteNextFixture(save, 2, 0));
            Assert.IsTrue(Save.Save(save));
            var final = CareerClubSimulation.Prepare(save);
            Assert.IsTrue(Save.TrySimulate(final, out _));
            RejectWithoutWriting(final);

            var loaded = Save.Load();
            Assert.AreEqual(2, loaded.season);
            Assert.AreEqual(1, loaded.matchweek);
            Assert.IsTrue(CareerDivisions.HasHistory(loaded));
            var report = loaded.matchReports.Single();
            Assert.IsTrue(report.simulated);
            Assert.AreEqual(1, report.season);
            Assert.AreEqual(WorldDatabase.MatchweeksPerSeason, report.matchweek);
            Assert.AreEqual(CareerCupSystem.Rounds, report.cupRound);
        }
    }
}
