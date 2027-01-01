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
        public int fatigue;
        public int fitnessSeason;
        public int fitnessWeek;
        public int paceBonus;
        public int shootingBonus;
        public int passingBonus;
        public int defendingBonus;
        public int physicalBonus;
        public int dribblingBonus;
        public int overallBonus;

        internal CareerPlayerDevelopment Copy() => (CareerPlayerDevelopment)MemberwiseClone();
    }

    // Session previews own a copy of the proposed record. Browsing the
    // training screen must never consume a player's matchweek.
    public sealed class CareerTrainingSession
    {
        public WorldPlayer Player { get; internal set; }
        public CareerTrainingFocus Focus { get; internal set; }
        public string Block { get; internal set; }
        public int Fitness { get; internal set; }
        public int ResultFitness { get; internal set; }
        public bool Eligible => Block == null;
        public bool Resting { get; internal set; }
        public int Points { get; internal set; }
        public int ResultPoints => Result.trainingPoints;
        public bool AttributeGain { get; internal set; }
        public bool OverallGain { get; internal set; }
        internal CareerPlayerDevelopment Result;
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

                records[i] = NewRecord(save, player);
            }

            save.playerDevelopment = records;
            CareerTransferSystem.Invalidate();
        }

        internal static int InitialPotential(WorldPlayer player) =>
            Math.Min(99, player.Overall + 3 + WorldHash.Index(player.Id + "|potential", 9));

        private static CareerPlayerDevelopment NewRecord(CareerSaveData save, WorldPlayer player)
        {
            var graduate = AcademyProspect.FromRegistration(save, CareerTransferSystem.LatestMove(save, player.Id));
            return new CareerPlayerDevelopment
            {
                playerId = player.Id,
                potential = graduate?.Potential ?? InitialPotential(player)
            };
        }

        internal static CareerTrainingSession Preview(CareerSaveData save, WorldPlayer player,
            CareerPlayerDevelopment current, CareerTrainingFocus focus, CareerTrainingLoad load, bool rest = false)
        {
            current ??= NewRecord(save, player);
            // The profile and squad planner can call Preview repeatedly while drawing. Only the copied
            // record should gain points or use this week’s session.
            var record = current.Copy();
            var session = new CareerTrainingSession
            {
                Player = player,
                Focus = focus,
                Points = current.trainingPoints,
                Result = record
            };
            session.Fitness = session.ResultFitness = 100 - CareerFitnessSystem.Fatigue(save, current);
            int cost = CareerFitnessSystem.TrainingCost(load);
            if (cost <= 0)
                session.Block = "Invalid intensity";
            else if (player.Age > 29)
                session.Block = "Age limit";
            else if (record.lastTrainedSeason == save.season && record.lastTrainedMatchweek == save.matchweek)
                session.Block = "Trained this week";
            else if (player.Overall >= record.potential)
                session.Block = "At potential";
            else if (!CanImprove(player, focus))
                session.Block = "Attribute at limit";
            else if (rest)
            {
                session.Resting = true;
                session.Block = "Resting";
            }
            else if (session.Fitness - cost < 100 - CareerFitnessSystem.MaxFatigue)
                session.Block = session.Fitness - CareerFitnessSystem.TrainingCost(CareerTrainingLoad.Light)
                    < 100 - CareerFitnessSystem.MaxFatigue ? "Needs rest" : "Try lighter";
            if (!session.Eligible)
                return session;

            CareerFitnessSystem.AddLoad(save, record, cost);
            session.ResultFitness -= cost;
            // Unspent points belong to the current focus. Changing focus clears them before adding the
            // new session, while earned skill bonuses stay.
            if (record.focus != (int)focus)
                record.trainingPoints = 0;
            record.focus = (int)focus;
            record.trainingPoints += CareerFitnessSystem.TrainingPoints(save, load);
            record.lastTrainedSeason = save.season;
            record.lastTrainedMatchweek = save.matchweek;

            if (record.trainingPoints >= PointsPerAttributeGain)
            {
                // Keep the surplus when upgraded sessions cross the threshold.
                record.trainingPoints -= PointsPerAttributeGain;
                session.AttributeGain = AddAttributeBonus(record, focus);
                // Overall increases every third skill gain across all six attributes. Look at their
                // combined bonuses if a training gain leaves OVR unchanged.
                int gains = record.paceBonus + record.shootingBonus + record.passingBonus
                            + record.defendingBonus + record.physicalBonus + record.dribblingBonus;
                session.OverallGain = gains % 3 == 0 && player.Overall < record.potential;
                if (session.OverallGain)
                    record.overallBonus++;
            }
            return session;
        }

        public static bool TrainPlayer(CareerSaveData save, string playerId, CareerTrainingFocus focus,
            out string message, CareerTrainingLoad load = CareerTrainingLoad.Normal)
        {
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

            EnsureDevelopment(save);
            int index = Array.FindIndex(save.playerDevelopment, item => item.playerId == playerId);
            var session = Preview(save, player, save.playerDevelopment[index], focus, load);
            if (!session.Eligible)
            {
                message = player.Name + "  •  " + session.Block;
                return false;
            }
            save.playerDevelopment[index] = session.Result;
            CareerTransferSystem.Invalidate();
            message = session.AttributeGain
                ? player.Name + " improved their " + FocusName(focus) + (session.OverallGain ? " and overall rating." : ".")
                : player.Name + " completed a " + FocusName(focus) + " training session.";
            return true;
        }

        public static CareerTrainingSession[] TrainingPlan(CareerSaveData save,
            CareerTrainingLoad load = CareerTrainingLoad.Normal, ISet<string> resting = null)
        {
            if (save == null)
                return Array.Empty<CareerTrainingSession>();
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var plan = new CareerTrainingSession[squad.Length];
            for (int i = 0; i < squad.Length; i++)
            {
                var current = Find(save, squad[i].Id) ?? NewRecord(save, squad[i]);
                plan[i] = Preview(save, squad[i], current, (CareerTrainingFocus)current.focus, load,
                    resting?.Contains(squad[i].Id) == true);
            }
            return plan;
        }

        internal static bool TrainSquadAndSave(CareerSaveData save, Func<CareerSaveData, bool> persist,
            out string message, CareerTrainingLoad load = CareerTrainingLoad.Normal, ISet<string> resting = null)
        {
            // Re-evaluate eligibility on confirmation. A cup tie can be in the same matchweek.
            var plan = TrainingPlan(save, load, resting);
            int count = plan.Count(session => session.Eligible);
            if (count == 0)
            {
                message = "No players are available to train this week.";
                return false;
            }

            // The plan covers the entire squad, including players on other pages. Keep the old array
            // until the whole session has been written.
            var before = save.playerDevelopment;
            save.playerDevelopment = plan.Select(session => session.Result).ToArray();
            CareerTransferSystem.Invalidate();
            if (!persist(save))
            {
                save.playerDevelopment = before;
                CareerTransferSystem.Invalidate();
                message = "Training could not be saved. You can retry the session.";
                return false;
            }
            int gains = plan.Count(session => session.AttributeGain);
            int ratings = plan.Count(session => session.OverallGain);
            message = $"{count} trained   •   {gains} attribute gains   •   {ratings} overall gains";
            return true;
        }

        // Training spends a weekly session. Keep the prior progress available
        // until the career save succeeds, including when a session earns a bonus.
        internal static bool TrainAndSave(CareerSaveData save, string playerId, CareerTrainingFocus focus,
            Func<CareerSaveData, bool> persist, out string message, CareerTrainingLoad load = CareerTrainingLoad.Normal)
        {
            var previous = save?.playerDevelopment?.Select(item => item?.Copy()).ToArray();
            if (!TrainPlayer(save, playerId, focus, out message, load))
                return false;
            if (persist(save))
                return true;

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

            // Apply bonuses once to a fresh roster copy. Passing an already developed player through
            // this method again would count the bonuses twice.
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
                    record.fatigue < 0 || record.fatigue > CareerFitnessSystem.MaxFatigue ||
                    record.fitnessSeason < 0 || record.fitnessSeason > save.season ||
                    record.fitnessWeek < 0 || record.fitnessWeek > WorldDatabase.MatchweeksPerSeason ||
                    (record.fitnessSeason == save.season && record.fitnessWeek > save.matchweek) ||
                    (record.fitnessSeason == 0) != (record.fitnessWeek == 0) ||
                    (record.fatigue > 0 && record.fitnessWeek == 0) ||
                    record.lastTrainedSeason < 0 || record.lastTrainedMatchweek < 0 ||
                    record.lastTrainedMatchweek > WorldDatabase.MatchweeksPerSeason)
                    return false;
            }

            return squad.All(player => seen.Contains(player.Id));
        }

        internal static CareerPlayerDevelopment Find(CareerSaveData save, string playerId)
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
                case CareerTrainingFocus.Pace:
                    return player.Pace < 99;
                case CareerTrainingFocus.Shooting:
                    return player.Shooting < 99;
                case CareerTrainingFocus.Passing:
                    return player.Passing < 99;
                case CareerTrainingFocus.Defending:
                    return player.Defending < 99;
                case CareerTrainingFocus.Physical:
                    return player.Physical < 99;
                case CareerTrainingFocus.Dribbling:
                    return player.Dribbling < 99;
                default:
                    return false;
            }
        }

        private static bool AddAttributeBonus(CareerPlayerDevelopment record, CareerTrainingFocus focus)
        {
            switch (focus)
            {
                case CareerTrainingFocus.Pace:
                    record.paceBonus++;
                    break;
                case CareerTrainingFocus.Shooting:
                    record.shootingBonus++;
                    break;
                case CareerTrainingFocus.Passing:
                    record.passingBonus++;
                    break;
                case CareerTrainingFocus.Defending:
                    record.defendingBonus++;
                    break;
                case CareerTrainingFocus.Physical:
                    record.physicalBonus++;
                    break;
                case CareerTrainingFocus.Dribbling:
                    record.dribblingBonus++;
                    break;
                default:
                    return false;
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
