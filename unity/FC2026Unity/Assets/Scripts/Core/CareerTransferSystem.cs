using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    /// <summary>
    /// Transfer market and contracts for the worldwide career. The generated
    /// squads stay authoritative; the save only stores one recent move per
    /// player plus the managed squad's contract end dates, so clubs and players
    /// are rebuilt deterministically on every launch. The market covers the
    /// managed division, free agents and cross-border scouting, and AI clubs in
    /// the managed division run a deterministic transfer window each season.
    /// </summary>
    public static partial class CareerTransferSystem
    {
        public const int MaxSquadSize = 26;
        public const int MinimumSquadSize = 12;
        public const int ContractYears = 3;
        // Allow room for graduates on top of both tiers' 102,400 generated players.
        public const int MaxStoredMoves = 131_072;
        public const int MaxAiMovesPerWindow = 24;
        public const int MaxTransferSummaryLength = 200;
        private const int DomesticPremiumPercent = 15;
        private const int ForeignBasePremiumPercent = 20;
        private const int ForeignPremiumPerStrength = 5;

        // The cache is only valid for the loaded career; every mutation and
        // every career load calls Invalidate.
        private static readonly Dictionary<string, WorldPlayer[]> SquadCache = new(StringComparer.Ordinal);
        private static CareerSaveData CachedSave;
        private static int cachedSeason;

        public static void Invalidate()
        {
            SquadCache.Clear();
            CachedSave = null;
        }

        // LeagueId on a generated club identifies its original division, even
        // after promotion. Single-division careers only use the original top tier.
        private static bool Available(CareerSaveData save, string clubId)
        {
            var club = WorldDatabase.GetClub(clubId);
            return club != null && (save == null || save.twoDivisions ||
                club.LeagueId == WorldDatabase.GetLeagueForCountry(club.CountryId)?.Id);
        }

        public static WorldPlayer[] GetSquad(CareerSaveData save, string clubId)
        {
            // A new career can use the same club IDs as the previous one. Do not
            // let the previous save's transfer state leak into the new career.
            if (!ReferenceEquals(CachedSave, save) || cachedSeason != (save?.season ?? 0))
            {
                SquadCache.Clear();
                CachedSave = save;
                cachedSeason = save?.season ?? 0;
            }

            if (string.IsNullOrEmpty(clubId))
                return Array.Empty<WorldPlayer>();
            if (SquadCache.TryGetValue(clubId, out var cached))
                return cached;
            if (!Available(save, clubId))
                return Array.Empty<WorldPlayer>();

            var origin = WorldDatabase.GetSquad(clubId);
            var resolved = new List<WorldPlayer>(origin.Length + 4);
            var present = new HashSet<string>(StringComparer.Ordinal);

            foreach (var source in origin)
            {
                var player = CareerAgeSystem.Current(save, source);
                if (player == null || !present.Add(player.Id))
                    continue;
                if (save != null && IsMovedAway(save, player.Id, clubId))
                    continue;
                resolved.Add(player);
            }

            // The first pass covered the original roster. Incoming transfers and academy graduates
            // join here. Match full player IDs when tracing a missing registration.
            if (save?.playerMoves != null)
            {
                foreach (var move in save.playerMoves)
                {
                    if (move == null || move.clubId != clubId || string.IsNullOrEmpty(move.playerId))
                        continue;
                    if (!present.Add(move.playerId))
                        continue;

                    var player = ResolveMove(save, move);
                    if (player != null)
                        resolved.Add(player);
                }
            }

            // Shirt numbers follow this ordering, before training bonuses are applied. A change in
            // displayed overall alone need not change the shirt number.
            var ordered = resolved
                .OrderBy(player => player.Position)
                .ThenByDescending(player => player.Overall)
                .ThenBy(player => player.Name, StringComparer.Ordinal)
                .ToArray();

            // Age projection already made private copies of the world players.
            for (var i = 0; i < ordered.Length; i++)
            {
                ordered[i].ClubId = clubId;
                ordered[i].ShirtNumber = i + 1;
                CareerDevelopmentSystem.Apply(save, ordered[i]);
            }

            SquadCache[clubId] = ordered;
            return ordered;
        }

        private static WorldPlayer Occupant(CareerSaveData save, string id, CareerPlayerMove move = null)
        {
            var source = WorldDatabase.GetPlayer(CareerAgeSystem.SourceId(id));
            if (source != null)
                return Available(save, source.ClubId) ? CareerAgeSystem.Current(save, source) : null;
            return AcademyProspect.FromRegistration(save, move ?? LatestMove(save, id))?.Player;
        }

        private static WorldPlayer ResolveMove(CareerSaveData save, CareerPlayerMove move)
        {
            var current = Occupant(save, move.playerId, move);
            return current?.Id == move.playerId ? current : null;
        }

        internal static WorldPlayer ResolvePlayer(CareerSaveData save, string playerId)
        {
            var current = Occupant(save, playerId);
            return current?.Id == playerId ? current : null;
        }

        // At rollover, retired players' replacements stay with their current club
        // or enter the free agent pool. Old contracts and training are keyed by
        // the outgoing id and drop out during the usual squad normalization.
        internal static void RefreshRegistrations(CareerSaveData save)
        {
            Invalidate();
            if (save.playerMoves == null)
                return;
            foreach (var move in save.playerMoves)
            {
                if (move == null)
                    continue;
                var current = Occupant(save, move.playerId, move);
                if (current == null || move.playerId == current.Id)
                    continue;
                move.playerId = current.Id;
                move.season = save.season;
                move.fee = 0;
            }
        }

        public static string ClubOf(CareerSaveData save, string playerId)
        {
            var move = LatestMove(save, playerId);
            // An existing move with an empty club ID records a release. Falling through to the
            // original roster would send the free agent back to their old team.
            if (move != null)
                return move.clubId ?? string.Empty;

            var player = ResolvePlayer(save, playerId);
            return player?.ClubId ?? string.Empty;
        }

        public static bool IsFreeAgent(CareerSaveData save, string playerId)
        {
            var move = LatestMove(save, playerId);
            return move != null && string.IsNullOrEmpty(move.clubId);
        }

        private static bool IsMovedAway(CareerSaveData save, string playerId, string clubId)
        {
            var move = LatestMove(save, playerId);
            return move != null && move.clubId != clubId;
        }

        internal static CareerPlayerMove LatestMove(CareerSaveData save, string playerId)
        {
            if (save?.playerMoves == null || string.IsNullOrEmpty(playerId))
                return null;

            for (var i = save.playerMoves.Length - 1; i >= 0; i--)
            {
                var move = save.playerMoves[i];
                if (move != null && move.playerId == playerId)
                    return move;
            }
            return null;
        }

        private static void RecordMove(CareerSaveData save, string playerId, string clubId, int fee)
        {
            if (playerId == save.nextStarterId && clubId != save.managedClubId)
                save.nextStarterId = string.Empty;
            var moves = save.playerMoves ?? Array.Empty<CareerPlayerMove>();
            for (var i = moves.Length - 1; i >= 0; i--)
            {
                if (moves[i] == null || moves[i].playerId != playerId)
                    continue;
                moves[i].clubId = clubId;
                moves[i].season = save.season;
                moves[i].fee = fee;
                save.playerMoves = moves;
                return;
            }

            var extended = new CareerPlayerMove[moves.Length + 1];
            Array.Copy(moves, extended, moves.Length);
            extended[moves.Length] = new CareerPlayerMove
            {
                playerId = playerId,
                clubId = clubId,
                season = save.season,
                fee = fee
            };
            save.playerMoves = extended;
        }

        private static CareerPlayerMove[] CompactMoves(CareerPlayerMove[] moves)
        {
            if (moves == null || moves.Length == 0)
                return Array.Empty<CareerPlayerMove>();

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var kept = new List<CareerPlayerMove>(moves.Length);
            // Read backwards so the most recent destination wins when older saves contain several
            // moves for one player. Restore chronological order after filtering.
            for (var i = moves.Length - 1; i >= 0; i--)
            {
                var move = moves[i];
                if (move == null || string.IsNullOrEmpty(move.playerId) || !seen.Add(move.playerId))
                    continue;
                kept.Add(new CareerPlayerMove
                {
                    playerId = move.playerId,
                    clubId = move.clubId ?? string.Empty,
                    season = Math.Max(0, move.season),
                    fee = Math.Max(0, move.fee)
                });
            }

            kept.Reverse();
            return kept.ToArray();
        }

        internal static WorldPlayer Clone(WorldPlayer source)
        {
            return new WorldPlayer
            {
                Id = source.Id,
                ClubId = source.ClubId,
                Name = source.Name,
                Position = source.Position,
                ShirtNumber = source.ShirtNumber,
                Age = source.Age,
                Overall = source.Overall,
                Pace = source.Pace,
                Shooting = source.Shooting,
                Passing = source.Passing,
                Defending = source.Defending,
                Physical = source.Physical,
                Balance = source.Balance,
                Agility = source.Agility,
                Dribbling = source.Dribbling,
                HeightCm = source.HeightCm,
                LeftFooted = source.LeftFooted,
                SkinTone = source.SkinTone,
                HairColor = source.HairColor,
                HairStyle = source.HairStyle,
                FaceVariant = source.FaceVariant
            };
        }
    }

    public sealed class TransferTarget
    {
        public WorldPlayer Player;
        public string ClubId = string.Empty;
        public int Price;
        public int Wage;
    }
}
