using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using Save = FC2026.Core.CareerSaveSystem;
using Transfers = FC2026.Core.CareerTransferSystem;

namespace FC2026.Tests
{
    public sealed class TransferReviewTests : CareerSaveTestBase
    {
        private static CareerSaveData Start()
        {
            var league = WorldDatabase.DefaultLeagueId;
            var save = new CareerSaveData
            {
                leagueId = league,
                managedClubId = WorldDatabase.GetLeagueClubs(league)[0].Id,
                transferBudget = 100_000_000
            };
            var starter = Transfers.GetSquad(save, save.managedClubId)
                .Where(p => p.Position != PlayerPosition.Goalkeeper)
                .OrderBy(p => p.Age).First();
            Assert.IsTrue(CareerLineup.SetNextStarter(save, starter.Id, Save.Save, out var message), message);
            return save;
        }

        [Test]
        public void ForeignSigningChargesTheQuotedPriceOnceAndKeepsTheChosenStarter()
        {
            var save = Start();
            var club = WorldDatabase.GetLeagueClubs("est-top")[0];
            var target = Transfers.GetScoutSquad(save, club.Id).OrderBy(t => t.Wage).First();
            var player = target.Player;
            var review = Prepare(save, TransferAction.Sign, player.Id);
            Assert.Greater(review.Fee, Transfers.MarketValue(player));
            Assert.AreEqual(target.Price, review.Fee);
            Assert.AreEqual(club.Name, review.OtherClub);
            Assert.AreEqual(save.transferBudget - target.Price, review.BudgetAfter);
            Assert.AreEqual(Transfers.WageBill(save) + target.Wage, review.WageBillAfter);
            Assert.AreEqual(Transfers.MaxSquadSize, review.SquadSizeAfter);
            Assert.AreEqual(save.season + Transfers.ContractYears, review.Expiry);

            var loaded = RetryAndReload(save, review);
            Assert.AreEqual(save.nextStarterId, loaded.nextStarterId);
            Assert.AreEqual(save.managedClubId, Transfers.ClubOf(loaded, player.Id));
            Assert.AreEqual(target.Price, loaded.playerMoves.Single().fee);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DepartingStarterLosesHisContractAndStartingPlaceOnlyAfterSaving(bool sell)
        {
            var save = Start();
            var player = Transfers.GetSquad(save, save.managedClubId).Single(p => p.Id == save.nextStarterId);
            Assert.Greater(Transfers.ContractExpiry(save, player.Id), 0);
            var review = Prepare(save, sell ? TransferAction.Sell : TransferAction.Release, player.Id);
            int fee = sell ? Transfers.MarketValue(player) : 0;
            Assert.AreEqual(fee, review.Fee);
            Assert.AreEqual(save.transferBudget + fee, review.BudgetAfter);
            Assert.AreEqual(Transfers.WageBill(save) - Transfers.Wage(player), review.WageBillAfter);
            Assert.AreEqual(WorldDatabase.PlayersPerClub - 1, review.SquadSizeAfter);
            Assert.AreEqual(0, review.Expiry);

            var loaded = RetryAndReload(save, review);
            Assert.IsEmpty(loaded.nextStarterId);
            Assert.AreNotEqual(save.managedClubId, Transfers.ClubOf(loaded, player.Id));
            Assert.AreEqual(!sell, Transfers.IsFreeAgent(loaded, player.Id));
            Assert.AreEqual(fee, loaded.playerMoves.Single().fee);
            if (sell)
                Assert.AreEqual(review.OtherClub, WorldDatabase.GetClub(loaded.playerMoves.Single().clubId).Name);
        }

        [Test]
        public void RetryingARenewalAddsOnlyOneTermAndKeepsTheStarter()
        {
            var save = Start();
            string playerId = save.nextStarterId;
            int expiry = Transfers.ContractExpiry(save, playerId);
            var review = Prepare(save, TransferAction.Renew, playerId);
            Assert.AreEqual(expiry + Transfers.ContractYears, review.Expiry);
            Assert.AreEqual(0, review.Fee);
            Assert.AreEqual(save.transferBudget, review.BudgetAfter);
            Assert.AreEqual(Transfers.WageBill(save), review.WageBillAfter);

            var loaded = RetryAndReload(save, review);
            Assert.AreEqual(playerId, loaded.nextStarterId);
            Assert.IsEmpty(loaded.playerMoves);
        }

        [Test]
        public void BringingBackAFreeAgentReplacesTheExistingMoveWithoutChargingAFee()
        {
            var save = Start();
            string playerId = save.nextStarterId;
            Assert.IsTrue(Transfers.ReleasePlayer(save, playerId, out _));
            Assert.IsTrue(Save.Save(save));
            var review = Prepare(save, TransferAction.Sign, playerId);
            Assert.AreEqual(0, review.Fee);
            Assert.AreEqual(save.transferBudget, review.BudgetAfter);

            var loaded = RetryAndReload(save, review);
            Assert.IsTrue(Transfers.IsFreeAgent(save, playerId));
            Assert.AreEqual(save.managedClubId, loaded.playerMoves.Single().clubId);
            Assert.IsFalse(Transfers.IsFreeAgent(loaded, playerId));
        }

        [Test]
        public void AChangedLineupInvalidatesAnOtherwiseValidOffer()
        {
            var save = Start();
            var review = Prepare(save, TransferAction.Sell, save.nextStarterId);
            var original = Save.Load();
            Assert.IsTrue(CareerLineup.SetNextStarter(save, string.Empty, Save.Save, out _));

            RejectWithoutWriting(review, Save.Load());
            Assert.IsTrue(review.Stale);
            // Even a caller holding the original save cannot revive an offer once it has gone stale.
            RejectWithoutWriting(review, original);
            Assert.AreEqual(save.managedClubId, Transfers.ClubOf(Save.Load(), review.PlayerId));
        }

        [Test]
        public void RefusedSigningLeavesTheCareerUntouched()
        {
            var save = Start();
            save.transferBudget = 0;
            var target = Transfers.GetMarket(save).First();
            var before = JsonUtility.ToJson(save);
            Assert.IsNull(TransferReview.Prepare(save, TransferAction.Sign, target.Player.Id, out var message));
            Assert.IsNotEmpty(message);
            Assert.AreEqual(before, JsonUtility.ToJson(save));
        }

        private static TransferReview Prepare(CareerSaveData save, TransferAction action, string playerId)
        {
            var before = JsonUtility.ToJson(save);
            var review = TransferReview.Prepare(save, action, playerId, out var message);
            Assert.IsNotNull(review, message);
            Assert.AreEqual(playerId, review.PlayerId);
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            return review;
        }

        private static CareerSaveData RetryAndReload(CareerSaveData save, TransferReview review)
        {
            var before = JsonUtility.ToJson(save);
            var stored = PlayerPrefs.GetString(SaveKey);
            int attempts = 0;
            bool Write(CareerSaveData candidate)
            {
                attempts++;
                if (attempts == 1)
                {
                    // A writer may normalize its copy before discovering a save failure.
                    candidate.transferBudget = 0;
                    return false;
                }
                return Save.Save(candidate);
            }

            Assert.IsFalse(review.TryCommit(save, Write, out var failed));
            Assert.IsNull(failed);
            Assert.AreEqual(1, attempts);
            Assert.IsFalse(review.Stale);
            Assert.AreEqual(before, JsonUtility.ToJson(save));
            Assert.AreEqual(stored, PlayerPrefs.GetString(SaveKey));

            var retry = Save.Load();
            Assert.IsTrue(review.TryCommit(retry, Write, out var updated));
            Assert.AreEqual(2, attempts);
            Assert.AreEqual(before, JsonUtility.ToJson(retry));
            var loaded = Save.Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(JsonUtility.ToJson(updated), JsonUtility.ToJson(loaded));
            Assert.AreEqual(review.BudgetAfter, loaded.transferBudget);
            Assert.AreEqual(review.WageBillAfter, Transfers.WageBill(loaded));
            Assert.AreEqual(review.Expiry, Transfers.ContractExpiry(loaded, review.PlayerId));
            // Even a second tap carrying the original snapshot must be ignored.
            RejectWithoutWriting(review, save);
            RejectWithoutWriting(review, loaded);
            return loaded;
        }

        private static void RejectWithoutWriting(TransferReview review, CareerSaveData current)
        {
            var before = JsonUtility.ToJson(current);
            bool attempted = false;
            Assert.IsFalse(review.TryCommit(current, _ => attempted = true, out var rejected));
            Assert.IsFalse(attempted);
            Assert.IsNull(rejected);
            Assert.AreEqual(before, JsonUtility.ToJson(current));
        }
    }
}
