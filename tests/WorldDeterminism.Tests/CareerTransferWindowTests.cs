using FC2026.Core;
using FC2026.World;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerTransferWindowTests
{
    [Theory]
    [InlineData("uga-top", 25)]
    [InlineData("eng-top", 38)]
    [InlineData("bra-top", 66)]
    public void AiWindowPreservesManagedSquadAndMovesOnlyCurrentPlayers(string leagueId, int season)
    {
        var clubs = WorldDatabase.GetLeagueClubs(leagueId);
        var save = new CareerSaveData { leagueId = leagueId, managedClubId = clubs[0].Id, season = season };

        // A successor signed last season must stay out of his original club's sale pool.
        var signing = CareerTransferSystem.GetSquad(save, clubs[1].Id).First(p => p.Age > 19);
        Assert.NotEqual(signing.Id, CareerAgeSystem.SourceId(signing.Id));
        save.playerMoves = new[]
        {
            new CareerPlayerMove { playerId = signing.Id, clubId = save.managedClubId, season = season - 1 }
        };
        CareerTransferSystem.Normalize(save);
        Assert.True(CareerLineup.SetNextStarter(save, signing.Id, _ => true, out var message), message);
        var before = CareerTransferSystem.GetSquad(save, save.managedClubId).Select(p => p.Id).ToArray();

        CareerTransferSystem.ProcessAiTransferWindow(save);

        Assert.True(CareerTransferSystem.DataIsValid(save));
        Assert.Equal(signing.Id, save.nextStarterId);
        Assert.Equal(before, CareerTransferSystem.GetSquad(save, save.managedClubId).Select(p => p.Id));
        Assert.DoesNotContain(CareerTransferSystem.GetSquad(save, clubs[1].Id), p => p.Id == signing.Id);
        var moves = save.playerMoves.Where(m => m.season == season).ToArray();
        Assert.InRange(moves.Length, 1, CareerTransferSystem.MaxAiMovesPerWindow);
        Assert.All(moves, move =>
        {
            Assert.NotEqual(save.managedClubId, move.clubId);
            Assert.DoesNotContain(move.playerId, before);
            // The world database holds the original player. Rebuild this season's successor before checking the move.
            var source = WorldDatabase.GetPlayer(CareerAgeSystem.SourceId(move.playerId));
            Assert.Equal(CareerAgeSystem.Current(save, source).Id, move.playerId);
            Assert.DoesNotContain(CareerTransferSystem.GetSquad(save, source.ClubId), p => p.Id == move.playerId);
            Assert.Single(CareerTransferSystem.GetSquad(save, move.clubId), p => p.Id == move.playerId);
        });
    }
}
