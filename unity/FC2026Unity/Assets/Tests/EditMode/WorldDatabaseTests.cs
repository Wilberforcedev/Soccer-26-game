using System.Linq;
using FC2026.World;
using NUnit.Framework;

namespace FC2026.Tests
{
    public sealed class WorldDatabaseTests
    {
        [Test]
        public void ExpandedWorldContains128CountriesAnd2048Clubs()
        {
            var countries = WorldDatabase.GetCountries();
            Assert.AreEqual(128, countries.Count);

            Assert.AreEqual(countries.Count, countries.Select(country => country.Id).Distinct().Count());

            // GetLeagueForCountry covers only the top tier, giving 128 leagues of 16 clubs.
            var totalClubs = 0;
            foreach (var country in countries)
            {
                var league = WorldDatabase.GetLeagueForCountry(country.Id);
                Assert.IsNotNull(league, "Missing league for " + country.Name);

                var clubs = WorldDatabase.GetLeagueClubs(league.Id);
                Assert.AreEqual(16, clubs.Length, "Unexpected club count for " + country.Name);
                Assert.AreEqual(16, clubs.Select(club => club.Id).Distinct().Count());
                totalClubs += clubs.Length;
            }

            Assert.AreEqual(2048, totalClubs);
        }

        [Test]
        public void EveryLeagueHasFullSquadsAndACompleteSeason()
        {
            foreach (var country in WorldDatabase.GetCountries())
            {
                var league = WorldDatabase.GetLeagueForCountry(country.Id);
                var clubs = WorldDatabase.GetLeagueClubs(league.Id);
                var fixtures = WorldDatabase.GetFixtures(league.Id);
                Assert.AreEqual(240, fixtures.Length, league.Id);
                foreach (var club in clubs)
                {
                    var squad = WorldDatabase.GetSquad(club.Id);
                    Assert.AreEqual(25, squad.Length, club.Id);
                    CollectionAssert.AreEquivalent(Enumerable.Range(0, 25),
                        squad.Select(player => player.FaceVariant), club.Id);
                    Assert.AreEqual(25, squad.Select(player => player.Id).Distinct().Count(), club.Id);
                    Assert.AreEqual(25, squad.Select(player => player.ShirtNumber).Distinct().Count(), club.Id);
                    Assert.AreEqual(15, fixtures.Count(f => f.HomeClubId == club.Id), club.Id);
                    Assert.AreEqual(15, fixtures.Count(f => f.AwayClubId == club.Id), club.Id);
                }
            }
        }

        [TestCase("rwa-top")]
        [TestCase("ton-top")]
        [TestCase("uga-top")]
        [TestCase("est-top")]
        [TestCase("ukr-top")]
        [TestCase("jpn-top")]
        public void GeneratedSquadsContain25PlayersWithUniqueIdsAndShirtNumbers(string leagueId)
        {
            var clubs = WorldDatabase.GetLeagueClubs(leagueId);
            Assert.IsNotEmpty(clubs);

            var squad = WorldDatabase.GetSquad(clubs[0].Id);
            Assert.AreEqual(25, squad.Length);
            Assert.AreEqual(25, squad.Select(player => player.Id).Distinct().Count());
            Assert.AreEqual(25, squad.Select(player => player.ShirtNumber).Distinct().Count());

            Assert.AreEqual(3, squad.Count(player => player.Position == PlayerPosition.Goalkeeper));
            Assert.AreEqual(8, squad.Count(player => player.Position == PlayerPosition.Defender));
            Assert.AreEqual(8, squad.Count(player => player.Position == PlayerPosition.Midfielder));
            Assert.AreEqual(6, squad.Count(player => player.Position == PlayerPosition.Forward));
        }

        [Test]
        public void ExpandedPlayerIdsResolveToTheSameGeneratedPlayer()
        {
            var club = WorldDatabase.GetLeagueClubs("uga-top")[0];
            var squad = WorldDatabase.GetSquad(club.Id);
            var lastPlayer = squad[WorldDatabase.PlayersPerClub - 1];

            Assert.AreEqual(lastPlayer.Id, WorldDatabase.GetPlayer(lastPlayer.Id).Id);
        }

        [Test]
        public void NewCountryClubsAreStableAcrossRepeatedLookups()
        {
            var first = WorldDatabase.GetLeagueClubs("est-top");
            var second = WorldDatabase.GetLeagueClubs("est-top");

            Assert.AreEqual(first.Length, second.Length);
            for (var i = 0; i < first.Length; i++)
            {
                Assert.AreEqual(first[i].Id, second[i].Id);
                Assert.AreEqual(first[i].Name, second[i].Name);
                Assert.AreEqual(first[i].Strength, second[i].Strength);
            }
        }
    }
}
