using System;

namespace FC2026.Core
{
    public enum ClubFacility
    {
        TrainingGround,
        YouthAcademy
    }

    /// <summary>
    /// Training uses the current level. Each academy purchase records the first
    /// intake it benefits so regenerating a former player always uses the same level.
    /// </summary>
    public static class CareerFacilitySystem
    {
        public const int MaxLevel = 3;
        public const int PointsPerLevel = 5;

        public static int Level(CareerSaveData save, ClubFacility facility)
        {
            if (save == null)
                return 0;
            return facility switch
            {
                ClubFacility.TrainingGround => Math.Clamp(save.trainingGroundLevel, 0, MaxLevel),
                ClubFacility.YouthAcademy => Math.Min(save.academyUpgradeSeasons?.Length ?? 0, MaxLevel),
                _ => 0
            };
        }

        public static int NextCost(ClubFacility facility, int level)
        {
            if (level < 0 || level >= MaxLevel)
                return 0;
            int firstCost = facility switch
            {
                ClubFacility.TrainingGround => 1_500_000,
                ClubFacility.YouthAcademy => 2_000_000,
                _ => 0
            };
            return firstCost * (1 << level);
        }

        public static int TrainingPoints(CareerSaveData save) =>
            CareerDevelopmentSystem.TrainingPointsPerSession + Level(save, ClubFacility.TrainingGround) * PointsPerLevel;

        public static int AcademyLevelFor(CareerSaveData save, int season)
        {
            int level = 0;
            int purchased = Level(save, ClubFacility.YouthAcademy);
            while (level < purchased && save.academyUpgradeSeasons[level] <= season)
                level++;
            return level;
        }

        internal static bool DataIsValid(CareerSaveData save)
        {
            if (save == null || save.season < 1 || save.trainingGroundLevel < 0 ||
                save.trainingGroundLevel > MaxLevel || save.academyUpgradeSeasons == null ||
                save.academyUpgradeSeasons.Length > MaxLevel)
                return false;

            // Multiple upgrades can be bought for one intake. A future intake
            // beyond the next season cannot have been funded yet.
            int earliest = 2;
            foreach (int activation in save.academyUpgradeSeasons)
            {
                if (activation < earliest || activation > (long)save.season + 1)
                    return false;
                earliest = activation;
            }
            return true;
        }

        public static bool Upgrade(CareerSaveData save, ClubFacility facility, int expectedLevel, out string message)
        {
            if (!DataIsValid(save) || CareerLeagueSystem.GetManagedClub(save) == null ||
                (facility != ClubFacility.TrainingGround && facility != ClubFacility.YouthAcademy))
            {
                message = "Choose a valid club facility.";
                return false;
            }

            int level = Level(save, facility);
            // A confirmation carries the level shown when the price was quoted. Reject a stale quote
            // before recalculating the fee or touching the budget.
            if (level != expectedLevel)
            {
                message = "The level has changed. Review the new price.";
                return false;
            }
            if (level >= MaxLevel)
            {
                message = "This facility is fully upgraded.";
                return false;
            }
            int cost = NextCost(facility, level);
            if (save.transferBudget < cost)
            {
                message = $"You need {cost - save.transferBudget:N0} more in your transfer budget.";
                return false;
            }

            if (facility == ClubFacility.TrainingGround)
            {
                save.trainingGroundLevel++;
                message = $"Training now earns {TrainingPoints(save)} points per session.";
            }
            else
            {
                if (save.season == int.MaxValue)
                {
                    message = "No later intake is available.";
                    return false;
                }
                var seasons = new int[level + 1];
                Array.Copy(save.academyUpgradeSeasons, seasons, level);
                seasons[level] = save.season + 1;
                // The activation season controls which intake gets the bonus. Keep earlier entries so
                // past graduates can still be reconstructed.
                save.academyUpgradeSeasons = seasons;
                message = $"Academy level {level + 1} starts with the season {save.season + 1} intake.";
            }
            save.transferBudget -= cost;
            return true;
        }

        internal static bool UpgradeAndSave(CareerSaveData save, ClubFacility facility, int expectedLevel,
            Func<CareerSaveData, bool> persist, out string message)
        {
            int budget = save?.transferBudget ?? 0;
            int training = save?.trainingGroundLevel ?? 0;
            var intakes = save?.academyUpgradeSeasons;
            if (!Upgrade(save, facility, expectedLevel, out message))
                return false;
            if (persist(save))
                return true;

            save.transferBudget = budget;
            save.trainingGroundLevel = training;
            save.academyUpgradeSeasons = intakes;
            message = "Upgrade could not be saved. Your budget is unchanged.";
            return false;
        }
    }
}
