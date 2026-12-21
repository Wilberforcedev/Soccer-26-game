using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;

namespace FC2026.Tests
{
    public sealed class CareerLeagueSystemTests
    {
        private CareerSaveData CreateCareer()
        {
            var clubs = WorldDatabase.GetLeagueClubs(WorldDatabase.DefaultLeagueId);
            var save = new CareerSaveData
            {
                leagueId = WorldDatabase.DefaultLeagueId,
                managedClubId = clubs[0].Id,
                season = 1,
                matchweek = 1
            };
            CareerLeagueSystem.EnsureStandings(save);
            return save;
        }

        [Test]
        public void ApplyResultUpdatesBothClubsAndRejectsNegativeScores()
        {
            var save = CreateCareer();
            var clubs = WorldDatabase.GetLeagueClubs(save.leagueId);
            var homeId = clubs[0].Id;
            var awayId = clubs[1].Id;

            Assert.IsFalse(CareerLeagueSystem.ApplyResult(save, homeId, awayId, -1, 0));
            Assert.IsTrue(CareerLeagueSystem.ApplyResult(save, homeId, awayId, 2, 1));

            var home = save.standings.Single(row => row.clubId == homeId);
            var away = save.standings.Single(row => row.clubId == awayId);
            Assert.AreEqual(1, home.played);
            Assert.AreEqual(1, home.wins);
            Assert.AreEqual(3, home.Points);
            Assert.AreEqual(1, away.played);
            Assert.AreEqual(1, away.losses);
            Assert.AreEqual(0, away.Points);
            Assert.AreEqual(2, home.goalsFor);
            Assert.AreEqual(1, away.goalsFor);
        }

        [Test]
        public void ApplyResultRejectsClubsFromDifferentLeaguesWithoutMutation()
        {
            var save = CreateCareer();
            var home = WorldDatabase.GetLeagueClubs(save.leagueId)[0];
            var foreign = WorldDatabase.GetLeagueClubs("est-top")[0];

            Assert.IsFalse(CareerLeagueSystem.ApplyResult(save, home.Id, foreign.Id, 1, 0));
            Assert.IsTrue(save.standings.All(row => row.played == 0));
        }

        [Test]
        public void CompleteMatchweekSimulatesEveryFixtureAndAdvancesCalendarOnce()
        {
            var save = CreateCareer();
            var before = save.matchweek;
            Assert.IsTrue(CareerLeagueSystem.CompleteMatchweek(save, 2, 0));

            Assert.AreEqual(before + 1, save.matchweek);
            Assert.AreEqual(1, save.played);
            Assert.AreEqual(1, save.wins);
            Assert.AreEqual(WorldDatabase.ClubsPerLeague, save.standings.Sum(row => row.played));
            Assert.AreEqual(WorldDatabase.ClubsPerLeague / 2, save.standings.Count(row => row.played == 1));
            Assert.AreEqual(WorldDatabase.ClubsPerLeague / 2, save.standings.Count(row => row.played == 0));
            Assert.IsTrue(save.standings.All(row =>
                row.wins + row.draws + row.losses == row.played));
        }
    }
}
