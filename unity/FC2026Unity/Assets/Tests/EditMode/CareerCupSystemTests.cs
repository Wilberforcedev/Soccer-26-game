using FC2026.Core;
using FC2026.World;
using NUnit.Framework;

namespace FC2026.Tests
{
    public sealed class CareerCupSystemTests
    {
        private static CareerSaveData CreateCareer(int matchweek = 1)
        {
            CareerTransferSystem.Invalidate();
            var clubs = WorldDatabase.GetLeagueClubs(WorldDatabase.DefaultLeagueId);
            var save = new CareerSaveData
            {
                leagueId = WorldDatabase.DefaultLeagueId,
                managedClubId = clubs[0].Id,
                season = 2,
                matchweek = matchweek,
                worldSeed = 20261222
            };
            CareerLeagueSystem.EnsureStandings(save);
            CareerCupSystem.ResetForSeason(save);
            return save;
        }

        [Test]
        public void CupRoundWeeksAndNamesStayConsistent()
        {
            var weeks = new[] { 8, 16, 24, 30 };
            var names = new[] { "ROUND OF 16", "QUARTER-FINAL", "SEMI-FINAL", "FINAL" };

            for (var round = 1; round <= CareerCupSystem.Rounds; round++)
            {
                Assert.AreEqual(round, CareerCupSystem.RoundForWeek(weeks[round - 1]));
                Assert.AreEqual(weeks[round - 1], CareerCupSystem.WeekForRound(round));
                Assert.AreEqual(names[round - 1], CareerCupSystem.RoundName(round));
            }

            Assert.AreEqual(0, CareerCupSystem.RoundForWeek(7));
            Assert.AreEqual(0, CareerCupSystem.WeekForRound(0));
            Assert.IsFalse(CareerCupSystem.IsCupWeek(31));
        }

        [Test]
        public void CupDrawIsStableAndContainsEveryManagedLeagueClubOnce()
        {
            var save = CreateCareer();
            var first = CareerCupSystem.BracketOrder(save);
            var second = CareerCupSystem.BracketOrder(save);

            Assert.AreEqual(WorldDatabase.ClubsPerLeague, first.Length);
            CollectionAssert.AreEqual(first, second);
            CollectionAssert.AllItemsAreUnique(first);
            foreach (var clubId in first)
                Assert.IsTrue(CareerLeagueSystem.IsClubInLeague(save.leagueId, clubId));
        }

        [Test]
        public void LeagueMatchweekCreatesCupFixtureAndCupResultAdvancesCalendarOnce()
        {
            var save = CreateCareer(8);

            Assert.IsTrue(CareerLeagueSystem.CompleteMatchweek(save, 2, 1));
            Assert.IsTrue(save.cupPending);
            Assert.AreEqual(8, save.matchweek);

            var next = CareerLeagueSystem.GetNextFixture(save);
            Assert.IsTrue(next.IsValid);
            Assert.AreEqual(CareerFixtureKind.Cup, next.Kind);
            Assert.AreEqual(1, next.Round);
            Assert.IsNotEmpty(next.OpponentClubId);

            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 3, 0));
            Assert.IsFalse(save.cupPending);
            Assert.AreEqual(9, save.matchweek);
            Assert.AreEqual(2, save.cupRound);
            Assert.AreEqual(next.OpponentClubId, save.cupOpponentIds[0]);
            Assert.AreEqual(3, save.cupUserGoals[0]);
            Assert.AreEqual(0, save.cupOpponentGoals[0]);
        }

        [Test]
        public void CupResultRejectsNegativeScoresWithoutChangingProgress()
        {
            var save = CreateCareer(8);
            Assert.IsTrue(CareerLeagueSystem.CompleteMatchweek(save, 1, 0));
            var opponent = CareerCupSystem.GetUserTie(save).OpponentFor(save.managedClubId);

            Assert.IsFalse(CareerCupSystem.RecordUserResult(save, -1, 0));
            Assert.IsTrue(save.cupPending);
            Assert.AreEqual(1, save.cupRound);
            Assert.AreEqual(string.Empty, save.cupOpponentIds[0]);
            Assert.AreEqual(opponent, CareerCupSystem.GetUserTie(save).OpponentFor(save.managedClubId));
        }

        [Test]
        public void PenaltyShootoutIsDeterministicForSameCareerAndTie()
        {
            var save = CreateCareer(8);
            var tie = CareerCupSystem.GetUserTie(save);

            var first = CareerCupSystem.SimulateShootout(save, tie, 1);
            var second = CareerCupSystem.SimulateShootout(save, tie, 1);

            Assert.AreEqual(first.UserScore, second.UserScore);
            Assert.AreEqual(first.OpponentScore, second.OpponentScore);
            Assert.AreNotEqual(first.UserScore, first.OpponentScore);
        }

        [Test]
        public void NormalizeRepairsCupArraysAndClosesAnExpiredPendingRound()
        {
            // Week 9 is one week past the first round. Repairing the score arrays must also clear the stale tie.
            var save = CreateCareer(9);
            save.cupOpponentIds = null;
            save.cupUserGoals = new[] { -2 };
            save.cupOpponentGoals = null;
            save.cupUserPenalties = null;
            save.cupOpponentPenalties = null;
            save.cupPending = true;

            CareerCupSystem.Normalize(save);

            Assert.AreEqual(CareerCupSystem.Rounds, save.cupOpponentIds.Length);
            Assert.AreEqual(CareerCupSystem.Rounds, save.cupUserGoals.Length);
            Assert.AreEqual(0, save.cupUserGoals[0]);
            Assert.IsFalse(save.cupPending);
            Assert.AreEqual(0, save.cupRound);
        }
    }
}
