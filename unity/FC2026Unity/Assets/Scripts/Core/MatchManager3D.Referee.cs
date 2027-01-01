using System.Collections;
using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        private void CheckPitchExit(bool atWhistle)
        {
            // The rendered transform can trail the last physics step due to interpolation.
            var position = ball.Body.position;
            var previousPosition = hasPreviousBallPosition ? previousBallPosition : position;
            previousBallPosition = position;
            hasPreviousBallPosition = true;
            if (Mathf.Abs(position.x) > PitchWidth * 0.5f + ball.WorldRadius ||
                Mathf.Abs(position.z) > PitchLength * 0.5f + ball.WorldRadius || position.y < -2f)
            {
                HandleOutOfPlay(position, previousPosition, atWhistle);
            }
        }

        private void HandleOutOfPlay(Vector3 position, Vector3 previousPosition, bool atWhistle)
        {
            if (resetting)
                return;

            var lastDirection = LastTouchDirection();
            var exit = PitchBoundary.Classify(previousPosition.x, previousPosition.y, previousPosition.z,
                position.x, position.y, position.z, ball.WorldRadius, out var crossing);
            // At the whistle only a goal needs a ruling before the half can end.
            if (atWhistle && exit != PitchExit.Goal)
                return;
            if (exit == PitchExit.Touchline)
            {
                var awarded = lastDirection == 0 ? 1 : -lastDirection;
                var crossingZ = crossing;
                var spot = new Vector3(
                    Mathf.Sign(position.x) * (PitchWidth * 0.5f - 0.5f),
                    0.14f,
                    Mathf.Clamp(crossingZ, -PitchLength * 0.5f + 0.5f, PitchLength * 0.5f - 0.5f));
                StartCoroutine(RestartPlay(spot, awarded, false, 1.05f, "THROW-IN"));
                return;
            }

            if (exit == PitchExit.Goal)
            {
                ResolveGoal(position.z < 0f, atWhistle);
                return;
            }

            if (exit == PitchExit.GoalLine)
            {
                var crossingX = crossing;
                var side = Mathf.Sign(position.z) >= 0f ? 1 : -1;
                var defendingDirection = -side;
                if (lastDirection == defendingDirection)
                {
                    var awarded = -defendingDirection;
                    var cornerX = Mathf.Sign(crossingX == 0f ? position.x : crossingX) *
                                  (PitchWidth * 0.5f - 0.5f);
                    var spot = new Vector3(cornerX, 0.14f, side * (PitchLength * 0.5f - 0.5f));
                    StartCoroutine(RestartPlay(spot, awarded, false, 1.3f, "CORNER"));
                }
                else
                {
                    var spot = new Vector3(0f, 0.14f, side * (PitchLength * 0.5f - 5.5f));
                    StartCoroutine(RestartPlay(spot, defendingDirection, true, 1.1f, "GOAL KICK"));
                }
                return;
            }

            if (position.y < -2f)
                StartCoroutine(RestartPlay(new Vector3(0f, 0.14f, 0f), 1, false, 0.8f, "RESTART"));
        }

        private void ResolveGoal(bool homeGoal, bool atWhistle)
        {
            var scorer = ball.LastKicker;
            var scorerController = scorer != null ? scorer.GetComponent<FootballPlayerController>() : null;
            var scoringDirection = homeGoal ? -1 : 1;
            var isGoalKick = ball.IsDirectGoalKickDelivery;
            if ((isGoalKick || ball.IsDirectCornerDelivery) && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                if (!atWhistle)
                    HandleGoalKickOrCornerOwnGoal(homeGoal, scorerController, isGoalKick);
                return;
            }

            if (ball.IsDirectKickoffDelivery && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                if (!atWhistle)
                    HandleKickoffOwnGoal(homeGoal, scorerController);
                return;
            }

            if (ball.IsDirectFreeKickDelivery && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                if (!atWhistle)
                    HandleDirectFreeKickOwnGoal(homeGoal, scorerController);
                return;
            }

            var isThrowIn = ball.IsDirectThrowInDelivery;
            if ((isThrowIn || ball.IsIndirectFreeKickDelivery) && scorerController != null)
            {
                if (!atWhistle)
                    HandleDirectRestartGoal(homeGoal, scorerController, isThrowIn);
                return;
            }
            RegisterGoal(homeGoal);
        }

        private int LastTouchDirection()
        {
            if (ball == null)
                return 0;
            if (ball.Owner != null)
                return ball.Owner.TeamDirection;

            var lastKicker = ball.LastKicker;
            var controller = lastKicker != null ? lastKicker.GetComponent<FootballPlayerController>() : null;
            return controller != null ? controller.TeamDirection : 0;
        }

        public bool HasOffsideRestartExemption(FootballPlayerController player) =>
            player != null && offsideExemptionDirection == player.TeamDirection;

        public void RegisterPassForOffside(FootballPlayerController passer)
        {
            offsideCandidates.Clear();
            offsideTeamDirection = 0;
            if (passer == null)
                return;

            // The exemption covers the restart delivery alone. The next pass takes a normal offside snapshot.
            if (offsideExemptionDirection == passer.TeamDirection)
            {
                offsideExemptionDirection = 0;
                return;
            }

            var attackDirection = passer.TeamDirection;
            var lastDefender = float.NegativeInfinity;
            var secondLastDefender = float.NegativeInfinity;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate.TeamDirection == attackDirection)
                    continue;

                var goalSidePosition = candidate.transform.position.z * attackDirection;
                if (goalSidePosition > lastDefender)
                {
                    secondLastDefender = lastDefender;
                    lastDefender = goalSidePosition;
                }
                else if (goalSidePosition > secondLastDefender)
                {
                    secondLastDefender = goalSidePosition;
                }
            }

            if (secondLastDefender == float.NegativeInfinity)
                return;

            var ballPosition = ball != null ? ball.Position : passer.transform.position;
            var offsideLine = Mathf.Max(ballPosition.z * attackDirection, secondLastDefender);
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == passer || candidate.TeamDirection != attackDirection)
                    continue;

                var goalSidePosition = candidate.transform.position.z * attackDirection;
                if (goalSidePosition > 0f && goalSidePosition > offsideLine)
                    offsideCandidates.Add(candidate);
            }

            if (offsideCandidates.Count > 0)
                offsideTeamDirection = attackDirection;
        }

        // Read the snapshot from the last kick without awarding a free kick.
        public bool IsPendingOffside(FootballPlayerController player) =>
            player != null && player.TeamDirection == offsideTeamDirection &&
            offsideCandidates.Contains(player);

        public bool CheckOffsideContact(FootballPlayerController player, bool playerHasControl = false)
        {
            if (player == null || !live || resetting)
                return false;

            var isOffside = IsPendingOffside(player);
            // An incidental deflection leaves flagged runners in the snapshot until someone gains control.
            if (isOffside || playerHasControl)
            {
                offsideCandidates.Clear();
                offsideTeamDirection = 0;
            }
            offsideExemptionDirection = 0;

            if (!isOffside)
                return false;

            var spot = new Vector3(
                Mathf.Clamp(player.transform.position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f),
                0.14f,
                Mathf.Clamp(player.transform.position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f));
            commentary = "Offside. The defending team will restart play.";
            StartCoroutine(RestartPlay(spot, -player.TeamDirection, false, 0.9f, "OFFSIDE"));
            return true;
        }

        public bool AwardFoul(int fouledTeamDirection, Vector3 foulPosition)
        {
            if (!live || resetting || matchFinished || advantagePending)
                return false;

            var awardedDirection = fouledTeamDirection >= 0 ? 1 : -1;
            var spot = new Vector3(
                Mathf.Clamp(foulPosition.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f),
                0.14f,
                Mathf.Clamp(foulPosition.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f));
            var attackingProgress = spot.z * awardedDirection;
            var inPenaltyArea = Mathf.Abs(spot.x) <= 20.16f && attackingProgress >= 36f;
            var label = inPenaltyArea ? "PENALTY" : "FREE KICK";

            if (inPenaltyArea)
                spot = new Vector3(0f, 0.14f, awardedDirection * 41.5f);

            advantagePending = true;
            commentary = "Advantage. Play on.";
            StartCoroutine(ResolveFoulAdvantage(spot, awardedDirection, label));
            return true;
        }

        private IEnumerator ResolveFoulAdvantage(Vector3 spot, int awardedDirection, string label)
        {
            var advantageEnd = Time.time + 1.25f;
            while (Time.time < advantageEnd)
            {
                if (paused)
                {
                    yield return null;
                    continue;
                }

                if (matchFinished || resetting || !live)
                {
                    advantagePending = false;
                    yield break;
                }

                var currentOwner = ball != null ? ball.Owner : null;
                var currentLastKicker = ball != null && ball.LastKicker != null
                    ? ball.LastKicker.GetComponent<FootballPlayerController>()
                    : null;
                var opponentHasBall = currentOwner != null &&
                                      currentOwner.TeamDirection != awardedDirection;
                // During a pass there is no owner. Use the last touch to distinguish a pass in flight from a turnover.
                var opponentLastTouchedLooseBall = currentOwner == null &&
                    currentLastKicker != null && currentLastKicker.TeamDirection != awardedDirection;
                if (opponentHasBall || opponentLastTouchedLooseBall)
                    break;

                yield return null;
            }

            if (!advantagePending)
                yield break;

            advantagePending = false;
            if (matchFinished || resetting || !live)
                yield break;

            var owner = ball != null ? ball.Owner : null;
            var lastKicker = ball != null && ball.LastKicker != null
                ? ball.LastKicker.GetComponent<FootballPlayerController>()
                : null;
            var advantageRetained = owner != null && owner.TeamDirection == awardedDirection ||
                                    owner == null && lastKicker != null &&
                                    lastKicker.TeamDirection == awardedDirection;

            if (advantageRetained)
            {
                commentary = "Advantage played. Play continues.";
                yield break;
            }

            commentary = "The referee brings play back for a foul.";
            StartCoroutine(RestartPlay(spot, awardedDirection, false, 0.8f, label));
        }

        public bool HandleRestartDoubleTouch(FootballPlayerController taker)
        {
            if (taker == null || resetting || matchFinished || !live)
                return false;

            var spot = ball != null ? ball.Position : taker.transform.position;
            spot.y = 0.14f;
            StartCoroutine(RestartPlay(spot, -taker.TeamDirection, false, 0.9f, "INDIRECT FREE KICK"));
            return true;
        }

        public bool HandleGoalKickOrCornerOwnGoal(
            bool homeGoal, FootballPlayerController kicker, bool isGoalKick) =>
            HandleDirectRestartOwnGoal(homeGoal, kicker, isGoalKick ? "goal kick" : "corner kick");

        public bool HandleDirectFreeKickOwnGoal(bool homeGoal, FootballPlayerController kicker) =>
            HandleDirectRestartOwnGoal(homeGoal, kicker, "direct free kick");

        public bool HandleKickoffOwnGoal(bool homeGoal, FootballPlayerController kicker) =>
            HandleDirectRestartOwnGoal(homeGoal, kicker, "kickoff");

        private bool HandleDirectRestartOwnGoal(
            bool homeGoal, FootballPlayerController kicker, string restartName)
        {
            if (kicker == null || resetting || matchFinished || !live)
                return false;

            var goalDirection = homeGoal ? -1 : 1;
            var awardedDirection = -kicker.TeamDirection;
            AwardCornerForOwnGoal(goalDirection, awardedDirection, restartName);
            return true;
        }

        public bool HandleDirectRestartGoal(bool homeGoal, FootballPlayerController kicker, bool isThrowIn)
        {
            if (kicker == null || resetting || matchFinished || !live)
                return false;

            var goalDirection = homeGoal ? -1 : 1;
            var awardedDirection = -kicker.TeamDirection;
            var restartName = isThrowIn ? "throw-in" : "indirect free kick";
            if (kicker.TeamDirection == goalDirection)
            {
                // Neither restart can score directly into the opponents' goal.
                var spot = new Vector3(0f, 0.14f, goalDirection * (PitchLength * 0.5f - 5.5f));
                commentary = $"A {restartName} went straight into the goal. Goal kick.";
                StartCoroutine(RestartPlay(spot, awardedDirection, true, 1.1f, "GOAL KICK"));
            }
            else
            {
                AwardCornerForOwnGoal(goalDirection, awardedDirection, restartName);
            }

            return true;
        }

        // A restart sent directly into the kicker's own net gives the other team a corner.
        private void AwardCornerForOwnGoal(int goalDirection, int awardedDirection, string restartName)
        {
            var side = Mathf.Sign(ball != null ? ball.Position.x : 0f);
            if (side == 0f)
                side = 1f;
            var spot = new Vector3(
                side * (PitchWidth * 0.5f - 0.5f),
                0.14f,
                goalDirection * (PitchLength * 0.5f - 0.5f));
            commentary = $"A {restartName} went straight into the kicker's own goal. Corner.";
            StartCoroutine(RestartPlay(spot, awardedDirection, false, 1.3f, "CORNER"));
        }

        private static GoalPlayer Snapshot(FootballPlayerController player) =>
            player == null ? default : new GoalPlayer(player.TeamId, player.ShirtNumber,
                player.gameObject.name, player.FaceVariant, player.SkinTone);

        public void RegisterGoal(bool homeGoal)
        {
            if (resetting || matchFinished || !live)
                return;

            offsideCandidates.Clear();
            offsideTeamDirection = 0;
            offsideExemptionDirection = 0;
            // Here homeGoal identifies the south net. The half determines which team scored there.
            var scoringTeamId = MatchGoalLog.ScoringTeam(homeGoal, half);
            var credit = ball != null ? ball.GoalCredit(scoringTeamId) : default;
            var goal = goalLog.Record(scoringTeamId, half, CurrentMinute(),
                Snapshot(credit.scorer), Snapshot(credit.assist), credit.detail);

            if (crowdMaterial != null && crowdMaterial.HasProperty("_Goal"))
                crowdMaterial.SetVector("_Goal", new Vector4(scoringTeamId, Time.timeSinceLevelLoad, 0f, 0f));
            var scoringName = scoringTeamId == 1 ? homeTeamName : awayTeamName;
            commentary = goal.OwnGoal ? $"Own goal by {goal.Scorer.Name}. {scoringName} score!"
                : goal.Scorer.Known ? $"{goal.Scorer.Name} scores for {scoringName}!"
                : $"Goal for {scoringName}!";
            nextCommentaryAt = matchElapsed + 14f;
            var duration = 1.8f;
            var scorer = !goal.OwnGoal && credit.scorer != null
                ? credit.scorer.GetComponent<FootballMotionAnimator>() : null;
            if (scorer != null)
            {
                duration = FootballMotionAnimator.CelebrationDuration;
                scorer.TriggerCelebration();
                broadcastCamera?.FocusCelebration(scorer.transform, duration);
            }
            goalBannerUntil = 0f;
            goalCardUntil = Time.time + duration;
            StartCoroutine(ResetAfterGoal(homeGoal, duration));
        }

        private IEnumerator ResetAfterGoal(bool homeGoal, float duration)
        {
            resetting = true;
            live = false;
            if (ball != null)
                (homeGoal ? southNet : northNet).Catch(ball);

            yield return new WaitForSeconds(duration);
            if (halfElapsed >= HalfDurationSeconds)
            {
                resetting = false;
                EndHalf();
                yield break;
            }
            yield return StartCoroutine(BeginKickoff(homeGoal ? 1 : -1, 0.9f));
            resetting = false;
        }
    }
}
