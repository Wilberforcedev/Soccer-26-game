using FC2026.Core;
using FC2026.World;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerAgeTests
{
    private static WorldPlayer Source(int age, PlayerPosition position = PlayerPosition.Defender) =>
        new()
        {
            Id = "uga-00-p4",
            ClubId = "uga-00",
            Name = "Test Veteran",
            Age = age,
            Position = position,
            Overall = 80,
            Pace = 74,
            Agility = 70,
            Physical = 83,
            Passing = 72,
            FaceVariant = 4
        };

    [Theory]
    [InlineData(PlayerPosition.Defender, 32)]
    [InlineData(PlayerPosition.Goalkeeper, 35)]
    public void AgeingUsesOnlyYearsAfterTheThreshold(PlayerPosition position, int threshold)
    {
        var save = new CareerSaveData { season = 2 };
        var source = Source(threshold - 1, position);
        var prime = CareerAgeSystem.Current(save, source);
        Assert.NotSame(source, prime);
        Assert.Equal((threshold, 74, 70, 83, 80), (prime.Age, prime.Pace, prime.Agility, prime.Physical, prime.Overall));
        save.season++;
        var one = CareerAgeSystem.Current(save, source);
        Assert.Equal((73, 69, 83, 80), (one.Pace, one.Agility, one.Physical, one.Overall));
        save.season++;
        var two = CareerAgeSystem.Current(save, source);
        Assert.Equal((72, 68, 82, 79), (two.Pace, two.Agility, two.Physical, two.Overall));
        Assert.Equal(72, two.Passing);
        Assert.Equal((threshold - 1, 74, 80), (source.Age, source.Pace, source.Overall));
    }

    [Fact]
    public void MigratedVeteransAndLaterAcademyPlayersUseTheirOwnBaseline()
    {
        var save = new CareerSaveData { ageBaselineSeason = 12, season = 12 };
        var veteran = Source(37);
        var unchanged = CareerAgeSystem.Current(save, veteran);
        Assert.Equal((37, 74, 80), (unchanged.Age, unchanged.Pace, unchanged.Overall));
        save.season = 14;
        var older = CareerAgeSystem.Current(save, veteran);
        Assert.Equal((39, 72, 79), (older.Age, older.Pace, older.Overall));
        // This graduate joined one year after migration, so only one season counts towards his age.
        var graduate = Source(17);
        graduate.Id = "uga-00-YA-13-1";
        Assert.Equal(18, CareerAgeSystem.Current(save, graduate, 13).Age);
        save.season = 36;
        var successor = CareerAgeSystem.Current(save, graduate, 13);
        Assert.Equal(19, successor.Age);
        Assert.Equal(graduate.Id + "-R1", successor.Id);
        Assert.Equal(graduate.Id, CareerAgeSystem.SourceId(successor.Id));
        Assert.Equal(graduate.Id, CareerAgeSystem.SourceId(graduate.Id));
        Assert.Null(CareerAgeSystem.SourceId(null));
    }

    [Fact]
    public void RetirementProducesStableDistinctSuccessorsWithNoRatingDrift()
    {
        var save = new CareerSaveData { season = 2 };
        var source = Source(39);
        var first = CareerAgeSystem.Current(save, source);
        Assert.Equal((source.Id + "-R1", 19, source.Position), (first.Id, first.Age, first.Position));
        Assert.NotEqual(source.Name, first.Name);
        Assert.NotEqual(source.FaceVariant, first.FaceVariant);
        var reload = CareerAgeSystem.Current(new CareerSaveData { season = 2 }, source);
        Assert.Equal((first.Name, first.Pace, first.Overall), (reload.Name, reload.Pace, reload.Overall));
        save.season = 22;
        var last = CareerAgeSystem.Current(save, source);
        Assert.Equal((first.Id, first.Name, 39), (last.Id, last.Name, last.Age));
        save.season++;
        var second = CareerAgeSystem.Current(save, source);
        Assert.Equal((source.Id + "-R2", 19), (second.Id, second.Age));
        Assert.NotEqual(first.Name, second.Name);
        Assert.NotEqual(first.FaceVariant, second.FaceVariant);
        Assert.Equal(source.Id, CareerAgeSystem.SourceId(second.Id));
        save.season = int.MaxValue;
        var distant = CareerAgeSystem.Current(save, source);
        Assert.InRange(distant.Age, 19, 39);
        Assert.InRange(distant.Overall, 72, 81);
        Assert.Equal(source.Id, CareerAgeSystem.SourceId(distant.Id));
    }

    [Fact]
    public void OverlappingGenerationsHaveUniqueRosterIdentities()
    {
        var source = WorldDatabase.GetSquad("uga-00");
        Assert.Equal(WorldDatabase.PlayersPerClub, source.Length);
        foreach (int season in new[] { 7, 22, 33, 86 })
        {
            var save = new CareerSaveData { season = season };
            var squad = source.Select(player => CareerAgeSystem.Current(save, player)).ToArray();
            Assert.Equal(source.Length, squad.Select(player => player.Id).Distinct().Count());
            Assert.Equal(source.Length, squad.Select(player => player.Name).Distinct().Count());
            Assert.Equal(source.Select(p => p.Id), squad.Select(p => CareerAgeSystem.SourceId(p.Id)));
        }
    }
}
