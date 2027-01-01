using FC2026.Core;
using FC2026.World;
using Selection = FC2026.Core.CareerNationalSelection;
using Transfers = FC2026.Core.CareerTransferSystem;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerDivisionMarketTests
{
    private static CareerSaveData LowerDivision()
    {
        var save = new CareerSaveData
        {
            twoDivisions = true,
            leagueId = "uga-d2",
            managedClubId = "uga-d2-06"
        };
        CareerLeagueSystem.EnsureStandings(save);
        // Represent a pair of relegated clubs in the first two fixture slots.
        for (var i = 0; i < CareerDivisions.Places; i++)
            (save.standings[i], save.otherStandings[i]) = (save.otherStandings[i], save.standings[i]);
        return save;
    }

    [Fact]
    public void MarketFollowsCurrentMembershipButThePremiumFollowsTheCountry()
    {
        var save = LowerDivision();
        var market = Transfers.GetMarket(save);
        var clubs = save.standings.Select(s => s.clubId).Where(id => id != save.managedClubId);
        Assert.Equal(clubs.Order(), market.Select(t => t.ClubId).Distinct().Order());
        Assert.Contains(market, t => t.ClubId == "uga-00");
        Assert.DoesNotContain(market, t => t.ClubId == "uga-d2-00");

        // Scouting Uganda's top tier from division two should still give the domestic price.
        var domestic = Transfers.GetScoutSquad(save, "uga-10").MinBy(t => t.Price)!;
        var foreign = Transfers.GetScoutSquad(save, "eng-d2-00").First();
        Assert.False(Transfers.IsForeignPlayer(save, domestic.Player.Id));
        Assert.True(Transfers.IsForeignPlayer(save, foreign.Player.Id));
        Assert.Equal(Transfers.MarketValue(domestic.Player) * 115L / 100, domestic.Price);
        Assert.Equal(Transfers.MarketValue(foreign.Player) * 145L / 100, foreign.Price);
        int budget = save.transferBudget;
        Assert.True(Transfers.SignPlayer(save, domestic.Player.Id, out var reason), reason);
        Assert.Equal(budget - domestic.Price, save.transferBudget);
        Assert.True(Transfers.DataIsValid(save));
    }

    [Fact]
    public void ScoutingAndMarketAgreeOnOrderFeesAndWagesForTheSameClub()
    {
        var save = LowerDivision();
        const string clubId = "uga-00";
        var market = Transfers.GetMarket(save).Where(target => target.ClubId == clubId);
        var scouting = Transfers.GetScoutSquad(save, clubId);

        Assert.NotEmpty(scouting);
        var expected = scouting.OrderByDescending(target => target.Player.Overall)
            .ThenBy(target => target.Player.Name, StringComparer.Ordinal);
        Assert.Equal(expected, scouting);
        Assert.Equal(
            scouting.Select(target => (target.Player.Id, target.Price, target.Wage)),
            market.Select(target => (target.Player.Id, target.Price, target.Wage)));
    }

    [Fact]
    public void DomesticBuyersFollowTheCurrentTableAndForeignBuyersSkipTheWholeCountry()
    {
        var save = LowerDivision();
        // These first-season sales draw the first domestic buyer and a foreign
        // search whose first country candidate is Uganda, respectively.
        const string domestic = "uga-d2-06-p21", abroad = "uga-d2-06-p9";
        Assert.True(Transfers.SellPlayer(save, domestic, out var reason), reason);
        Assert.Equal("uga-00", Transfers.ClubOf(save, domestic));
        Assert.True(Transfers.SellPlayer(save, abroad, out reason), reason);
        Assert.NotEqual("uga", WorldDatabase.GetClub(Transfers.ClubOf(save, abroad)).CountryId);
    }

    [Fact]
    public void AiWindowUsesOnlyTheCurrentDivisionAndForeignClubs()
    {
        var save = LowerDivision();
        Transfers.ProcessAiTransferWindow(save);
        var local = save.standings.Select(s => s.clubId).Where(id => id != save.managedClubId).ToHashSet();
        var parties = new HashSet<string>();
        foreach (var move in save.playerMoves)
        {
            var seller = WorldDatabase.GetPlayer(move.playerId).ClubId;
            Assert.True(local.Contains(seller) || local.Contains(move.clubId));
            parties.Add(seller);
            parties.Add(move.clubId);
        }
        var clubs = parties.Select(WorldDatabase.GetClub).ToArray();
        Assert.Contains(clubs, club => club.Id == "uga-00" || club.Id == "uga-01");
        Assert.All(clubs.Where(c => c.CountryId == "uga"), c => Assert.Contains(c.Id, local));
        Assert.Contains(clubs, c => c.CountryId != "uga" && CareerDivisions.IsSecond(WorldDatabase.GetLeague(c.LeagueId)));
        Assert.True(Transfers.DataIsValid(save));
    }

    [Theory]
    [InlineData("uga", "est-00")]
    [InlineData("est", "uga-d2-06")]
    public void BothNationalPoolsIncludeSecondDivisionPlayersEvenAfterMovingAbroad(
        string country, string destination)
    {
        var save = LowerDivision();
        var keeper = WorldDatabase.GetSquad(country + "-d2-00").First(p => p.Position == PlayerPosition.Goalkeeper);
        save.playerMoves = new[] { new CareerPlayerMove { playerId = keeper.Id, clubId = destination, season = 1 } };
        var pool = Selection.Pool(save, country);
        Assert.Equal(2 * WorldDatabase.ClubsPerLeague * WorldDatabase.PlayersPerClub, pool.Length);
        var ids = Selection.Lineup(pool).Select(p => p.Id).ToArray();
        ids[0] = keeper.Id;
        Assert.True(Selection.Valid(save, country, ids));
        Assert.Equal(destination, Selection.Lineup(pool, ids)[0].ClubId);
    }

    [Fact]
    public void SingleDivisionCareersExcludeLowerTierClubsAndPlayers()
    {
        var save = new CareerSaveData { managedClubId = "uga-00", leagueId = "uga-top" };
        var lower = WorldDatabase.GetSquad("uga-d2-00")[0];
        Assert.Empty(Transfers.GetScoutSquad(save, lower.ClubId));
        Assert.False(Transfers.SignPlayer(save, lower.Id, out _));
        var ids = Selection.Lineup(Selection.Pool(save, "uga")).Select(p => p.Id).ToArray();
        ids[0] = lower.Id;
        Assert.False(Selection.Valid(save, "uga", ids));
        save.playerMoves = new[] { new CareerPlayerMove { playerId = lower.Id, clubId = save.managedClubId, season = 1 } };
        Assert.False(Transfers.DataIsValid(save));
        save.playerMoves[0].playerId = WorldDatabase.GetSquad("uga-01")[0].Id;
        save.playerMoves[0].clubId = lower.ClubId;
        Assert.False(Transfers.DataIsValid(save));
    }

    [Fact]
    public void RegistrationsHaveRoomForBothTiersAndAcademyGraduates()
    {
        int clubs = 2 * WorldDatabase.GetCountries().Count * WorldDatabase.ClubsPerLeague;
        Assert.True(Transfers.MaxStoredMoves >= clubs * WorldDatabase.PlayersPerClub + CareerAcademySystem.IntakeSize);
    }
}
