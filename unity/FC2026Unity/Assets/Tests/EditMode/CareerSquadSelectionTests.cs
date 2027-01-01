using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;

public sealed class CareerSquadSelectionTests
{
    [TestCase("4-3-3")]
    [TestCase("4-2-3-1")]
    [TestCase("4-4-2")]
    [TestCase("3-5-2")]
    public void ListFollowsTheMatchLineupThenTheRemainingSquadInShirtOrder(string formation)
    {
        var squad = WorldDatabase.GetSquad("uga-00");
        var original = squad.ToArray();
        var automatic = CareerLineup.Select(squad, formation);
        var keeper = squad.First(p => p.Position == PlayerPosition.Goalkeeper && p != automatic[0]);
        var selection = new CareerSquadSelection(squad, formation, keeper.Id);
        var expected = CareerLineup.Select(squad, formation, keeper.Id);

        Assert.AreEqual(11, selection.StarterCount);
        Assert.AreEqual(0, selection.PreferredIndex);
        Assert.AreSame(keeper, selection.Players[0]);
        CollectionAssert.AreEqual(expected, selection.Lineup);
        CollectionAssert.AreEqual(expected, selection.Players.Take(11));
        CollectionAssert.AreEqual(original.Except(expected), selection.Players.Skip(11));
        Assert.AreEqual(squad.Length - 11, selection.BenchCount);
        CollectionAssert.AreEqual(original, squad);
    }

    [Test]
    public void EmptyAndIncompleteSquadsKeepVacantSlotsOffTheBench()
    {
        var empty = new CareerSquadSelection(null, "4-4-2", null);
        Assert.AreEqual(0, empty.Overall);
        Assert.IsEmpty(empty.Players);

        var first = new WorldPlayer { Position = PlayerPosition.Goalkeeper, Overall = 80 };
        var reserve = new WorldPlayer { Position = PlayerPosition.Goalkeeper, Overall = 60 };
        var selection = new CareerSquadSelection(new[] { reserve, null, first }, "4-4-2", null);
        Assert.AreEqual(1, selection.StarterCount);
        Assert.AreEqual(1, selection.BenchCount);
        CollectionAssert.AreEqual(new[] { first, reserve }, selection.Players);
    }

    [Test]
    public void RatingReflectsTheNominationAndExcludesTheDisplacedStarter()
    {
        var squad = new[]
        {
            new WorldPlayer { Id = "first", Position = PlayerPosition.Goalkeeper, Overall = 90 },
            new WorldPlayer { Id = "backup", Position = PlayerPosition.Goalkeeper, Overall = 60 },
            new WorldPlayer { Id = "forward", Position = PlayerPosition.Forward, Overall = 80 }
        };
        var automatic = new CareerSquadSelection(squad, "4-4-2", "missing");
        Assert.AreEqual(-1, automatic.PreferredIndex);
        Assert.AreEqual(85, automatic.Overall);

        var picked = new CareerSquadSelection(squad, "4-4-2", "backup");
        Assert.AreEqual(2, picked.StarterCount);
        Assert.AreEqual(70, picked.Overall);
        CollectionAssert.AreEqual(new[] { "backup", "forward", "first" }, picked.Players.Select(p => p.Id));
        Assert.IsTrue(picked.Matches(squad, "4-4-2", "backup"));
        Assert.IsFalse(picked.Matches(squad, "4-4-2", ""));
        Assert.IsFalse(picked.Matches(squad, "3-5-2", "backup"));
        Assert.IsFalse(picked.Matches(squad.ToArray(), "4-4-2", "backup"));
    }
}
