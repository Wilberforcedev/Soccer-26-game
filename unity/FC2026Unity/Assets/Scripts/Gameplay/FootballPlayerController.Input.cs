using FC2026.Core;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class FootballPlayerController
    {
        private void ResetMobileInput()
        {
            mobileMove = Vector2.zero;
            mobileSprint = false;
            mobilePassHeld = false;
            mobileDinkHeld = false;
            mobileCrossHeld = false;
            mobileJockeyHeld = false;
            mobileSecondManPressHeld = false;
            mobileShieldHeld = false;
            mobileShotHeld = false;
            mobileCornerShieldHeld = false;
            mobileCornerAvoidanceHeld = false;
        }

        private void UpdatePassCharges()
        {
            var passHeld = mobilePassHeld || Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.JoystickButton2);
            if (passHeld)
            {
                passHoldTime = Mathf.Min(LobThreshold, passHoldTime + Time.deltaTime);
            }
            else if (passInputHeld)
            {
                // Only the release chooses pass or lob. Read the meter before clearing the hold time.
                if (LobReady)
                    QueueLoftedPass();
                else
                    QueuePass();
                passHoldTime = 0f;
            }
            passInputHeld = passHeld;

            var dinkHeld = mobileDinkHeld || Input.GetKey(KeyCode.T);
            if (dinkHeld)
            {
                dinkHoldTime = Mathf.Min(0.65f, dinkHoldTime + Time.deltaTime);
            }
            else if (dinkInputHeld)
            {
                queuedDinkPower01 = DinkHold01;
                QueueDinkedPass();
                dinkHoldTime = 0f;
            }
            dinkInputHeld = dinkHeld;

            var crossHeld = mobileCrossHeld || Input.GetKey(KeyCode.F);
            if (crossHeld)
            {
                crossHoldTime = Mathf.Min(CrossChargeDuration, crossHoldTime + Time.deltaTime);
            }
            else if (crossInputHeld)
            {
                queuedCrossPower01 = CrossHold01;
                QueueCross();
                crossHoldTime = 0f;
            }
            crossInputHeld = crossHeld;

            if (passFollowArmed && !HasBall && !passInputHeld)
                passFollowArmed = false;
        }

        private void UpdateShotCharge()
        {
            var shotHeld = mobileShotHeld || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0);
            if (shotHeld)
            {
                shotChargeTime = Mathf.Min(ShotChargeDuration, shotChargeTime + Time.deltaTime);
            }
            else if (shotChargeInputHeld)
            {
                QueueFinish(OneTouchAction.Shoot, ShotCharge01);
                shotChargeTime = 0f;
            }
            shotChargeInputHeld = shotHeld;
        }

        private void ReadActionButtons()
        {
            if (Input.GetKeyDown(KeyCode.R))
                QueueLoftedPass();
            if (Input.GetKeyDown(KeyCode.Q))
            {
                if (Input.GetKey(KeyCode.T) || mobileDinkHeld || dinkInputHeld)
                    dinkedThroughPassQueued = true;
                else
                    QueueThroughBall();
            }
            if (Input.GetKeyDown(KeyCode.B))
                QueueLowDrivenShot();
            if (Input.GetKeyDown(KeyCode.G))
            {
                if (HasBall && (Input.GetKey(KeyCode.E) || passInputHeld))
                    passFollowArmed = true;
                else
                    SimpleFootballAI.TriggerCurvedRun(this);
            }
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.JoystickButton1))
                tackleQueued = true;
            if (Input.GetKeyDown(KeyCode.Tab))
                SwitchToNearestTeammate();
        }

        private Vector2 ReadMove()
        {
            if (Application.isMobilePlatform)
                return mobileMove;
            return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
        }

        private bool ReadSprint()
        {
            var keyboardSprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            return keyboardSprint || (Application.isMobilePlatform && mobileSprint);
        }

        public void SetMobileMove(Vector2 direction, bool sprint = false)
        {
            mobileMove = Vector2.ClampMagnitude(direction, 1f);
            mobileSprint = sprint;
        }

        // A dropped or interrupted touch must not run the usual release-to-kick path.
        // Leave unrelated fingers and already queued actions alone.
        internal void CancelInterruptedCharges(MatchTouchControls touches)
        {
            if (touches.Canceled(MatchControl.Shoot))
            {
                shotChargeInputHeld = false;
                shotChargeTime = 0f;
            }
            if (touches.Canceled(MatchControl.Pass))
            {
                passInputHeld = false;
                passHoldTime = 0f;
            }
            if (touches.Canceled(MatchControl.Cross))
            {
                crossInputHeld = false;
                crossHoldTime = 0f;
            }
            if (touches.Canceled(MatchControl.Dink))
            {
                dinkInputHeld = dinkedThroughPassQueued = false;
                dinkHoldTime = 0f;
            }
        }

        public void SetMobileShotHeld(bool held) => mobileShotHeld = held;
        public void SetMobilePassHeld(bool held) => mobilePassHeld = held;
        public void SetMobileDinkHeld(bool held) => mobileDinkHeld = held;
        public void SetMobileCrossHeld(bool held) => mobileCrossHeld = held;
        public void SetMobileJockeyHeld(bool held) => mobileJockeyHeld = held;
        public void SetMobileSecondManPressHeld(bool held) => mobileSecondManPressHeld = held;
        public void SetMobileShieldHeld(bool held) => mobileShieldHeld = held;

        public void SetMobileCornerShieldHeld(bool held) => mobileCornerShieldHeld = held;

        public void TogglePassFollowArm()
        {
            if (HasBall)
                passFollowArmed = !passFollowArmed;
        }

        public void SetMobileCornerAvoidanceHeld(bool held)
        {
            mobileCornerAvoidanceHeld = held;
            SetCornerAvoidanceHeld(held);
        }

        private void UpdateSecondaryPress()
        {
            SecondaryPressPlayer = null;
            var ball = BallController.Instance;
            var pressHeld = mobileSecondManPressHeld || Input.GetKey(KeyCode.C);
            if (!pressHeld || ball == null || ball.Owner == null || ball.Owner.TeamId == TeamId)
                return;

            var ballCarrier = ball.Owner;
            var bestDistance = 28f * 28f;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate == this || candidate.IsUserControlled ||
                    candidate.IsGoalkeeper || candidate.TeamId != TeamId)
                    continue;

                var separation = candidate.transform.position - ballCarrier.transform.position;
                separation.y = 0f;
                if (separation.sqrMagnitude >= bestDistance)
                    continue;

                bestDistance = separation.sqrMagnitude;
                SecondaryPressPlayer = candidate;
            }
        }

        internal void ContinueInputFrom(FootballPlayerController passer)
        {
            // A press may start before the catch and end after control changes.
            passInputHeld = passer.passInputHeld;
            mobilePassHeld = passer.mobilePassHeld;
            passHoldTime = passer.passHoldTime;
            shotChargeInputHeld = passer.shotChargeInputHeld;
            mobileShotHeld = passer.mobileShotHeld;
            shotChargeTime = passer.shotChargeTime;
        }

        private bool BufferAction(OneTouchAction action, float power = 0f)
        {
            var ball = BallController.Instance;
            return ball != null && ball.IntendedReceiver != null &&
                   ball.QueueOneTouch(this, ReadMove(), action, power);
        }

        public void QueuePass() => QueueStandardPass(false);
        public void QueueLoftedPass() => QueueStandardPass(true);

        private void QueueStandardPass(bool lofted)
        {
            // A buffered pass will fire on reception. Queuing it locally too would give the passer a second attempt.
            if (BufferAction(lofted ? OneTouchAction.Lob : OneTouchAction.Pass))
                return;
            loftedPassQueued = lofted;
            dinkedPassQueued = false;
            dinkedThroughPassQueued = false;
            queuedDinkPower01 = 0f;
            passQueued = true;
        }

        public void QueueDinkedPass()
        {
            loftedPassQueued = false;
            dinkedPassQueued = true;
            passQueued = true;
        }

        public void QueueThroughBall()
        {
            if (mobileDinkHeld || dinkInputHeld)
                dinkedThroughPassQueued = true;
            else if (!BufferAction(OneTouchAction.Through))
                throughBallQueued = true;
        }

        public void QueueCross() => crossQueued = true;
        public void QueueShot() => QueueFinish(OneTouchAction.Shoot);
        public void QueueChipShot() => QueueFinish(OneTouchAction.Chip);
        public void QueueFinesseShot() => QueueFinish(OneTouchAction.Finesse);
        public void QueueLowDrivenShot() => QueueFinish(OneTouchAction.Low);

        private void QueueFinish(OneTouchAction shot, float power = 0f)
        {
            if (BufferAction(shot, power))
                return;
            queuedShot = shot;
            queuedShotPower01 = power;
        }

        internal void PlayFirstTouch(OneTouchAction action, Vector2 aim, float power)
        {
            switch (action)
            {
                case OneTouchAction.Pass:
                case OneTouchAction.Lob:
                case OneTouchAction.Through:
                    AttemptPass(action == OneTouchAction.Through, action == OneTouchAction.Lob, aimOverride: aim);
                    break;
                default:
                    Finish(action, power, ChooseShotTargetX(aim.x));
                    break;
            }
        }

        private void Finish(OneTouchAction shot, float power, float? targetX)
        {
            AttemptShot(shot == OneTouchAction.Chip, shot == OneTouchAction.Finesse,
                targetX, power, shot == OneTouchAction.Low);
        }

        public void QueueTackle() => tackleQueued = true;

        // Input is sampled once per frame. Consume each request once on the next physics tick.
        private void ExecuteQueuedActions()
        {
            if (tackleQueued)
            {
                tackleQueued = false;
                AttemptTackle();
            }

            if (passQueued)
            {
                passQueued = false;
                var lofted = loftedPassQueued;
                var dinked = dinkedPassQueued;
                var dinkedThrough = dinked && dinkedThroughPassQueued;
                var dinkPower = queuedDinkPower01;
                loftedPassQueued = false;
                dinkedPassQueued = false;
                dinkedThroughPassQueued = false;
                queuedDinkPower01 = 0f;
                AttemptPass(dinkedThrough, lofted, dinked, dinkPower);
            }

            if (throughBallQueued)
            {
                throughBallQueued = false;
                AttemptPass(true);
            }

            if (crossQueued)
            {
                crossQueued = false;
                var crossPower = queuedCrossPower01;
                queuedCrossPower01 = 0f;
                AttemptCross(crossPower);
            }

            if (queuedShot.HasValue)
            {
                var shot = queuedShot.Value;
                queuedShot = null;
                Finish(shot, queuedShotPower01, null);
                queuedShotPower01 = 0f;
            }
        }

        public void ClearQueuedActions()
        {
            passQueued = false;
            loftedPassQueued = false;
            dinkedPassQueued = false;
            dinkedThroughPassQueued = false;
            dinkInputHeld = false;
            mobileDinkHeld = false;
            dinkHoldTime = 0f;
            queuedDinkPower01 = 0f;
            passInputHeld = false;
            mobilePassHeld = false;
            passHoldTime = 0f;
            throughBallQueued = false;
            crossQueued = false;
            crossInputHeld = false;
            mobileCrossHeld = false;
            crossHoldTime = 0f;
            queuedCrossPower01 = 0f;
            queuedShot = null;
            tackleQueued = false;
            mobileShotHeld = false;
            mobileSecondManPressHeld = false;
            mobileShieldHeld = false;
            mobileJockeyHeld = false;
            passFollowArmed = false;
            passFollowRunActive = false;
            passFollowTime = 0f;
            SecondaryPressPlayer = null;
            shotChargeInputHeld = false;
            shotChargeTime = 0f;
            queuedShotPower01 = 0f;
        }

        internal static Vector3 SwitchTarget(BallController ball, int teamId)
        {
            // Look just ahead of a dribbler or a moving loose ball, never beyond the pitch.
            var carrier = ball.Owner;
            if (carrier != null && carrier.TeamId == teamId)
                return ball.Position;
            var velocity = carrier != null ? carrier.Body.linearVelocity : ball.Velocity;
            var lead = Vector3.ClampMagnitude(Flat(velocity) * 0.25f, 4f);
            return InsidePitch(ball.Position + lead, 0f);
        }

        public FootballPlayerController SwitchToNearestTeammate()
        {
            var ball = BallController.Instance;
            var reference = ball != null ? SwitchTarget(ball, TeamId) : transform.position;
            var cyclePrevious = Time.time - previousSwitchAt <= SwitchCycleWindow
                ? previousSwitchSource
                : null;
            FootballPlayerController nearest = null;
            FootballPlayerController previousFallback = null;
            var nearestDistance = float.MaxValue;
            var fallbackDistance = float.MaxValue;

            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate == this || candidate.TeamDirection != TeamDirection ||
                    candidate.IsUserControlled || candidate.IsGoalkeeper)
                    continue;

                var toBall = candidate.transform.position - reference;
                toBall.y = 0f;
                var distance = toBall.sqrMagnitude;

                // Consecutive switch taps cycle past the player we just left,
                // instead of snapping straight back to that same player.
                if (candidate == cyclePrevious)
                {
                    if (distance < fallbackDistance)
                    {
                        fallbackDistance = distance;
                        previousFallback = candidate;
                    }
                    continue;
                }

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = candidate;
                }
            }

            // Keep switching functional in small squads with no alternate outfielder.
            if (nearest == null)
                nearest = previousFallback;
            if (nearest == null)
                return this;

            previousSwitchSource = this;
            previousSwitchAt = Time.time;

            var oldAi = GetComponent<SimpleFootballAI>();
            if (oldAi != null)
                oldAi.enabled = true;
            SetUserControlled(false);

            var newAi = nearest.GetComponent<SimpleFootballAI>();
            if (newAi != null)
                newAi.enabled = false;
            nearest.SetUserControlled(true);
            return nearest;
        }
    }
}
