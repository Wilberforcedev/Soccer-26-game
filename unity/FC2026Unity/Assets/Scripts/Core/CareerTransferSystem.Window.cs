using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    public static partial class CareerTransferSystem
    {
        /// <summary>
        /// Runs once per season at rollover. AI clubs in the managed division
        /// make a bounded, deterministic set of transfers: sales inside the
        /// division, cross-border purchases, and releases. The managed squad is
        /// never touched. The move log stays compact because it stores one row
        /// per player, so the save does not grow with the number of windows.
        /// </summary>
        public static void ProcessAiTransferWindow(CareerSaveData save)
        {
            if (save == null)
                return;

            var clubs = CareerLeagueSystem.GetClubs(save)
                .Where(club => club.Id != save.managedClubId)
                .ToArray();

            save.lastTransferSummary = string.Empty;
            if (clubs.Length == 0)
                return;

            var seed = unchecked((uint)(save.worldSeed * 397
                                        ^ save.season * 7919
                                        ^ WorldHash.Combine(save.leagueId)));
            var random = new DeterministicRandom(seed);
            var moves = 0;
            var headline = string.Empty;
            var headlineFee = 0;

            // All clubs share one random stream. If two runs diverge, compare the first differing club
            // and the number of attempts made by its predecessors.
            foreach (var club in clubs)
            {
                var sales = random.Range(0, 3);
                for (var i = 0; i < sales && moves < MaxAiMovesPerWindow; i++)
                {
                    if (!TryAiSell(save, club, random, ref moves))
                        break;
                }

                var signings = random.Range(0, 3);
                for (var i = 0; i < signings && moves < MaxAiMovesPerWindow; i++)
                {
                    if (!TryAiBuy(save, club, random, ref moves, ref headline, ref headlineFee))
                        break;
                }
            }

            Invalidate();
            save.lastTransferSummary = moves == 0
                ? "No AI transfer activity this window."
                : headline.Length > 0
                    ? $"AI window: {moves} moves  •  {headline}"
                    : $"AI window: {moves} moves.";
        }

        private static bool TryAiSell(CareerSaveData save, WorldClub club, DeterministicRandom random, ref int moves)
        {
            Invalidate();
            var squad = GetSquad(save, club.Id);
            if (squad.Length <= MinimumSquadSize)
                return false;

            var keepers = 0;
            var candidates = new List<WorldPlayer>(squad.Length);
            foreach (var player in squad)
            {
                if (player.Position == PlayerPosition.Goalkeeper)
                    keepers++;
                if (LatestMove(save, player.Id)?.season == save.season)
                    continue;
                candidates.Add(player);
            }

            if (candidates.Count == 0)
                return false;

            var seller = candidates[random.Range(0, candidates.Count)];
            if (seller.Position == PlayerPosition.Goalkeeper && keepers <= 1)
                return false;

            var seed = seller.Id + "|ai-sell|" + save.season;
            WorldClub buyer = null;
            if (random.Range(0, 100) < 60)
                buyer = PickDomesticBuyer(save, seed, club.Id);
            buyer ??= PickForeignBuyer(save, seed);
            if (buyer == null)
                return false;

            RecordMove(save, seller.Id, buyer.Id, MarketValue(seller));
            Invalidate();
            moves++;
            return true;
        }

        private static bool TryAiBuy(CareerSaveData save, WorldClub club, DeterministicRandom random,
            ref int moves, ref string headline, ref int headlineFee)
        {
            Invalidate();
            if (GetSquad(save, club.Id).Length >= MaxSquadSize)
                return false;

            // A club may finish the window without a signing. Each rejected seller uses one attempt,
            // even when it has too few players to sell.
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var sellerClub = PickForeignClub(save, random);
                if (sellerClub == null)
                    continue;

                Invalidate();
                var squad = GetSquad(save, sellerClub.Id);
                if (squad.Length <= MinimumSquadSize)
                    continue;

                var player = squad[random.Range(0, squad.Length)];
                if (player.Position == PlayerPosition.Goalkeeper &&
                    squad.Count(item => item.Position == PlayerPosition.Goalkeeper) <= 1)
                    continue;
                if (LatestMove(save, player.Id)?.season == save.season)
                    continue;

                var fee = MarketValue(player);
                RecordMove(save, player.Id, club.Id, fee);
                Invalidate();
                moves++;

                if (fee > headlineFee)
                {
                    headlineFee = fee;
                    headline = $"{player.Name}: {sellerClub.ShortName} → {club.ShortName} ({FormatMoney(fee)})";
                }
                return true;
            }

            return false;
        }

        private static WorldClub[] ForeignClubs(CareerSaveData save, WorldCountry country, bool secondDivision)
        {
            if (country == null || !IsForeign(save, country.Id))
                return Array.Empty<WorldClub>();

            var league = secondDivision ? WorldDatabase.GetSecondLeagueForCountry(country.Id)
                : WorldDatabase.GetLeagueForCountry(country.Id);
            return WorldDatabase.GetLeagueClubs(league?.Id);
        }

        private static WorldClub PickForeignClub(CareerSaveData save, DeterministicRandom random)
        {
            var countries = WorldDatabase.GetCountries();
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var country = countries[random.Range(0, countries.Count)];
                // Preserve the existing random sequence in single-division careers.
                var clubs = ForeignClubs(save, country, save.twoDivisions && random.Range(0, 2) == 1);
                if (clubs.Length > 0)
                    return clubs[random.Range(0, clubs.Length)];
            }
            return null;
        }

        private static WorldClub PickBuyer(CareerSaveData save, string playerId)
        {
            var seed = playerId + "|buyer|" + save.season;
            if (WorldHash.Index(seed, 100) < 60)
            {
                var domestic = PickDomesticBuyer(save, seed, string.Empty);
                if (domestic != null)
                    return domestic;
            }

            return PickForeignBuyer(save, seed);
        }

        private static WorldClub PickDomesticBuyer(CareerSaveData save, string seed, string excludedClubId)
        {
            var buyers = CareerLeagueSystem.GetClubs(save)
                .Where(club => club.Id != save.managedClubId
                               && club.Id != excludedClubId
                               && GetSquad(save, club.Id).Length < MaxSquadSize)
                .ToArray();
            return buyers.Length == 0 ? null : buyers[WorldHash.Index(seed + "|domestic", buyers.Length)];
        }

        private static WorldClub PickForeignBuyer(CareerSaveData save, string seed)
        {
            var countries = WorldDatabase.GetCountries();
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var country = countries[WorldHash.Index(seed + "|country|" + attempt, countries.Count)];
                var clubs = ForeignClubs(save, country, save.twoDivisions &&
                    WorldHash.Index(seed + "|division|" + attempt, 100) < 50);
                if (clubs.Length == 0)
                    continue;

                var club = clubs[WorldHash.Index(seed + "|club|" + attempt, clubs.Length)];
                if (club != null && GetSquad(save, club.Id).Length < MaxSquadSize)
                    return club;
            }
            return null;
        }
    }
}
