using System.Linq;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;

namespace FC2026.Tests
{
    public sealed class CareerTransferSystemTests
    {
        [SetUp]
        public void SetUp()
        {
            CareerTransferSystem.Invalidate();
        }

        [Test]
        public void SigningForeignPlayerMovesPlayerAndChargesScoutingPremium()
        {
            var save = CreateCareer();
            var foreignClub = WorldDatabase.GetLeagueClubs("est-top")[0];
            var player = CareerTransferSystem.GetScoutSquad(save, foreignClub.Id)
                .OrderBy(target => target.Wage)
                .First().Player;
            var portrait = player.FaceVariant;
            var hairStyle = player.HairStyle;
            var expectedPrice = CareerTransferSystem.PriceFor(save, player.Id);
            var startingBudget = save.transferBudget;

            Assert.IsTrue(CareerTransferSystem.IsForeignPlayer(save, player.Id));
            Assert.IsTrue(CareerTransferSystem.SignPlayer(save, player.Id, out var message), message);

            Assert.AreEqual(startingBudget - expectedPrice, save.transferBudget);
            Assert.AreEqual(save.managedClubId, CareerTransferSystem.ClubOf(save, player.Id));
            var signed = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Single(item => item.Id == player.Id);
            Assert.AreEqual(portrait, signed.FaceVariant);
            Assert.AreEqual(hairStyle, signed.HairStyle);
            Assert.IsFalse(CareerTransferSystem.GetSquad(save, foreignClub.Id)
                .Any(item => item.Id == player.Id));
            Assert.AreEqual(save.season + CareerTransferSystem.ContractYears,
                CareerTransferSystem.ContractExpiry(save, player.Id));
        }

        [Test]
        public void SquadCannotBeReducedBelowMinimumSize()
        {
            var save = CreateCareer();
            var originalSquad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var outfieldPlayers = originalSquad
                .Where(player => player.Position != PlayerPosition.Goalkeeper)
                .Take(originalSquad.Length - CareerTransferSystem.MinimumSquadSize)
                .ToArray();

            foreach (var player in outfieldPlayers)
                Assert.IsTrue(CareerTransferSystem.ReleasePlayer(save, player.Id, out var message), message);

            var remaining = CareerTransferSystem.GetSquad(save, save.managedClubId);
            Assert.AreEqual(CareerTransferSystem.MinimumSquadSize, remaining.Length);
            Assert.IsFalse(CareerTransferSystem.ReleasePlayer(save, remaining[0].Id, out _));
            Assert.AreEqual(CareerTransferSystem.MinimumSquadSize,
                CareerTransferSystem.GetSquad(save, save.managedClubId).Length);
        }

        [Test]
        public void SquadCannotReleaseItsLastGoalkeeper()
        {
            var save = CreateCareer();
            var keepers = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Where(player => player.Position == PlayerPosition.Goalkeeper)
                .ToArray();

            Assert.AreEqual(3, keepers.Length);
            Assert.IsTrue(CareerTransferSystem.ReleasePlayer(save, keepers[0].Id, out var firstMessage),
                firstMessage);
            Assert.IsTrue(CareerTransferSystem.ReleasePlayer(save, keepers[1].Id, out var secondMessage),
                secondMessage);

            var remainingKeeper = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Single(player => player.Position == PlayerPosition.Goalkeeper);
            Assert.IsFalse(CareerTransferSystem.ReleasePlayer(save, remainingKeeper.Id, out _));
            Assert.AreEqual(1, CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Count(player => player.Position == PlayerPosition.Goalkeeper));
        }


        [Test]
        public void TransferHistoryCanRepresentEveryGeneratedPlayer()
        {
            const int generatedPlayerCount = 128 * WorldDatabase.ClubsPerLeague * WorldDatabase.PlayersPerClub;
            Assert.GreaterOrEqual(CareerTransferSystem.MaxStoredMoves, generatedPlayerCount);
        }

        [Test]
        public void NormalizationKeepsOnlyTheLatestMoveForEachPlayer()
        {
            var save = CreateCareer();
            var player = WorldDatabase.GetSquad(save.managedClubId)[0];
            var foreignClub = WorldDatabase.GetLeagueClubs("est-top")[0];

            save.playerMoves = new[]
            {
                new CareerPlayerMove
                {
                    playerId = player.Id,
                    clubId = foreignClub.Id,
                    season = 1,
                    fee = 100000
                },
                new CareerPlayerMove
                {
                    playerId = player.Id,
                    clubId = save.managedClubId,
                    season = 2,
                    fee = 200000
                }
            };

            CareerTransferSystem.Normalize(save);

            Assert.AreEqual(1, save.playerMoves.Length);
            Assert.AreEqual(save.managedClubId, save.playerMoves[0].clubId);
            Assert.AreEqual(2, save.playerMoves[0].season);
            Assert.AreEqual(save.managedClubId, CareerTransferSystem.ClubOf(save, player.Id));
        }


