using FC2026.Core;
using FC2026.World;

namespace WorldDeterminism.Tests;

// The graduate case uses the same static squad cache as the progression tests.
[CollectionDefinition(nameof(CareerLineupTests), DisableParallelization = true)]
public sealed class LineupCollection { }

[Collection(nameof(CareerLineupTests))]
public sealed class CareerLineupTests
{
    // Reversing the squad puts the weakest players first, exposing selection by input order.
    private static WorldPlayer[] Squad() => Enum.GetValues<PlayerPosition>()
        .SelectMany(role => Enumerable.Range(1, 6).Select(rank => new WorldPlayer
        {
            Id = $"{role}-{rank}",
            Position = role,
            Overall = 90 - rank
        })).Reverse().ToArray();

    [Theory]
    [InlineData("4-3-3", 4, 3, 3)]
    [InlineData("4-2-3-1", 4, 5, 1)]
    [InlineData("4-4-2", 4, 4, 2)]
    [InlineData("3-5-2", 3, 5, 2)]
    public void NominationOnlyReplacesTheLowestRankedStarterInItsPosition(
        string formation, int defenders, int midfielders, int forwards)
    {
        var squad = Squad();
        var counts = new[] { 1, defenders, midfielders, forwards };
        var expected = Enum.GetValues<PlayerPosition>().SelectMany(role => squad
            .Where(p => p.Position == role).OrderByDescending(p => p.Overall).Take(counts[(int)role])).ToArray();
        Assert.Equal(expected, CareerLineup.Select(squad, formation));
        Assert.Equal(expected, CareerLineup.Select(squad, formation, "transferred"));
        Assert.Equal(expected, CareerLineup.Select(squad, formation, expected[1].Id));

        foreach (var role in Enum.GetValues<PlayerPosition>())
        {
            var reserve = squad.Single(p => p.Position == role && p.Overall == 84);
            var revised = expected.ToArray();
            revised[Array.FindLastIndex(expected, p => p.Position == role)] = reserve;
            Assert.Equal(revised, CareerLineup.Select(squad, formation, reserve.Id));
        }
    }

    [Fact]
    public void ShortPositionUsesBestRemainingOutfieldPlayersWithoutDuplicates()
    {
        var squad = Squad().Where(p => p.Position != PlayerPosition.Defender || p.Overall >= 88).ToArray();
        var duplicate = new WorldPlayer { Id = "Forward-4", Position = PlayerPosition.Forward, Overall = 86 };
        var lineup = CareerLineup.Select(squad.Append(duplicate).ToArray(), "4-3-3", "Forward-6");
        Assert.Equal(11, lineup.Select(p => p.Id).Distinct().Count());
        Assert.Single(lineup, p => p.Position == PlayerPosition.Goalkeeper);
        Assert.Equal("Forward-6", lineup[10].Id);
        Assert.Equal("Forward-3", lineup[3].Id);
        Assert.Equal(86, lineup[4].Overall);

        var onlyKeepers = squad.Where(p => p.Position == PlayerPosition.Goalkeeper).ToArray();
        Assert.All(CareerLineup.Select(onlyKeepers, "4-3-3").Skip(1), p => Assert.Null(p));
    }

    [Fact]
    public void AGraduateCanDebutImmediatelyWithoutChangingTheDefaultEleven()
    {
        var save = new CareerSaveData
        {
            leagueId = WorldDatabase.DefaultLeagueId,
            managedClubId = WorldDatabase.GetLeagueClubs(WorldDatabase.DefaultLeagueId)[0].Id
        };
        CareerLeagueSystem.EnsureStandings(save);
        CareerTransferSystem.Normalize(save);
        CareerDevelopmentSystem.Normalize(save);
        var starters = CareerLineup.Select(CareerTransferSystem.GetSquad(save, save.managedClubId), save.formationId);
        var youth = CareerAcademySystem.Intake(save).Select(p => p.Player)
            .First(p => starters.Where(s => s.Position == p.Position).All(s => s.Overall > p.Overall));
        Assert.True(CareerAcademySystem.Promote(save, youth.Id, out var message), message);

        var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
        var debut = CareerLineup.Select(squad, save.formationId, youth.Id);
        var index = Array.FindIndex(debut, p => p.Id == youth.Id);
        Assert.InRange(index, 0, 10);
        Assert.Equal(youth.Position, CareerLineup.RoleForIndex(index, save.formationId));
        Assert.Equal(starters.Select(p => p.Id), CareerLineup.Select(squad, save.formationId).Select(p => p.Id));
    }
}
