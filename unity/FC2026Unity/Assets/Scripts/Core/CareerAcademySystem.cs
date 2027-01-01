using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    /// <summary>
    /// Each season has four fixed places. A first-team registration creates a
    /// zero-fee move. Later transfers update that same row, so a sale or release
    /// can never put the graduate back into the intake.
    /// </summary>
    public static class CareerAcademySystem
    {
        public const int IntakeSize = 4;

        public static AcademyProspect[] Intake(CareerSaveData save)
        {
            var club = CareerLeagueSystem.GetManagedClub(save);
            if (club == null || save.season < 1)
                return Array.Empty<AcademyProspect>();

            var prospects = new List<AcademyProspect>(IntakeSize);
            for (int slot = 0; slot < IntakeSize; slot++)
            {
                string id = AcademyProspect.IdFor(club, save.season, slot);
                // Selling or releasing a graduate leaves a move on file. Checking only the current squad
                // would put that player back in the intake.
                if (CareerTransferSystem.LatestMove(save, id) == null)
                    prospects.Add(AcademyProspect.Generate(save, club, save.season, slot));
            }
            return prospects.ToArray();
        }

        internal static string PromotionBlock(CareerSaveData save, WorldPlayer player)
        {
            var club = CareerLeagueSystem.GetManagedClub(save);
            if (player == null || club == null)
                return "This player is no longer in your intake.";
            if (CareerTransferSystem.GetSquad(save, save.managedClubId).Length >= CareerTransferSystem.MaxSquadSize)
                return "Squad full. Sell or release a player first.";
            if (CareerTransferSystem.WageBill(save) + CareerTransferSystem.Wage(player) >
                CareerTransferSystem.WageBudget(club))
                return "Free up room in your wage budget first.";
            if (save.playerMoves?.Length >= CareerTransferSystem.MaxStoredMoves)
                return "The player registration limit has been reached.";
            return null;
        }

        public static bool Promote(CareerSaveData save, string playerId, out string message)
        {
            // Rebuild the offer rather than trusting a cached UI selection.
            var prospect = Intake(save).FirstOrDefault(item => item.Player.Id == playerId);
            message = PromotionBlock(save, prospect?.Player);
            if (message != null)
                return false;

            CareerTransferSystem.RegisterSigning(save, prospect.Player, 0);
            CareerTransferSystem.EnsureContracts(save);
            CareerDevelopmentSystem.EnsureDevelopment(save);
            message = prospect.Player.Name + " joined the first team.";
            return true;
        }

        internal static bool PromoteAndSave(CareerSaveData save, string playerId,
            Func<CareerSaveData, bool> persist, out string message)
        {
            // A first registration always appends a new move and contract.
            // Keep the original arrays until the save has been written.
            var moves = save?.playerMoves;
            var contracts = save?.contracts;
            // A failed promotion must restore training progress as well as the squad. Development
            // records can be edited in place, so keep copies of the individual records.
            var development = save?.playerDevelopment?.Select(record => record?.Copy()).ToArray();
            if (!Promote(save, playerId, out message))
                return false;
            if (persist(save))
                return true;

            save.playerMoves = moves;
            save.contracts = contracts;
            save.playerDevelopment = development;
            CareerTransferSystem.Invalidate();
            message = "Promotion could not be saved. Please try again.";
            return false;
        }
    }
}