        [Test]
        public void SquadCacheDoesNotLeakTransfersBetweenCareerSaves()
        {
            var firstCareer = CreateCareer();
            var managedSquad = CareerTransferSystem.GetSquad(firstCareer, firstCareer.managedClubId);
            var player = managedSquad[0];
            var foreignClub = WorldDatabase.GetLeagueClubs("est-top")[0];

            firstCareer.playerMoves = new[]
            {
                new CareerPlayerMove
                {
                    playerId = player.Id,
                    clubId = foreignClub.Id,
                    season = firstCareer.season,
                    fee = 100000
                }
            };

            // The same club ID in a fresh career should still include the player who left in the first save.
            var secondCareer = CreateCareer();
            var secondSquad = CareerTransferSystem.GetSquad(secondCareer, secondCareer.managedClubId);

            Assert.IsTrue(secondSquad.Any(item => item.Id == player.Id));
            Assert.AreEqual(secondCareer.managedClubId,
                CareerTransferSystem.ClubOf(secondCareer, player.Id));
        }


        [Test]
        public void SeasonChangeExpiresContractsWithoutBreakingSquadRules()
        {
            var save = CreateCareer();
            var originalSquad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var departingPlayer = originalSquad
                .Where(player => player.Position != PlayerPosition.Goalkeeper)
                .OrderBy(player => player.Overall)
                .First();

            foreach (var contract in save.contracts)
                contract.expirySeason = save.season;

            CareerTransferSystem.ProcessSeasonChange(save);

            var remaining = CareerTransferSystem.GetSquad(save, save.managedClubId);
            Assert.GreaterOrEqual(remaining.Length, CareerTransferSystem.MinimumSquadSize);
            Assert.GreaterOrEqual(remaining.Count(player => player.Position == PlayerPosition.Goalkeeper), 1);
            Assert.AreEqual(string.Empty, CareerTransferSystem.ClubOf(save, departingPlayer.Id));
            Assert.AreEqual(0, CareerTransferSystem.ContractExpiry(save, departingPlayer.Id));
            Assert.IsTrue(save.contracts.All(contract =>
                CareerTransferSystem.ClubOf(save, contract.playerId) == save.managedClubId));
            Assert.IsTrue(save.contracts.All(contract => contract.expirySeason >= save.season));
            Assert.IsTrue(CareerTransferSystem.DataIsValid(save));
        }

        [Test]
        public void ContractRenewalExtendsFromTheLaterExistingExpiry()
        {
            var save = CreateCareer();
            var player = CareerTransferSystem.GetSquad(save, save.managedClubId)[0];
            var existingExpiry = save.season + 4;
            var contract = save.contracts.Single(item => item.playerId == player.Id);
            contract.expirySeason = existingExpiry;

            Assert.IsTrue(CareerTransferSystem.RenewContract(save, player.Id, out var message), message);

            Assert.AreEqual(existingExpiry + CareerTransferSystem.ContractYears,
                CareerTransferSystem.ContractExpiry(save, player.Id));
        }

        [Test]
        public void LastGoalkeeperCanRenewOnlyThroughTheFinalPlayingSeason()
        {
            var save = CreateCareer();
            var keepers = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .Where(player => player.Position == PlayerPosition.Goalkeeper).ToArray();
            var player = keepers[0];
            foreach (var other in keepers.Skip(1))
                Assert.IsTrue(CareerTransferSystem.ReleasePlayer(save, other.Id, out _));

            // At age 38 the last keeper can extend only through age 39, when his final season ends.
            save.season += 38 - player.Age;
            CareerTransferSystem.RefreshRegistrations(save);
            CareerTransferSystem.EnsureContracts(save);
            save.contracts.Single(c => c.playerId == player.Id).expirySeason = save.season;
            Assert.IsTrue(CareerTransferSystem.RenewContract(save, player.Id, out var message), message);
            Assert.AreEqual(save.season + 1, CareerTransferSystem.ContractExpiry(save, player.Id));
            Assert.IsFalse(CareerTransferSystem.RenewContract(save, player.Id, out _));
            Assert.IsFalse(CareerTransferSystem.ReleasePlayer(save, player.Id, out _));
        }

        private static CareerSaveData CreateCareer()
        {
            var club = WorldDatabase.GetLeagueClubs(WorldDatabase.DefaultLeagueId)[0];
            var save = new CareerSaveData
            {
                leagueId = WorldDatabase.DefaultLeagueId,
                managedClubId = club.Id,
                transferBudget = 100000000
            };

            CareerLeagueSystem.EnsureStandings(save);
            CareerTransferSystem.EnsureContracts(save);
            return save;
        }
    }
}
