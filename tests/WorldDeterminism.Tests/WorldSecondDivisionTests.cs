using FC2026.World;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class WorldSecondDivisionTests
{
    [Fact]
    public void BothDivisionsHaveDistinctClubsWithinEachCountry()
    {
        var countries = WorldDatabase.GetCountries();
        Assert.Equal(128, countries.Count);
        double totalGap = 0;
        foreach (var country in countries)
        {
            var second = WorldDatabase.GetSecondLeagueForCountry(country.Id);
            var first = WorldDatabase.GetLeagueForCountry(country.Id);
            Assert.Equal(country.Id + "-d2", second.Id);
            Assert.Equal(country.Name + " Division 2", second.Name);
            Assert.Same(second, WorldDatabase.GetLeague(second.Id));
            Assert.Equal(country.Id + "-top", first.Id);

            var lower = WorldDatabase.GetLeagueClubs(second.Id);
            var upper = WorldDatabase.GetLeagueClubs(first.Id);
            Assert.Equal(16, lower.Length);
            Assert.Equal(16, upper.Length);
            var both = upper.Concat(lower).ToArray();
            Assert.Equal(32, both.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(32, both.Select(c => c.ShortName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(32, both.Select(c => c.City).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            for (int i = 0; i < lower.Length; i++)
            {
                var club = lower[i];
                Assert.Equal($"{country.Id}-{i:00}", upper[i].Id);
                Assert.Equal($"{second.Id}-{i:00}", club.Id);
                Assert.Equal((country.Id, second.Id), (club.CountryId, club.LeagueId));
                Assert.Same(club, WorldDatabase.GetClub(club.Id));
                Assert.False(club.City.Any(char.IsDigit), club.City);
            }
            double gap = upper.Average(c => c.Strength) - lower.Average(c => c.Strength);
            Assert.InRange(gap, 4, 10);
            totalGap += gap;
        }
        Assert.InRange(totalGap / countries.Count, 6.8, 7.2);
    }

    [Fact]
    public void PlayerAndClubIdsResolveWithoutOpeningTheLeagueFirst()
    {
        var player = WorldDatabase.GetPlayer("uga-d2-04-p7");
        Assert.Equal("uga-d2-04", player.ClubId);
        var club = WorldDatabase.GetClub(player.ClubId);
        Assert.Equal("uga-d2", club.LeagueId);
        var squad = WorldDatabase.GetSquad(club.Id);
        Assert.Equal(25, squad.Length);
        Assert.Same(squad[7], player);
        for (int i = 0; i < squad.Length; i++)
        {
            Assert.Equal($"{club.Id}-p{i}", squad[i].Id);
            Assert.Same(squad[i], WorldDatabase.GetPlayer(squad[i].Id));
        }

        Assert.Null(WorldDatabase.GetSecondLeagueForCountry("unknown"));
        Assert.Null(WorldDatabase.GetClub("uga-d2-16"));
        Assert.Null(WorldDatabase.GetClub("uga-d2-4"));
        Assert.Null(WorldDatabase.GetPlayer("uga-d2-04-p25"));
    }

    [Theory]
    [InlineData("uga-00", "Tesu Stars", 66, "Mwaar Makanga", 70)]
    [InlineData("eng-15", "Joson City", 86, "Naden Ashford", 85)]
    [InlineData("ton-02", "Sioo City", 50, "Teana Yala", 48)]
    public void ExistingClubAndPlayerIdsKeepTheirOriginalProfiles(
        string id, string clubName, int strength, string playerName, int overall)
    {
        // Older saves refer to these top-flight IDs. Generating a second tier must leave their profiles intact.
        var club = WorldDatabase.GetClub(id);
        var player = WorldDatabase.GetPlayer(id + "-p7");
        Assert.Equal((clubName, strength), (club.Name, club.Strength));
        Assert.Equal((playerName, overall), (player.Name, player.Overall));
        Assert.Equal("uga-top", WorldDatabase.GetDefaultLeague().Id);
    }

    [Fact]
    public void SecondDivisionPlaysEveryPairAtBothVenues()
    {
        var teams = WorldDatabase.GetLeagueClubs("uga-d2").Select(c => c.Id).ToArray();
        var fixtures = WorldDatabase.GetFixtures("uga-d2");
        Assert.Equal(240, fixtures.Length);
        var pairs = fixtures.Select(f => (f.HomeClubId, f.AwayClubId)).ToHashSet();
        foreach (var home in teams)
            foreach (var away in teams)
                if (home != away)
                    Assert.Contains((home, away), pairs);
        for (int week = 1; week <= 30; week++)
        {
            var playing = fixtures.Where(f => f.Matchweek == week)
                .SelectMany(f => new[] { f.HomeClubId, f.AwayClubId });
            Assert.Equal(teams.OrderBy(id => id), playing.OrderBy(id => id));
        }
    }
}
