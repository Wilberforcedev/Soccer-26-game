using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        public bool IsPenaltyTaker(FootballPlayerController controller) =>
            penaltyPending && penaltyTaker == controller && ball != null && ball.IsOwnedBy(controller);

        public bool IsFreeKickTaker(FootballPlayerController controller) =>
            freeKickPending && freeKickTaker == controller && ball != null && ball.IsOwnedBy(controller);

        public bool ShouldHoldForSetPiece(FootballPlayerController player)
        {
            if (player == null || ball == null)
                return false;

            if (kickoffTaker != null && ball.IsOwnedBy(kickoffTaker))
                return player != kickoffTaker;

            var penaltySetup = penaltyPending && penaltyTaker != null &&
                               ball.IsOwnedBy(penaltyTaker) && player != penaltyTaker;
            var freeKickSetup = freeKickPending && freeKickTaker != null &&
                                ball.IsOwnedBy(freeKickTaker) && player != freeKickTaker;
            var goalKickSetup = goalKickTaker != null && ball.IsOwnedBy(goalKickTaker) &&
                                player.TeamDirection != goalKickTaker.TeamDirection &&
                                IsInsideGoalKickPenaltyArea(player, goalKickTaker.TeamDirection);
            var throwSetup = throwInTaker != null && ball.IsOwnedBy(throwInTaker) &&
                             player.TeamDirection != throwInTaker.TeamDirection &&
                             FlatDistance(player.transform.position, throwInTaker.transform.position) <= 2.5f;
            return penaltySetup || freeKickSetup || goalKickSetup || throwSetup;
        }

        public static bool IsCornerPrep => Instance != null && Instance.cornerPrepActive;
        public bool IsThrowInTaker(FootballPlayerController player) => throwInTaker == player;
        public bool IsIndirectFreeKickTaker(FootballPlayerController player) => indirectFreeKickTaker == player;
        public bool IsDirectFreeKickTaker(FootballPlayerController player) => directFreeKickTaker == player;
        public bool IsGoalKickTaker(FootballPlayerController player) => goalKickTaker == player;
        public bool IsCornerRestartTaker(FootballPlayerController player) => cornerRestartTaker == player;
        public bool IsKickoffTaker(FootballPlayerController player) => kickoffTaker == player;

        public void CompleteKickoff(FootballPlayerController taker)
        {
            if (kickoffTaker == taker)
                kickoffTaker = null;
        }

        public void RegisterKickoffTouch(FootballPlayerController player)
        {
            if (kickoffTaker != null && player != kickoffTaker)
                kickoffTaker = null;
        }

        public void CompleteThrowIn(FootballPlayerController taker)
        {
            if (throwInTaker == taker)
                throwInTaker = null;
        }

        public void CompleteIndirectFreeKick(FootballPlayerController taker)
        {
            if (indirectFreeKickTaker == taker)
                indirectFreeKickTaker = null;
        }

        public void CompletePenalty(FootballPlayerController taker)
        {
            if (penaltyTaker == taker)
            {
                penaltyTaker = null;
                penaltyPending = false;
            }
        }

        public void CompleteDirectFreeKick(FootballPlayerController taker)
        {
            if (directFreeKickTaker == taker)
                directFreeKickTaker = null;
        }

        public void CompleteGoalKick(FootballPlayerController taker)
        {
            if (goalKickTaker == taker)
                goalKickTaker = null;
        }

        public void CompleteCornerRestart(FootballPlayerController taker)
        {
            if (cornerRestartTaker == taker)
                cornerRestartTaker = null;
        }

        public int CornerPrepDirection => cornerPrepDirection;
        public Vector3 CornerPrepSpot => cornerPrepSpot;
        public FootballPlayerController CornerPrepTaker => cornerTaker;
        public bool CornerPlayersPositioning => cornerPrepActive ||
            (cornerTaker != null && ball != null &&
             (ball.IsOwnedBy(cornerTaker) ||
              (Time.time < cornerShapeHoldUntil && ball.LastKicker == cornerTaker.transform)));

        // A match can restart while a player is still waiting to take a set piece.
        // Each new restart must revoke every previous taker's special rules.
        private void ResetForRestart(Vector3 spot)
        {
            live = false;
            resetting = true;
            advantagePending = false;
            offsideCandidates.Clear();
            offsideTeamDirection = offsideExemptionDirection = 0;
            penaltyPending = freeKickPending = cornerPrepActive = false;
            penaltyTaker = freeKickTaker = kickoffTaker = throwInTaker = null;
            indirectFreeKickTaker = directFreeKickTaker = goalKickTaker = null;
            cornerTaker = cornerRestartTaker = null;
            cornerShapeHoldUntil = 0f;
            if (ball == null)
                return;
            ball.ResetBall(spot);
            // Start the next boundary check here so it never traces the jump from the previous exit.
            previousBallPosition = spot;
            hasPreviousBallPosition = true;
        }

        private IEnumerator BeginKickoff(int kickoffTeamDirection, float delay)
        {
            northNet?.Clear();
            southNet?.Clear();
            ResetForRestart(new Vector3(0f, 0.14f, 0f));
            broadcastCamera?.ResetView();

            // Select from the original formation so the previous play cannot affect the choice.
            var bestProgress = float.NegativeInfinity;
            foreach (var entry in playerStarts)
            {
                if (entry.transform == null)
                    continue;
                var player = entry.transform.GetComponent<FootballPlayerController>();
                if (player == null || player.TeamDirection != kickoffTeamDirection || player.IsGoalkeeper)
                    continue;
                var progress = entry.start.z * kickoffTeamDirection;
                if (progress <= bestProgress)
                    continue;
                bestProgress = progress;
                kickoffTaker = player;
            }

            foreach (var entry in playerStarts)
            {
                if (entry.transform == null)
                    continue;
                var player = entry.transform.GetComponent<FootballPlayerController>();
                if (player == null)
                    continue;
                var direction = player.TeamDirection;
                var start = entry.start;
                if (player == kickoffTaker)
                    start = new Vector3(0f, start.y, -direction * 0.9f);
                else
                {
                    var depth = Mathf.Max(4f, -direction * start.z);
                    if (direction != kickoffTeamDirection && start.x * start.x + depth * depth < 9.6f * 9.6f)
                        depth = player.Role == PlayerRole.Forward ? 9.6f : 13f;
                    start.z = -direction * depth;
                }
                player.ClearQueuedActions();
                player.Body.linearVelocity = Vector3.zero;
                player.Body.angularVelocity = Vector3.zero;
                entry.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.forward * direction));
            }

            yield return new WaitForSeconds(delay);
            resetting = false;
            if (ball != null && kickoffTaker != null)
            {
                if (userPlayer != null && userPlayer.TeamId == kickoffTaker.TeamId)
                    SetControlledPlayer(kickoffTaker);
                ball.ForcePossession(kickoffTaker);
            }

            goalBanner = "KICK OFF";
            goalBannerUntil = Time.time + 1.1f;
            live = true;
        }

        // Once a kick leaves the taker, rebounds are live and other players can move again.
        private void ReleaseSetPieceTakers()
        {
            if (penaltyPending && penaltyTaker != null && !ball.IsOwnedBy(penaltyTaker))
            {
                penaltyPending = false;
                penaltyTaker = null;
            }
            if (freeKickPending && freeKickTaker != null && !ball.IsOwnedBy(freeKickTaker))
            {
                freeKickPending = false;
                freeKickTaker = null;
            }
        }

        private IEnumerator RestartPlay(Vector3 spot, int awardedDirection, bool useGoalkeeper, float delay, string label)
        {
            ResetForRestart(spot);
            // These labels drive the restart rules as well as the banner. Keep them in sync with the referee calls.
            if (label == "THROW-IN" || label == "CORNER" || label == "GOAL KICK")
                offsideExemptionDirection = awardedDirection;
            penaltyPending = label == "PENALTY";

            yield return null;

            var taker = SelectRestartTaker(spot, awardedDirection, useGoalkeeper, label);
            if (label == "THROW-IN")
                throwInTaker = taker;
            if (label == "OFFSIDE" || label == "INDIRECT FREE KICK")
                indirectFreeKickTaker = taker;
            if (label == "FREE KICK")
                directFreeKickTaker = taker;
            if (label == "GOAL KICK")
                goalKickTaker = taker;
            if (label == "CORNER")
                cornerRestartTaker = taker;

            if (taker != null && ball != null)
                PositionRestartTaker(spot, awardedDirection, taker, label);

            goalBanner = label;
            goalBannerUntil = Time.time + delay;
            commentary = label switch
            {
                "CORNER" => "A corner kick is awarded. Bodies pile into the box.",
                "GOAL KICK" => "The goalkeeper will restart play from the back.",
                "FREE KICK" => "A free kick is awarded after a foul.",
                "PENALTY" => "A penalty kick is awarded.",
                "THROW-IN" => "A throw-in restarts the game down the touchline.",
                "OFFSIDE" => "An offside offence is given. The other team takes an indirect free kick.",
                "INDIRECT FREE KICK" => "A restart taker touched the ball twice. Indirect free kick.",
                _ => "Play restarts."
            };

            if (label == "CORNER" && taker != null && userPlayer != null && taker.TeamId == userPlayer.TeamId)
            {
                BeginCornerPreparation(spot, awardedDirection, taker);
                // For a user corner, confirming the setup takes the place of the normal restart delay.
                yield return new WaitUntil(() => !cornerPrepActive || matchFinished);
            }
            else
            {
                yield return new WaitForSeconds(delay);
            }

            resetting = false;
            if (!matchFinished)
                live = true;
        }

        private FootballPlayerController SelectRestartTaker(
            Vector3 spot, int awardedDirection, bool useGoalkeeper, string label)
        {
            var userTakesRestart = userPlayer != null &&
                                   userPlayer.TeamDirection == awardedDirection &&
                                   (label == "THROW-IN" || label == "PENALTY" || label == "FREE KICK" ||
                                    label == "OFFSIDE" || label == "INDIRECT FREE KICK");
            if (useGoalkeeper)
                return FindGoalkeeper(awardedDirection);
            if (userTakesRestart)
                return userPlayer;

            var specialist = label == "PENALTY" || label == "FREE KICK"
                ? FindBestFinishingTaker(awardedDirection)
                : null;
            return specialist ?? FootballPlayerController.FindNearestTo(spot, awardedDirection, true);
        }

        private static void StopPlayerMotion(FootballPlayerController player)
        {
            if (player.Body == null)
                return;

            player.Body.linearVelocity = Vector3.zero;
            player.Body.angularVelocity = Vector3.zero;
        }

        private void PositionRestartTaker(
            Vector3 spot, int awardedDirection, FootballPlayerController taker, string label)
        {
            var standPosition = label == "THROW-IN"
                ? new Vector3(
                    Mathf.Sign(spot.x) * PitchWidth * 0.5f,
                    taker.transform.position.y,
                    spot.z)
                : spot - new Vector3(0f, 0f, awardedDirection * 0.8f);
            standPosition.y = taker.transform.position.y;
            taker.transform.position = standPosition;
            var facing = label == "THROW-IN"
                ? new Vector3(-Mathf.Sign(spot.x), 0f, 0f)
                : new Vector3(0f, 0f, awardedDirection);
            taker.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            StopPlayerMotion(taker);

            if (label == "GOAL KICK")
                StageGoalKickOpponents(awardedDirection);
            if (label == "THROW-IN")
                PrepareThrowIn(spot, awardedDirection, taker);

            ball.ForcePossession(taker);
            if (label == "FREE KICK")
                PrepareFreeKickWall(spot, awardedDirection, taker);
            if (label == "PENALTY")
                PreparePenalty(spot, awardedDirection, taker);
        }

        private void PreparePenalty(Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            penaltyTaker = taker;
            var goalkeeper = FindGoalkeeper(-awardedDirection);
            if (goalkeeper != null)
            {
                goalkeeper.transform.position = new Vector3(
                    0f, goalkeeper.transform.position.y, awardedDirection * (PitchLength * 0.5f - 0.1f));
                goalkeeper.transform.rotation = Quaternion.LookRotation(
                    new Vector3(0f, 0f, -awardedDirection), Vector3.up);
                StopPlayerMotion(goalkeeper);
            }

            // Keep every other player behind the mark and outside the box until the kick.
            var stagedPlayerIndex = 0;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player == taker || player == goalkeeper)
                    continue;

                var row = stagedPlayerIndex / 10;
                var column = stagedPlayerIndex % 10;
                var x = (column - 4.5f) * 5.2f;
                var behindSpot = 10.5f + row * 3.5f;
                player.transform.position = new Vector3(
                    x, player.transform.position.y, spot.z - awardedDirection * behindSpot);
                player.transform.rotation = Quaternion.LookRotation(
                    new Vector3(0f, 0f, awardedDirection), Vector3.up);
                StopPlayerMotion(player);
                stagedPlayerIndex++;
            }
        }

        private static FootballPlayerController FindBestFinishingTaker(int teamDirection)
        {
            FootballPlayerController best = null;
            var bestRating = float.MinValue;
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller == null || controller.IsGoalkeeper || controller.TeamDirection != teamDirection)
                    continue;

                var rating = controller.ShootingStat * 0.9f + controller.Stamina01 * 0.1f;
                if (rating > bestRating)
                {
                    best = controller;
                    bestRating = rating;
                }
            }

            return best;
        }

        private static FootballPlayerController FindGoalkeeper(int teamDirection)
        {
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller != null && controller.IsGoalkeeper && controller.TeamDirection == teamDirection)
                    return controller;
            }
            return null;
        }

        private static bool IsInsideGoalKickPenaltyArea(
            FootballPlayerController player, int goalKickTeamDirection)
        {
            if (player == null)
                return false;

            var position = player.transform.position;
            var distanceFromGoal = position.z * -goalKickTeamDirection;
            return Mathf.Abs(position.x) <= 20.2f &&
                   distanceFromGoal >= PitchLength * 0.5f - 16.5f &&
                   distanceFromGoal <= PitchLength * 0.5f;
        }

        private void StageGoalKickOpponents(int awardedDirection)
        {
            var outsidePenaltyAreaZ = -awardedDirection * (PitchLength * 0.5f - 16.5f - 0.65f);
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamDirection == awardedDirection ||
                    !IsInsideGoalKickPenaltyArea(player, awardedDirection))
                    continue;

                var position = player.transform.position;
                position.z = outsidePenaltyAreaZ;
                player.transform.position = position;
                StopPlayerMotion(player);
            }
        }

        private void PrepareThrowIn(
            Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            var side = Mathf.Sign(spot.x);
            if (side == 0f)
                side = 1f;

            var throwPoint = new Vector3(side * PitchWidth * 0.5f, 0f, spot.z);
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player == taker || player.TeamDirection == awardedDirection)
                    continue;

                var offset = player.transform.position - throwPoint;
                offset.y = 0f;
                if (offset.sqrMagnitude >= 2f * 2f)
                    continue;

                var direction = offset.sqrMagnitude < 0.01f
                    ? new Vector3(-side, 0f, 0f)
                    : offset.normalized;
                if (direction.x * side > 0f)
                    direction.x *= -1f;

                var position = throwPoint + direction * 2.15f;
                position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 0.05f, PitchWidth * 0.5f - 0.05f);
                position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 0.05f, PitchLength * 0.5f - 0.05f);
                // Near a corner, clamping to the pitch can put the marker back inside the two-metre exclusion zone.
                var distance = Vector2.Distance(
                    new Vector2(position.x, position.z), new Vector2(throwPoint.x, throwPoint.z));
                if (distance < 2.01f)
                {
                    position = throwPoint + new Vector3(-side * 2.15f, 0f, 0f);
                    position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 0.05f,
                        PitchLength * 0.5f - 0.05f);
                }

                position.y = player.transform.position.y;
                player.transform.position = position;
                StopPlayerMotion(player);
            }
        }

        private static Vector3 ClampFreeKickPosition(Vector3 position)
        {
            position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f);
            position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f);
            return position;
        }

        private void PrepareFreeKickWall(Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            if (taker == null)
                return;

            freeKickPending = true;
            freeKickTaker = taker;

            var goal = new Vector3(0f, 0f, awardedDirection * PitchLength * 0.5f);
            var towardGoal = goal - new Vector3(spot.x, 0f, spot.z);
            towardGoal.y = 0f;
            if (towardGoal.sqrMagnitude < 0.01f)
                towardGoal = new Vector3(0f, 0f, awardedDirection);
            towardGoal.Normalize();

            var distanceToGoal = Vector3.Distance(new Vector3(spot.x, 0f, spot.z), goal);
            var setWall = spot.z * awardedDirection >= 0f && distanceToGoal <= 32f;
            var wallPlayers = new HashSet<FootballPlayerController>();
            if (setWall)
            {
                var wallCount = distanceToGoal < 18f ? 5 : distanceToGoal < 25f ? 4 : 3;
                var wallCenter = new Vector3(spot.x, 0f, spot.z) + towardGoal * 9.5f;
                var wallSide = new Vector3(-towardGoal.z, 0f, towardGoal.x);
                var candidates = FootballPlayerController.All
                    .Where(player => player != null && player != taker &&
                                     player.TeamDirection != awardedDirection && !player.IsGoalkeeper)
                    .OrderBy(player => FlatDistance(player.transform.position, wallCenter))
                    .Take(wallCount)
                    .ToList();

                for (var i = 0; i < candidates.Count; i++)
                {
                    var player = candidates[i];
                    wallPlayers.Add(player);
                    var lateralOffset = (i - (candidates.Count - 1) * 0.5f) * 0.95f;
                    var position = wallCenter + wallSide * lateralOffset;
                    position = ClampFreeKickPosition(position);
                    var wallDistance = Vector2.Distance(
                        new Vector2(position.x, position.z), new Vector2(spot.x, spot.z));
                    if (wallDistance < 9.5f)
                    {
                        position += towardGoal * (9.7f - wallDistance);
                        position = ClampFreeKickPosition(position);
                    }
                    position.y = player.transform.position.y;
                    player.transform.position = position;
                    player.transform.rotation = Quaternion.LookRotation(-towardGoal, Vector3.up);
                    StopPlayerMotion(player);
                }
            }

            // Move any nearby player outside the free-kick radius while preserving their side of the play.
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player == taker || player.TeamDirection == awardedDirection ||
                    wallPlayers.Contains(player))
                    continue;

                var offset = player.transform.position - spot;
                offset.y = 0f;
                if (offset.sqrMagnitude >= 9.5f * 9.5f)
                    continue;

                if (offset.sqrMagnitude < 0.01f)
                    offset = -towardGoal;
                var position = spot + offset.normalized * 9.6f;
                position = ClampFreeKickPosition(position);
                var stagedDistance = Vector2.Distance(
                    new Vector2(position.x, position.z), new Vector2(spot.x, spot.z));
                if (stagedDistance < 9.5f)
                {
                    var safeDirection = new Vector3(-Mathf.Sign(spot.x), 0f, -Mathf.Sign(spot.z));
                    if (safeDirection.sqrMagnitude < 0.01f)
                        safeDirection = -towardGoal;
                    position = spot + safeDirection.normalized * 9.6f;
                    position = ClampFreeKickPosition(position);
                }
                position.y = player.transform.position.y;
                player.transform.position = position;
                StopPlayerMotion(player);
            }
        }

        private void BeginCornerPreparation(Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            cornerPrepActive = true;
            cornerPrepDirection = awardedDirection;
            cornerPrepSpot = spot;
            cornerTaker = taker;
            goalBanner = "CORNER SETUP";
            goalBannerUntil = float.PositiveInfinity;
            commentary = "Move into space before delivering the corner.";

            var runnerTarget = new Vector3(0f, 0f, awardedDirection * 39f);
            FootballPlayerController runner = null;
            var bestDistance = float.MaxValue;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == taker || candidate.IsGoalkeeper ||
                    candidate.TeamDirection != awardedDirection)
                    continue;

                var position = candidate.transform.position;
                var distance = Vector2.Distance(
                    new Vector2(position.x, position.z), new Vector2(runnerTarget.x, runnerTarget.z));
                if (candidate.Role == PlayerRole.Forward)
                    distance -= 3f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    runner = candidate;
                }
            }

            if (runner != null)
                SetControlledPlayer(runner);
        }

        private void ConfirmCornerPreparation()
        {
            if (!cornerPrepActive)
                return;

            cornerPrepActive = false;
            // Update replaces this sentinel with a deadline once it sees the taker as the last kicker.
            cornerShapeHoldUntil = float.PositiveInfinity;
            if (cornerTaker != null)
                SetControlledPlayer(cornerTaker);
            goalBanner = "CORNER";
            goalBannerUntil = Time.time + 1.15f;
            commentary = "Corner set. Deliver into the box or play short.";
        }
    }
}
