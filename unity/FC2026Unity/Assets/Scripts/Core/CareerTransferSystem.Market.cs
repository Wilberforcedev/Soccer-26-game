using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    public static partial class CareerTransferSystem
    {
        public static int MarketValue(WorldPlayer player)
        {
            if (player == null)
                return 0;

            var core = Math.Max(1, player.Overall - 38);
            var value = core * core * 12000.0;
            value *= PositionFactor(player.Position);
            value *= AgeFactor(player.Age);
            var rounded = (int)Math.Round(value / 25000.0) * 25000;
            return Math.Max(25000, rounded);
        }

        public static int Wage(WorldPlayer player)
        {
            if (player == null)
                return 0;
            var wage = (int)Math.Round(MarketValue(player) / 900.0 / 100.0) * 100;
            return Math.Max(500, wage);
        }

        public static int PriceFor(CareerSaveData save, string playerId)
        {
            var player = ResolvePlayer(save, playerId);
            // A zero quote can mean lookup failed. Check IsFreeAgent before treating it as an
            // available free signing.
            if (player == null)
                return 0;
            if (IsFreeAgent(save, playerId))
                return 0;

            var value = MarketValue(player);
            return value + value * PremiumPercent(save, playerId) / 100;
        }

        /// <summary>
        /// Domestic signings pay the 15% selling premium. Players owned by a
        /// club in another country add a scouting premium scaled by that
        /// country's strength (25% at strength 1 up to 45% at strength 5).
        /// </summary>
        public static int PremiumPercent(CareerSaveData save, string playerId) =>
            ClubPremium(save, WorldDatabase.GetClub(ClubOf(save, playerId)));

        internal static int ClubPremium(CareerSaveData save, WorldClub club)
        {
            if (club == null)
                return 0;
            if (!IsForeign(save, club.CountryId))
                return DomesticPremiumPercent;

            var country = WorldDatabase.GetCountry(club.CountryId);
            var strength = country == null ? 2 : country.Strength;
            return ForeignBasePremiumPercent + strength * ForeignPremiumPerStrength;
        }

        private static bool IsForeign(CareerSaveData save, string countryId) =>
            save != null && countryId != CareerLeagueSystem.GetManagedLeague(save)?.CountryId;

        public static bool IsForeignPlayer(CareerSaveData save, string playerId)
        {
            var club = WorldDatabase.GetClub(ClubOf(save, playerId));
            return club != null && IsForeign(save, club.CountryId);
        }

        public static int WageBill(CareerSaveData save)
        {
            if (save == null)
                return 0;

            var total = 0;
            foreach (var player in GetSquad(save, save.managedClubId))
                total += Wage(player);
            return total;
        }

        public static int WageBudget(WorldClub club)
        {
            var strength = club == null ? 50 : Math.Max(30, club.Strength);
            return (strength - 30) * (strength - 30) * 260 + 100_000;
        }

        public static TransferTarget[] GetMarket(CareerSaveData save)
        {
            if (save == null)
                return Array.Empty<TransferTarget>();

            // The market starts with the current division. To trace a player after relegation, also
            // check the other division through GetScoutSquad.
            var clubs = CareerLeagueSystem.GetClubs(save);
            var targets = new List<TransferTarget>(WorldDatabase.PlayersPerClub * clubs.Length);
            foreach (var club in clubs)
            {
                if (club.Id != save.managedClubId)
                    AddClubPlayers(save, club.Id, targets);
            }

            // Released players have no selling club and no transfer fee.
            foreach (var move in save.playerMoves ?? Array.Empty<CareerPlayerMove>())
            {
                if (move == null || !string.IsNullOrEmpty(move.clubId) || string.IsNullOrEmpty(move.playerId))
                    continue;

                var player = ResolveMove(save, move);
                if (player != null)
                    targets.Add(new TransferTarget { Player = player, Wage = Wage(player) });
            }

            return RankTargets(targets);
        }

        /// <summary>
        /// Scout any other club in the career. Cross-border deals include the
        /// foreign premium, even for players born in the managed country.
        /// </summary>
        public static TransferTarget[] GetScoutSquad(CareerSaveData save, string clubId)
        {
            if (save == null || string.IsNullOrEmpty(clubId) || clubId == save.managedClubId)
                return Array.Empty<TransferTarget>();

            var club = WorldDatabase.GetClub(clubId);
            if (club == null)
                return Array.Empty<TransferTarget>();

            var targets = new List<TransferTarget>(WorldDatabase.PlayersPerClub);
            AddClubPlayers(save, club.Id, targets);
            return RankTargets(targets);
        }

        private static void AddClubPlayers(CareerSaveData save, string clubId, List<TransferTarget> targets)
        {
            foreach (var player in GetSquad(save, clubId))
            {
                targets.Add(new TransferTarget
                {
                    Player = player,
                    ClubId = clubId,
                    Price = PriceFor(save, player.Id),
                    Wage = Wage(player)
                });
            }
        }

        private static TransferTarget[] RankTargets(IEnumerable<TransferTarget> targets)
        {
            return targets
                .OrderByDescending(target => target.Player.Overall)
                .ThenBy(target => target.Player.Name, StringComparer.Ordinal)
                .ToArray();
        }

        private static double PositionFactor(PlayerPosition position)
        {
            return position switch
            {
                PlayerPosition.Goalkeeper => 0.9,
                PlayerPosition.Defender => 1.0,
                PlayerPosition.Midfielder => 1.1,
                _ => 1.15
            };
        }

        private static double AgeFactor(int age)
        {
            if (age <= 20)
                return 1.4;
            if (age <= 23)
                return 1.3;
            if (age <= 26)
                return 1.15;
            if (age <= 29)
                return 1.0;
            if (age <= 31)
                return 0.85;
            if (age <= 33)
                return 0.7;
            return 0.5;
        }

        public static string FormatMoney(int value)
        {
            if (value >= 1_000_000)
                return (value / 1_000_000f).ToString("0.#") + "M";
            if (value >= 1_000)
                return (value / 1_000f).ToString("0.#") + "K";
            return value.ToString();
        }
    }

    internal readonly struct TransferBudget
    {
        internal readonly int Balance, WageBill, WageLimit, SquadSize;

        internal TransferBudget(CareerSaveData save)
        {
            Balance = save.transferBudget;
            WageBill = CareerTransferSystem.WageBill(save);
            WageLimit = CareerTransferSystem.WageBudget(CareerLeagueSystem.GetManagedClub(save));
            SquadSize = CareerTransferSystem.GetSquad(save, save.managedClubId).Length;
        }

        // This is the card filter. If a highlighted offer fails at confirmation, compare this
        // snapshot with the live checks in SignPlayer.
        internal bool Allows(TransferTarget target) => SquadSize < CareerTransferSystem.MaxSquadSize &&
            target.Price <= Balance && target.Wage <= WageLimit - WageBill;

        internal TransferTarget[] Filter(TransferTarget[] targets, PlayerPosition? position, bool affordableOnly)
        {
            if (!position.HasValue && !affordableOnly)
                return targets;

            var matches = new List<TransferTarget>();
            foreach (var target in targets)
            {
                if (position.HasValue && target.Player.Position != position.Value)
                    continue;
                if (!affordableOnly || Allows(target))
                    matches.Add(target);
            }
            return matches.ToArray();
        }
    }
}
