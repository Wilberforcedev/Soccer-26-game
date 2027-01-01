using System;

namespace FC2026.Core
{
    public enum CareerTrainingLoad { Light, Normal, Intense }

    // Fitness is the stamina ceiling available at kick-off and during recovery.
    // The matchweek stamp avoids a second recovery on cup days or after a reload.
    public static class CareerFitnessSystem
    {
        public const int MaxFatigue = 30;
        public const int WeeklyRecovery = 12;
        public const int StarterCost = 5;

        public static int TrainingCost(CareerTrainingLoad load) => load switch
        {
            CareerTrainingLoad.Light => 3,
            CareerTrainingLoad.Normal => 8,
            CareerTrainingLoad.Intense => 15,
            _ => 0
        };

        public static int TrainingPoints(CareerSaveData save, CareerTrainingLoad load)
        {
            int normal = CareerFacilitySystem.TrainingPoints(save);
            return load switch
            {
                CareerTrainingLoad.Light => normal - 10,
                CareerTrainingLoad.Normal => normal,
                CareerTrainingLoad.Intense => normal + 10,
                _ => 0
            };
        }

        public static int StaminaPercent(CareerSaveData save, string playerId) =>
            100 - Fatigue(save, CareerDevelopmentSystem.Find(save, playerId));

        internal static int Fatigue(CareerSaveData save, CareerPlayerDevelopment record)
        {
            if (record == null || save == null || record.fitnessSeason != save.season ||
                record.fitnessWeek < 1 || record.fitnessWeek > save.matchweek)
                return 0;
            // The stored fatigue is a snapshot from the last load. Inspect the week difference before
            // diagnosing missing recovery after a league game and a cup tie.
            int weeks = save.matchweek - record.fitnessWeek;
            return Math.Clamp(record.fatigue - weeks * WeeklyRecovery, 0, MaxFatigue);
        }

        internal static void AddLoad(CareerSaveData save, CareerPlayerDevelopment record, int cost)
        {
            // Settle recovery against the previous stamp first. Moving the stamp earlier would erase
            // any rest since the last session.
            record.fatigue = Math.Min(MaxFatigue, Fatigue(save, record) + cost);
            record.fitnessSeason = save.season;
            record.fitnessWeek = save.matchweek;
        }

        internal static void CompleteFixture(CareerSaveData save)
        {
            // Use the same selection as the match. Read the nomination before
            // it is cleared and only after the fixture result is accepted.
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            if (save.playerDevelopment?.Length != squad.Length)
                CareerDevelopmentSystem.EnsureDevelopment(save);
            foreach (var player in CareerLineup.Select(squad, save.formationId, save.nextStarterId))
            {
                if (player == null)
                    continue;
                var record = CareerDevelopmentSystem.Find(save, player.Id);
                if (record != null)
                    AddLoad(save, record, StarterCost);
            }
        }
    }
}
