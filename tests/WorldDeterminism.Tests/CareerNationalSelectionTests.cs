using System.Text.Json;
using FC2026.Core;
using FC2026.World;
using Selection = FC2026.Core.CareerNationalSelection;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerNationalSelectionTests
{
    private static CareerSaveData Career() => new() { managedClubId = "uga-00", leagueId = "uga-top" };
    private static readonly JsonSerializerOptions Fields = new() { IncludeFields = true };

    [Fact]
    public void NationalityFollowsTheOriginalClubWhileRatingsAndOwnershipAreCurrent()
    {
        var save = Career();
        var local = WorldDatabase.GetSquad(save.managedClubId);
        var foreign = WorldDatabase.GetSquad("est-00")[1];
        save.playerMoves = new[]
        {
            new CareerPlayerMove { playerId = local[0].Id, clubId = foreign.ClubId, season = 1 },
            new CareerPlayerMove { playerId = local[1].Id, clubId = "", season = 1 },
            new CareerPlayerMove { playerId = foreign.Id, clubId = save.managedClubId, season = 1 }
        };
        // Give all three the same bonus. Only players currently at the managed club should receive it.
        save.playerDevelopment = new[] { local[0], local[2], foreign }.Select(p =>
            new CareerPlayerDevelopment { playerId = p.Id, potential = 99, overallBonus = 2 }).ToArray();
        var before = JsonSerializer.Serialize(save, Fields);
        var original = JsonSerializer.Serialize(local, Fields);

        var uganda = Selection.Pool(save, "uga");
        var estonia = Selection.Pool(save, "est");
        Assert.Equal(WorldDatabase.ClubsPerLeague * WorldDatabase.PlayersPerClub, uganda.Length);
        Assert.Equal(uganda.Length, uganda.Select(p => p.Id).Distinct().Count());
        Assert.DoesNotContain(uganda, p => p.Id == foreign.Id);
        Assert.DoesNotContain(estonia, p => p.Id == local[0].Id);
        var abroad = uganda.Single(p => p.Id == local[0].Id);
        Assert.Equal((foreign.ClubId, local[0].Overall), (abroad.ClubId, abroad.Overall));
        Assert.Empty(uganda.Single(p => p.Id == local[1].Id).ClubId);
        Assert.Equal(local[2].Overall + 2, uganda.Single(p => p.Id == local[2].Id).Overall);
        var signing = estonia.Single(p => p.Id == foreign.Id);
        Assert.Equal((save.managedClubId, foreign.Overall + 2), (signing.ClubId, signing.Overall));
        Assert.Equal(uganda.OrderByDescending(p => p.Overall).ThenBy(p => p.Name, StringComparer.Ordinal)
            .ThenBy(p => p.Id, StringComparer.Ordinal).Select(p => p.Id), uganda.Select(p => p.Id));
        Assert.Equal(before, JsonSerializer.Serialize(save, Fields));
        Assert.Equal(original, JsonSerializer.Serialize(local, Fields));
    }

    [Fact]
    public void AutomaticAndCustomSelectionsUsePrivateNumberedCopies()
    {
        var save = Career();
        var pool = Selection.Pool(save, "uga");
        var source = JsonSerializer.Serialize(pool, Fields);
        var best = Selection.Lineup(pool);
        var expected = Enum.GetValues<PlayerPosition>().SelectMany(role => pool
            .Where(p => p.Position == role).Take(new[] { 1, 4, 3, 3 }[(int)role])).Select(p => p.Id);
        Assert.Equal(expected, best.Select(p => p.Id));
        Assert.Equal(expected, Selection.Lineup(pool, Array.Empty<string>()).Select(p => p.Id));

        var ids = best.Select(p => p.Id).ToArray();
        ids[0] = pool.Last(p => p.Position == PlayerPosition.Goalkeeper).Id;
        Assert.True(Selection.Valid(save, "uga", ids));
        var chosen = Selection.Lineup(pool, ids);
        Assert.Equal(ids, chosen.Select(p => p.Id));
        Assert.Equal(Enumerable.Range(1, 11), chosen.Select(p => p.ShirtNumber));
        foreach (var player in chosen.Concat(best))
        {
            var candidate = pool.Single(p => p.Id == player.Id);
            Assert.NotSame(candidate, player);
            Assert.Equal(candidate.ClubId, player.ClubId);
        }
        Assert.Equal(source, JsonSerializer.Serialize(pool, Fields));
    }

    [Fact]
    public void InvalidSelectionsNeverFallBackToOtherPlayers()
    {
        var save = Career();
        var pool = Selection.Pool(save, "uga");
        var ids = Selection.Lineup(pool).Select(p => p.Id).ToArray();
        Assert.Empty(Selection.Pool(save, "unknown"));
        Assert.False(Selection.Valid(save, "est", ids));
        Assert.False(Selection.Valid(save, "uga", Array.Empty<string>()));
        Assert.Empty(Selection.Lineup(pool.Where(p => p.Position != PlayerPosition.Defender).ToArray()));

        void Reject(string[] invalid)
        {
            Assert.False(Selection.Valid(save, "uga", invalid));
            Assert.Empty(Selection.Lineup(pool, invalid));
        }
        Reject(ids.Skip(1).ToArray());
        Reject(ids.Append(ids[1]).ToArray());
        Reject(ids.Reverse().ToArray());
        Reject(ids.Select((id, i) => i == 2 ? ids[1] : id).ToArray());
        ids[0] = WorldDatabase.GetSquad("est-00").First(p => p.Position == PlayerPosition.Goalkeeper).Id;
        Reject(ids);
        ids[0] = CareerAcademySystem.Intake(save)[0].Player.Id;
        Reject(ids);
    }

    [Fact]
    public void AGraduateAndTheirSuccessorRemainEligibleAfterLeavingTheClub()
    {
        var save = Career();
        var graduate = CareerAcademySystem.Intake(save)[0].Player;
        Assert.True(CareerAcademySystem.Promote(save, graduate.Id, out var message), message);
        Assert.True(CareerTransferSystem.ReleasePlayer(save, graduate.Id, out _));
        var pool = Selection.Pool(save, "uga");
        Assert.Equal(WorldDatabase.ClubsPerLeague * WorldDatabase.PlayersPerClub + 1, pool.Length);
        var ids = Selection.Lineup(pool).Select(p => p.Id).ToArray();
        ids[0] = graduate.Id;
        Assert.True(Selection.Valid(save, "uga", ids));
        Assert.Empty(Selection.Lineup(pool, ids)[0].ClubId);

        save.season += CareerAgeSystem.RetirementAge - graduate.Age;
        CareerTransferSystem.RefreshRegistrations(save);
        var later = Selection.Pool(save, "uga");
        Assert.Equal(pool.Length, later.Length);
        Assert.DoesNotContain(later, p => p.Id == graduate.Id);
        var successor = later.Single(p => CareerAgeSystem.SourceId(p.Id) == graduate.Id);
        Assert.Equal(19, successor.Age);
        Assert.Empty(successor.ClubId);
        var current = Selection.Lineup(later).Select(p => p.Id).ToArray();
        current[0] = graduate.Id;
        Assert.False(Selection.Valid(save, "uga", current));
        current[0] = successor.Id;
        Assert.True(Selection.Valid(save, "uga", current));
    }
}
