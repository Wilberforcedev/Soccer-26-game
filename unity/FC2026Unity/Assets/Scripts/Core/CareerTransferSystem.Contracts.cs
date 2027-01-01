using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    public static partial class CareerTransferSystem
    {
        public static bool SignPlayer(CareerSaveData save, string playerId, out string message)
        {
            message = string.Empty;
            var player = ResolvePlayer(save, playerId);
            var club = CareerLeagueSystem.GetManagedClub(save);
            if (save == null || player == null || club == null)
            {
                message = "That player could not be found.";
                return false;
            }

            if (ClubOf(save, playerId) == save.managedClubId)
            {
                message = player.Name + " is already in your squad.";
                return false;
            }

            var squad = GetSquad(save, save.managedClubId);
            if (squad.Length >= MaxSquadSize)
            {
                message = $"Your squad is full ({MaxSquadSize} players).";
                return false;
            }

            var price = PriceFor(save, playerId);
            if (price > save.transferBudget)
            {
                message = $"Not enough budget for {player.Name} ({FormatMoney(price)}).";
                return false;
            }

            // A free agent passes the transfer fee check but still needs room in the weekly wage
            // budget.
            var wage = Wage(player);
            if (WageBill(save) + wage > WageBudget(club))
            {
                message = "The wage budget cannot absorb another contract.";
                return false;
            }

            RegisterSigning(save, player, price);
            message = price > 0
                ? $"{player.Name} signed for {FormatMoney(price)}."
                : $"{player.Name} joined on a free transfer.";
            return true;
        }

        internal static void RegisterSigning(CareerSaveData save, WorldPlayer player, int price)
        {
            save.transferBudget -= price;
            RecordMove(save, player.Id, save.managedClubId, price);
            // A short first contract can be intentional. The last playable season caps the standard
            // signing term.
            SetContract(save, player.Id, Math.Min(save.season + ContractYears, CareerAgeSystem.FinalSeason(save, player)));
            Invalidate();
        }

        public static bool SellPlayer(CareerSaveData save, string playerId, out string message)
        {
            message = string.Empty;
            if (!TryGetOwnedPlayer(save, playerId, out var player, out message))
                return false;

            var buyer = PickBuyer(save, playerId);
            if (buyer == null)
            {
                message = "No club is interested right now.";
                return false;
            }

            var fee = MarketValue(player);
            RecordMove(save, playerId, buyer.Id, fee);
            RemoveContract(save, playerId);
            save.transferBudget += fee;
            Invalidate();
            message = $"{player.Name} sold to {buyer.Name} for {FormatMoney(fee)}.";
            return true;
        }

        public static bool ReleasePlayer(CareerSaveData save, string playerId, out string message)
        {
            message = string.Empty;
            if (!TryGetOwnedPlayer(save, playerId, out var player, out message))
                return false;

            RecordMove(save, playerId, string.Empty, 0);
            RemoveContract(save, playerId);
            Invalidate();
            message = $"{player.Name} released on a free transfer.";
            return true;
        }

        public static bool RenewContract(CareerSaveData save, string playerId, out string message)
        {
            message = string.Empty;
            if (!TryGetOwnedPlayer(save, playerId, out var player, out message, leaving: false))
                return false;

            int end = CareerAgeSystem.FinalSeason(save, player);
            int existing = ContractExpiry(save, playerId);
            if (existing >= end)
            {
                message = $"{player.Name} will retire after season {end}.";
                return false;
            }
            var expiry = Math.Min(end, Math.Max(save.season, existing) + ContractYears);
            SetContract(save, playerId, expiry);
            Invalidate();
            message = $"{player.Name} renewed until season {expiry}.";
            return true;
        }

        public static int ContractExpiry(CareerSaveData save, string playerId)
        {
            if (save?.contracts == null)
                return 0;

            var found = 0;
            for (var i = 0; i < save.contracts.Length; i++)
            {
                var contract = save.contracts[i];
                if (contract != null && contract.playerId == playerId)
                    found = Math.Max(found, contract.expirySeason);
            }
            return found;
        }

        /// <summary>
        /// Fills in contract end dates for the managed squad. Generated players
        /// get a deterministic 1-3 season deal so every career starts with a
        /// spread of expiring contracts.
        /// </summary>
        public static void EnsureContracts(CareerSaveData save)
        {
            if (save == null)
                return;

            var squad = GetSquad(save, save.managedClubId);
            var expiries = new Dictionary<string, int>(StringComparer.Ordinal);
            if (save.contracts != null)
            {
                foreach (var contract in save.contracts)
                {
                    if (contract == null || string.IsNullOrEmpty(contract.playerId))
                        continue;
                    expiries[contract.playerId] = expiries.TryGetValue(contract.playerId, out var known)
                        ? Math.Max(known, contract.expirySeason)
                        : contract.expirySeason;
                }
            }

            // Rebuilt in squad order so the save stays stable between writes,
            // and so contracts for sold players are dropped automatically.
            var contracts = new CareerContract[squad.Length];
            for (var i = 0; i < squad.Length; i++)
            {
                var playerId = squad[i].Id;
                contracts[i] = new CareerContract
                {
                    playerId = playerId,
                    expirySeason = Math.Min(CareerAgeSystem.FinalSeason(save, squad[i]),
                        expiries.TryGetValue(playerId, out var expiry)
                            ? Math.Max(save.season, expiry)
                            : save.season + 1 + WorldHash.Index(playerId + "|contract", 3))
                };
            }

            save.contracts = contracts;
            if (string.IsNullOrEmpty(save.nextStarterId) || !squad.Any(p => p.Id == save.nextStarterId))
                save.nextStarterId = string.Empty;
        }

        /// <summary>
        /// Runs at the end of a season, before the season counter advances.
        /// Expired contracts are not renewed and the player leaves on a free
        /// transfer, unless that would drop the squad below the minimum size or
        /// leave it without a goalkeeper.
        /// </summary>
        public static void ProcessSeasonChange(CareerSaveData save)
        {
            if (save == null)
                return;

            EnsureContracts(save);
            var squad = GetSquad(save, save.managedClubId);
            var expiring = squad
                // Retiring players are replaced at their current club after the season ends.
                .Where(player => player.Age < CareerAgeSystem.RetirementAge - 1 &&
                    ContractExpiry(save, player.Id) <= save.season)
                .OrderBy(player => player.Overall)
                .ThenBy(player => player.Name, StringComparer.Ordinal)
                .ToArray();

            // Several contracts can expire together. Update both counts after each release so later
            // decisions still protect the minimum squad and the last keeper.
            var remaining = squad.Length;
            var keepers = squad.Count(player => player.Position == PlayerPosition.Goalkeeper);
            foreach (var player in expiring)
            {
                if (remaining - 1 < MinimumSquadSize)
                    break;
                if (player.Position == PlayerPosition.Goalkeeper && keepers - 1 < 1)
                    continue;

                remaining--;
                if (player.Position == PlayerPosition.Goalkeeper)
                    keepers--;
                RecordMove(save, player.Id, string.Empty, 0);
                RemoveContract(save, player.Id);
            }

            Invalidate();
            EnsureContracts(save);
        }

        private static bool TryGetOwnedPlayer(CareerSaveData save, string playerId, out WorldPlayer player,
            out string message, bool leaving = true)
        {
            message = string.Empty;
            player = ResolvePlayer(save, playerId);
            if (save == null || player == null)
            {
                message = "That player could not be found.";
                return false;
            }

            if (ClubOf(save, playerId) != save.managedClubId)
            {
                message = player.Name + " is not in your squad.";
                return false;
            }

            if (!leaving)
                return true;
            var squad = GetSquad(save, save.managedClubId);
            if (squad.Length <= MinimumSquadSize)
            {
                message = $"Your squad must keep at least {MinimumSquadSize} players.";
                return false;
            }

            if (player.Position == PlayerPosition.Goalkeeper &&
                squad.Count(item => item.Position == PlayerPosition.Goalkeeper) <= 1)
            {
                message = "You must keep at least one goalkeeper.";
                return false;
            }

            return true;
        }

        private static void SetContract(CareerSaveData save, string playerId, int expirySeason)
        {
            var contracts = save.contracts ?? Array.Empty<CareerContract>();
            for (var i = 0; i < contracts.Length; i++)
            {
                if (contracts[i] == null || contracts[i].playerId != playerId)
                    continue;
                contracts[i].expirySeason = expirySeason;
                save.contracts = contracts;
                return;
            }

            var extended = new CareerContract[contracts.Length + 1];
            Array.Copy(contracts, extended, contracts.Length);
            extended[contracts.Length] = new CareerContract
            {
                playerId = playerId,
                expirySeason = expirySeason
            };
            save.contracts = extended;
        }

        private static void RemoveContract(CareerSaveData save, string playerId)
        {
            if (save?.contracts == null)
                return;

            save.contracts = save.contracts
                .Where(contract => contract != null && contract.playerId != playerId)
                .ToArray();
        }
    }
}
