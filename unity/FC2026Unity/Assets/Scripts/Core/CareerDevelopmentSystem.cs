using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    // Focus is persisted as an integer. Keep these values stable across saves.
    public enum CareerTrainingFocus
    {
        Pace = 0,
        Shooting = 1,
        Passing = 2,
        Defending = 3,
        Physical = 4,
        Dribbling = 5
    }

    [Serializable]
    public sealed class CareerPlayerDevelopment
    {
        public string playerId = string.Empty;
        public int potential;
        public int focus = (int)CareerTrainingFocus.Passing;
        public int trainingPoints;
        public int lastTrainedSeason;
        public int lastTrainedMatchweek;
        public int paceBonus;
        public int shootingBonus;
        public int passingBonus;
        public int defendingBonus;
        public int physicalBonus;
        public int dribblingBonus;
        public int overallBonus;

        internal CareerPlayerDevelopment Copy() => (CareerPlayerDevelopment)MemberwiseClone();
    }

    /// <summary>
    /// Deterministic player training and progression for the managed club.
    /// Development is stored as compact bonuses; the generated world remains
    /// immutable and bonuses are applied only to career squad clones.
    /// </summary>
    public static class CareerDevelopmentSystem
    {
        public const int TrainingPointsPerSession = 25;
        public const int PointsPerAttributeGain = 100;
        public const int MaxDevelopmentRecords = CareerTransferSystem.MaxSquadSize;

        public static void EnsureDevelopment(CareerSaveData save)
        {
            if (save == null)
                return;

            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var existing = new Dictionary<string, CareerPlayerDevelopment>(StringComparer.Ordinal);
            if (save.playerDevelopment != null)
            {
                foreach (var item in save.playerDevelopment)
                {
                    if (item != null && !string.IsNullOrEmpty(item.playerId))
                        existing[item.playerId] = item;
                }
            }

            var records = new CareerPlayerDevelopment[squad.Length];
            for (var i = 0; i < squad.Length; i++)
            {
                var player = squad[i];
                if (existing.TryGetValue(player.Id, out var record))
                {
                    NormalizeRecord(record, CareerTransferSystem.ResolvePlayer(save, player.Id));
                    records[i] = record;
                    continue;
                }

                var graduate = AcademyProspect.FromRegistration(save, CareerTransferSystem.LatestMove(save, player.Id));
                records[i] = new CareerPlayerDevelopment
                {
                    playerId = player.Id,
                    potential = graduate?.Potential ??
                        Math.Min(99, player.Overall + 3 + WorldHash.Index(player.Id + "|potential", 9)),
                    focus = (int)CareerTrainingFocus.Passing
                };
            }

            save.playerDevelopment = records;
            CareerTransferSystem.Invalidate();
        }

        public static bool TrainPlayer(CareerSaveData save, string playerId, CareerTrainingFocus focus,
            out string message)
        {
            message = string.Empty;
            if (save == null || !Enum.IsDefined(typeof(CareerTrainingFocus), focus))
            {
                message = "Choose a valid training focus.";
                return false;
            }

            var player = CareerTransferSystem.GetSquad(save, save.managedClubId)
                .FirstOrDefault(item => item.Id == playerId);
            if (player == null)
            {
                message = "That player is not in your squad.";
                return false;
            }

            if (player.Age > 29)
            {
                message = player.Name + " is beyond the normal development age.";
                return false;
            }

            EnsureDevelopment(save);
            var record = Find(save, playerId);
            if (record == null)
            {
                message = "Player development data could not be created.";
                return false;
            }

            if (record.lastTrainedSeason == save.season &&
                record.lastTrainedMatchweek == save.matchweek)
            {
                message = player.Name + " has already trained this matchweek.";
                return false;
            }

            var effectiveOverall = Math.Min(99, player.Overall);
            if (effectiveOverall >= record.potential)
            {
                message = player.Name + " has reached their current potential.";
                return false;
            }

            if (!CanImprove(player, focus))
            {
                message = player.Name + " cannot improve that attribute further.";
                return false;
            }

            if (record.focus != (int)focus)
                record.trainingPoints = 0;
            record.focus = (int)focus;
            record.trainingPoints = Math.Min(PointsPerAttributeGain,
                record.trainingPoints + TrainingPointsPerSession);
            record.lastTrainedSeason = save.season;
            record.lastTrainedMatchweek = save.matchweek;

            if (record.trainingPoints >= PointsPerAttributeGain)
            {
                record.trainingPoints -= PointsPerAttributeGain;
                if (!AddAttributeBonus(record, focus))
                {
                    message = player.Name + " cannot improve that attribute further.";
                    return false;
                }

                var totalGains = record.paceBonus + record.shootingBonus + record.passingBonus
                                 + record.defendingBonus + record.physicalBonus + record.dribblingBonus;
                if (totalGains % 3 == 0 && player.Overall < record.potential)
                    record.overallBonus++;
                message = player.Name + " improved their " + FocusName(focus) + ".";
            }
            else
            {
                message = player.Name + " completed a " + FocusName(focus) + " training session.";
            }

            CareerTransferSystem.Invalidate();
            return true;
        }

        // Training spends a weekly session. Keep the prior progress available
        // until the career save succeeds, including when a session earns a bonus.
        internal static bool TrainAndSave(CareerSaveData save, string playerId, CareerTrainingFocus focus,
            Func<CareerSaveData, bool> persist, out string message)
        {
            var previous = save?.playerDevelopment?.Select(item => item?.Copy()).ToArray();
            if (!TrainPlayer(save, playerId, focus, out message)) return false;
            if (persist(save)) return true;

            save.playerDevelopment = previous ?? Array.Empty<CareerPlayerDevelopment>();
            CareerTransferSystem.Invalidate();
            message = "Training could not be saved. You can retry this session.";
            return false;
        }

        public static void Apply(CareerSaveData save, WorldPlayer player)
        {
            if (save == null || player == null)
                return;

            var record = Find(save, player.Id);
            if (record == null)
                return;

            player.Pace = ClampAttribute(player.Pace + record.paceBonus);
            player.Shooting = ClampAttribute(player.Shooting + record.shootingBonus);
            player.Passing = ClampAttribute(player.Passing + record.passingBonus);
            player.Defending = ClampAttribute(player.Defending + record.defendingBonus);
            player.Physical = ClampAttribute(player.Physical + record.physicalBonus);
            player.Dribbling = ClampAttribute(player.Dribbling + record.dribblingBonus);
            player.Overall = Math.Min(record.potential, ClampAttribute(player.Overall + record.overallBonus));
        }

        public static int Potential(CareerSaveData save, string playerId)
        {
            return Find(save, playerId)?.potential ?? 0;
        }

        public static void Normalize(CareerSaveData save)
        {
            if (save == null)
                return;

            save.playerDevelopment ??= Array.Empty<CareerPlayerDevelopment>();
            EnsureDevelopment(save);
        }

        public static bool DataIsValid(CareerSaveData save)
        {
            if (save == null || save.playerDevelopment == null ||
                save.playerDevelopment.Length > MaxDevelopmentRecords)
                return false;

            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            if (save.playerDevelopment.Length != squad.Length)
                return false;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in save.playerDevelopment)
            {
                var player = record == null ? null : CareerTransferSystem.ResolvePlayer(save, record.playerId);
                if (record == null || player == null || !seen.Add(record.playerId) ||
                    CareerTransferSystem.ClubOf(save, record.playerId) != save.managedClubId ||
                    record.potential < player.Overall || record.potential > 99 ||
                    record.trainingPoints < 0 || record.trainingPoints >= PointsPerAttributeGain ||
                    record.focus < 0 || record.focus > (int)CareerTrainingFocus.Dribbling ||
                    record.paceBonus < 0 || record.shootingBonus < 0 || record.passingBonus < 0 ||
                    record.defendingBonus < 0 || record.physicalBonus < 0 || record.dribblingBonus < 0 ||
                    record.overallBonus < 0 || player.Overall + record.overallBonus > record.potential ||
                    record.lastTrainedSeason < 0 || record.lastTrainedMatchweek < 0 ||
                    record.lastTrainedMatchweek > WorldDatabase.MatchweeksPerSeason)
                    return false;
            }

            return squad.All(player => seen.Contains(player.Id));
        }

        private static CareerPlayerDevelopment Find(CareerSaveData save, string playerId)
        {
            if (save?.playerDevelopment == null || string.IsNullOrEmpty(playerId))
                return null;

            for (var i = 0; i < save.playerDevelopment.Length; i++)
            {
                var record = save.playerDevelopment[i];
                if (record != null && record.playerId == playerId)
                    return record;
            }
            return null;
        }

        private static void NormalizeRecord(CareerPlayerDevelopment record, WorldPlayer player)
        {
            if (record == null || player == null)
                return;

            record.potential = Math.Max(player.Overall, Math.Min(99, record.potential));
            record.trainingPoints = Math.Max(0, Math.Min(PointsPerAttributeGain - 1, record.trainingPoints));
            record.focus = Math.Max(0, Math.Min((int)CareerTrainingFocus.Dribbling, record.focus));
            record.paceBonus = Math.Max(0, Math.Min(99 - player.Pace, record.paceBonus));
            record.shootingBonus = Math.Max(0, Math.Min(99 - player.Shooting, record.shootingBonus));
            record.passingBonus = Math.Max(0, Math.Min(99 - player.Passing, record.passingBonus));
            record.defendingBonus = Math.Max(0, Math.Min(99 - player.Defending, record.defendingBonus));
            record.physicalBonus = Math.Max(0, Math.Min(99 - player.Physical, record.physicalBonus));
            record.dribblingBonus = Math.Max(0, Math.Min(99 - player.Dribbling, record.dribblingBonus));
            record.overallBonus = Math.Max(0, Math.Min(record.potential - player.Overall, record.overallBonus));
            record.lastTrainedSeason = Math.Max(0, record.lastTrainedSeason);
            record.lastTrainedMatchweek = Math.Max(0,
                Math.Min(WorldDatabase.MatchweeksPerSeason, record.lastTrainedMatchweek));
        }

        private static bool CanImprove(WorldPlayer player, CareerTrainingFocus focus)
        {
            switch (focus)
            {
                case CareerTrainingFocus.Pace: return player.Pace < 99;
                case CareerTrainingFocus.Shooting: return player.Shooting < 99;
                case CareerTrainingFocus.Passing: return player.Passing < 99;
                case CareerTrainingFocus.Defending: return player.Defending < 99;
                case CareerTrainingFocus.Physical: return player.Physical < 99;
                case CareerTrainingFocus.Dribbling: return player.Dribbling < 99;
                default: return false;
            }
        }

        private static bool AddAttributeBonus(CareerPlayerDevelopment record, CareerTrainingFocus focus)
        {
            switch (focus)
            {
                case CareerTrainingFocus.Pace: record.paceBonus++; break;
                case CareerTrainingFocus.Shooting: record.shootingBonus++; break;
                case CareerTrainingFocus.Passing: record.passingBonus++; break;
                case CareerTrainingFocus.Defending: record.defendingBonus++; break;
                case CareerTrainingFocus.Physical: record.physicalBonus++; break;
                case CareerTrainingFocus.Dribbling: record.dribblingBonus++; break;
                default: return false;
            }
            return true;
        }

        private static int ClampAttribute(int value)
        {
            return Math.Max(1, Math.Min(99, value));
        }

        private static string FocusName(CareerTrainingFocus focus)
        {
            return focus.ToString().ToLowerInvariant();
        }
    }
}
