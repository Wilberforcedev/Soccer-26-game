using FC2026.Core;
using FC2026.World;
using Transfers = FC2026.Core.CareerTransferSystem;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class TransferBudgetTests
{
    private static CareerSaveData Start() => new()
    {
        leagueId = "uga-top", managedClubId = "uga-00", transferBudget = 15_000_000
    };

    [Fact]
    public void PositionAndAffordabilityPreserveMarketAndScoutRanking()
    {
        var save = Start();
        var budget = new TransferBudget(save);
        foreach (var pool in new[] { Transfers.GetMarket(save), Transfers.GetScoutSquad(save, "eng-00") })
        {
            Assert.NotEmpty(pool);
            Assert.Same(pool, budget.Filter(pool, null, false));
            foreach (var position in Enum.GetValues<PlayerPosition>())
            {
                var expected = pool.Where(t => t.Player.Position == position).ToArray();
                Assert.NotEmpty(expected);
                Assert.Equal(expected, budget.Filter(pool, position, false));
                var withinBudget = expected.Where(t => t.Price <= save.transferBudget &&
                    t.Wage + Transfers.WageBill(save) <= Transfers.WageBudget(CareerLeagueSystem.GetManagedClub(save)));
                Assert.Equal(withinBudget, budget.Filter(pool, position, true));
            }
        }
    }

    [Fact]
    public void ExactFeeAndWageLimitsAreInclusiveEvenForAFreeAgent()
    {
        var budget = new TransferBudget(Start());
        int room = budget.WageLimit - budget.WageBill;
        Assert.True(room > 0);
        var exact = new TransferTarget { Price = budget.Balance, Wage = room };
        var free = new TransferTarget { Price = 0, Wage = room };
        var tooExpensive = new TransferTarget { Price = budget.Balance + 1, Wage = room };
        // A zero fee isolates the wage check. One unit over the remaining wage budget must still fail.
        var highWage = new TransferTarget { Price = 0, Wage = room + 1 };
        Assert.Equal(new[] { exact, free }, budget.Filter(new[] { exact, tooExpensive, highWage, free }, null, true));
    }

    [Fact]
    public void FillingTheLastSquadSlotHidesEvenAffordablePlayersUntilSomeoneLeaves()
    {
        var save = Start();
        var offers = Transfers.GetMarket(save);
        var signing = new TransferBudget(save).Filter(offers, null, true).Last();
        Assert.True(Transfers.SignPlayer(save, signing.Player.Id, out var message), message);
        var full = new TransferBudget(save);
        Assert.Equal(Transfers.MaxSquadSize, full.SquadSize);
        Assert.Empty(full.Filter(offers, null, true));
        Assert.True(Transfers.ReleasePlayer(save, signing.Player.Id, out message), message);
        var released = Transfers.GetMarket(save).Single(t => t.Player.Id == signing.Player.Id);
        Assert.Equal(0, released.Price);
        Assert.True(new TransferBudget(save).Allows(released));
    }
}
