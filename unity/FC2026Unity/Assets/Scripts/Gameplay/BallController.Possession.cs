using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    public sealed partial class BallController
    {
        private void UpdateDribble()
        {
            ShieldPressure = null;
            if (owner == null)
            {
                ReleasePossession(false);
                return;
            }

            var match = MatchManager3D.Instance;
            if (match != null && match.IsKickoffTaker(owner))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = Vector3.up * GroundY;
                return;
            }
            if (match != null && match.IsThrowInTaker(owner))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = owner.ThrowInOrigin(Vector3.zero);
                return;
            }

            if (match != null && (match.IsPenaltyTaker(owner) || match.IsFreeKickTaker(owner) ||
                                  match.IsIndirectFreeKickTaker(owner) || match.IsDirectFreeKickTaker(owner) ||
                                  match.IsGoalKickTaker(owner) || match.IsCornerRestartTaker(owner)))
            {
                // Keep the restart on its mark even if the taker aims or holds Shield.
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                return;
            }

            var separation = body.position - owner.Body.position;
            separation.y = 0f;
            if (separation.sqrMagnitude > MaxCarryDistance * MaxCarryDistance)
            {
                // Preserve the actual last touch and momentum of a deflected ball.
                var lastTouch = LastKicker;
                ReleasePossession(false);
                LastKicker = lastTouch;
                return;
            }

            var ownerVelocity = owner.Body.linearVelocity;
            ownerVelocity.y = 0f;
            var speed = ownerVelocity.magnitude;
            var forward = owner.transform.forward;
            var touchControl = TouchControl(owner);
            var shielding = owner.IsShielding && !owner.IsGoalkeeper;
            var alignment = speed > 0.1f ? Vector3.Dot(forward, ownerVelocity / speed) : 1f;
            var turning = Mathf.InverseLerp(1f, 0.35f, alignment) * Mathf.InverseLerp(1f, 4f, speed);
            var stride = Mathf.InverseLerp(6.5f, 9.5f, speed) * (1f - turning);
            var lead = DribbleDistance + stride * Mathf.Lerp(0.46f, 0.24f, touchControl) - turning * 0.16f;
            var offset = shielding ? ShieldOffset(forward) : forward * lead;
            // Compare the desired and actual offsets in the carrier's frame before adding the runner's velocity.
            var toTarget = offset - separation;
            var closeControl = shielding ? 1f : turning;
            var springResponse = Mathf.Lerp(6.5f, 9.5f, touchControl) + 2f * closeControl;
            var desired = ownerVelocity + toTarget * springResponse;
            var maxDribbleSpeed = Mathf.Max(
                Mathf.Lerp(8f, 10f, touchControl),
                speed + Mathf.Lerp(1.8f, 2.8f, touchControl));
            if (desired.sqrMagnitude > maxDribbleSpeed * maxDribbleSpeed)
                desired = desired.normalized * maxDribbleSpeed;

            var currentHorizontal = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            var turnResponse = (Mathf.Lerp(32f, 22f, stride) + 10f * closeControl) *
                               Mathf.Lerp(0.78f, 1.12f, touchControl);
            var controlledHorizontal = Vector3.MoveTowards(
                currentHorizontal, desired, turnResponse * Time.fixedDeltaTime);
            var vertical = Mathf.Min(body.linearVelocity.y, 0f);
            body.linearVelocity = new Vector3(controlledHorizontal.x, vertical, controlledHorizontal.z);

            var travel = controlledHorizontal;
            body.angularVelocity = travel.sqrMagnitude > 0.04f
                ? Vector3.Cross(Vector3.up, travel) * (3.2f / 0.11f) * 0.35f
                : Vector3.zero;

            if (trail != null)
                trail.emitting = false;
        }

        private static float TouchControl(FootballPlayerController player) =>
            Mathf.Clamp01(player.DribblingStat * 0.5f + player.AgilityStat * 0.3f +
                player.BalanceStat * 0.2f + (player.PlayStyles.Has(PlayerPlayStyle.Technical) ? 0.06f : 0f));

        private Vector3 ShieldOffset(Vector3 forward)
        {
            // Blend nearby pressure so equally close markers don't flip the ball
            // from foot to foot. Keep it in front when both sides are blocked.
            var pressure = Vector3.zero;
            var position = owner.Body.position;
            var players = FootballPlayerController.All;
            for (var i = 0; i < players.Count; i++)
            {
                var opponent = players[i];
                if (opponent == null || opponent.TeamId == owner.TeamId)
                    continue;
                var delta = opponent.Body.position - position;
                delta.y = 0f;
                if (delta.sqrMagnitude >= 16f || delta.sqrMagnitude < 0.001f)
                    continue;
                var distance = delta.magnitude;
                pressure += delta / distance * Mathf.InverseLerp(4f, 1f, distance);
            }

            var right = owner.transform.right;
            var side = Mathf.Clamp(Vector3.Dot(pressure, right), -1f, 1f);
            ShieldPressure = side;
            var offset = (forward * 0.65f - right * side).normalized * 0.58f;

            // Limit only the automatic sidestep. A deliberate run across the
            // touchline and a moving ball's momentum still count as normal.
            const float safeX = PitchBoundary.PitchWidth * 0.5f - 0.18f;
            var straight = forward * 0.58f;
            var edge = Mathf.Max(safeX, Mathf.Abs(position.x + straight.x));
            var targetX = position.x + offset.x;
            if (Mathf.Abs(targetX) > edge)
            {
                var available = Mathf.Sign(targetX) * edge - position.x;
                var fraction = Mathf.InverseLerp(straight.x, offset.x, available);
                offset = Vector3.Lerp(straight, offset, fraction);
            }
            return offset;
        }

        private void CushionReception(FootballPlayerController player, bool keeperSave)
        {
            // Absorb the incoming pace in the runner's frame. A successful trap
            // should not carry the full pass velocity into the next physics step.
            var runner = player.Body.linearVelocity;
            runner.y = 0f;
            var incoming = body.linearVelocity;
            var relative = new Vector3(incoming.x, 0f, incoming.z) - runner;
            var limit = keeperSave ? 0f : Mathf.Lerp(3.2f, 1.4f, TouchControl(player));
            var carried = runner + Vector3.ClampMagnitude(relative, limit);
            body.linearVelocity = new Vector3(carried.x, Mathf.Clamp(incoming.y, -2f, 0f), carried.z);
        }

        public void Claim(FootballPlayerController player)
        {
            if (IsHeldByKeeper || !CanBeControlledBy(player) || owner == player)
                return;

            var match = MatchManager3D.Instance;
            if (match != null &&
                (!MatchManager3D.IsLive || match.CheckOffsideContact(player)))
                return;

            if (CheckRestartDoubleTouch(player))
                return;

            match?.RegisterKickoffTouch(player);
            if (owner != null)
                ReleasePossession(false);

            var completedPass = IntendedReceiver == player;
            var pending = nextAction;
            var outletUser = keeperOutletUser;
            var keeperSave = CanHandleAsKeeper(player);
            var passer = LastKicker;
            var receptionSpeed = ReceptionSpeed(player);
            IntendedReceiver = null;
            ClearRestartFlags();
            if (TryApplyHeavyFirstTouch(player, keeperSave, receptionSpeed))
            {
                attribution.Contact(player);
                // A goalkeeper parry is a save, so the previous offside phase remains active.
                // An outfield miscontrol is a deliberate attempt to play the ball and resets it.
                if (!keeperSave && match != null)
                    match.CheckOffsideContact(player, true);
                return;
            }

            if (match != null && match.CheckOffsideContact(player, true))
                return;

            if (!player.IsGoalkeeper)
                player.ReceiveTouch(Position, body.linearVelocity);
            CushionReception(player, keeperSave);
            attribution.Control(player);
            ShieldPressure = null;
            owner = player;
            if (keeperSave)
            {
                IsHeldByKeeper = true;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                body.useGravity = body.detectCollisions = false;
                body.interpolation = RigidbodyInterpolation.None;
                if (trail != null)
                    trail.emitting = false;
                visual?.ResetPose(Position);
            }
            LastKicker = player.transform;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + 0.1f;
            IgnoreCollisionsWith(player, 0.4f);
            if (completedPass)
            {
                // The handoff can change who the user controls. Check the receiver again before playing a buffered action.
                match?.OnPassReceived(player, passer, outletUser);
                if (player.IsUserControlled && pending.HasValue && Time.time <= pending.Value.expires)
                {
                    var command = pending.Value;
                    player.PlayFirstTouch(command.action, command.aim, command.power);
                }
            }
        }

        private bool TryApplyHeavyFirstTouch(FootballPlayerController player, bool keeperSave, float receptionSpeed)
        {
            var incoming = body.linearVelocity;
            var horizontal = new Vector3(incoming.x, 0f, incoming.z);
            var horizontalSpeed = horizontal.magnitude;
            if (receptionSpeed <= 8f || transform.position.y > 0.65f || incoming.y > 3.2f)
                return false;

            if (keeperSave)
            {
                // Fast, low shots are harder to hold cleanly. Strong keepers
                // catch more often and direct spills away from the center.
                var catchChance = Mathf.Lerp(0.42f, 0.82f, player.DefendingStat) *
                                  Mathf.InverseLerp(24f, 12f, horizontalSpeed);
                if (Random.value >= catchChance)
                {
                    // Push wide saves toward the near flank. At the centre, carry
                    // the shot's sideways momentum instead of reversing it.
                    var side = Mathf.Abs(transform.position.x) > 0.25f
                        ? Mathf.Sign(transform.position.x)
                        : Mathf.Abs(incoming.x) > 0.4f
                            ? Mathf.Sign(incoming.x)
                            : Random.value < 0.5f ? -1f : 1f;
                    var parryDirection = (Vector3.right * (side * 0.72f) +
                                          Vector3.forward * (player.TeamDirection * 0.7f)).normalized;
                    var keeperSkill = Mathf.Clamp01(player.DefendingStat);
                    var parrySpeed = horizontalSpeed * Mathf.Lerp(0.58f, 0.42f, keeperSkill);
                    body.linearVelocity = parryDirection * parrySpeed +
                                          Vector3.up * Mathf.Lerp(2f, 3.8f, keeperSkill);
                    body.angularVelocity *= 0.65f;
                    LastKicker = player.transform;
                    lastTouchTime = Time.time;
                    cooldownUntil = Time.time + 0.26f;
                    return true;
                }

                return false;
            }

            var controlSkill = Mathf.Clamp01(player.DribblingStat * 0.65f +
                                             player.PassingStat * 0.2f +
                                             player.BalanceStat * 0.15f);
            var nearestOpponent = float.PositiveInfinity;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == player || candidate.TeamId == player.TeamId)
                    continue;

                var separation = candidate.transform.position - player.transform.position;
                separation.y = 0f;
                nearestOpponent = Mathf.Min(nearestOpponent, separation.magnitude);
            }

            var pressure = float.IsPositiveInfinity(nearestOpponent)
                ? 0f
                : 1f - Mathf.InverseLerp(1.25f, 5.5f, nearestOpponent);
            var speedSeverity = Mathf.InverseLerp(8f, 20f, receptionSpeed);
            var miscontrolChance = (1f - controlSkill) * 0.2f * speedSeverity +
                                   pressure * speedSeverity * Mathf.Lerp(0.36f, 0.12f, controlSkill);
            if (Random.value >= miscontrolChance)
                return false;

            var incomingDirection = horizontal.normalized;
            var facing = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            var deflection = Mathf.Lerp(0.4f, 0.08f, controlSkill);
            var looseDirection = Vector3.Slerp(incomingDirection, facing, deflection).normalized;
            var retainedSpeed = horizontalSpeed * Mathf.Lerp(0.74f, 0.48f, controlSkill);
            body.linearVelocity = looseDirection * retainedSpeed + Vector3.up * incoming.y;
            body.angularVelocity *= 0.82f;

            LastKicker = player.transform;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + 0.14f;
            return true;
        }

        public void ForcePossession(FootballPlayerController player)
        {
            if (player == null)
                return;

            if (owner != null)
                ReleasePossession(false);

            attribution.Reset();
            IntendedReceiver = null;
            ClearRestartFlags();
            restartSecondTouchPlayer = null;
            ShieldPressure = null;
            owner = player;
            LastKicker = player.transform;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + 0.1f;
            IgnoreCollisionsWith(player, 0.4f);
        }

        // Called after the rig finishes posing so the ball follows the gloves through landing.
        internal void FollowGloves(Vector3 centre)
        {
            var depth = PitchBoundary.PitchLength * 0.5f;
            var width = PitchBoundary.GoalWidth * 0.5f + 16.5f;
            centre.x = Mathf.Clamp(centre.x, -width, width);
            centre.z = owner.TeamDirection * Mathf.Clamp(centre.z * owner.TeamDirection, -depth, -depth + 16.5f);
            centre.y = Mathf.Max(GroundY, centre.y);
            body.position = centre;
        }

        // Keep the drop on the physics clock. The outlet is selected at contact so
        // a teammate moving into cover during the wind-up can still be avoided.
        internal bool PrepareKeeperKick(float dt)
        {
            if (!IsHeldByKeeper)
                return true;

            if (KeeperDropProgress == 0f)
            {
                dropStart = body.position;
                var fall = Mathf.Max(0.01f, dropStart.y - GroundY);
                dropDuration = Mathf.Sqrt(2f * fall / Mathf.Max(0.01f, -Physics.gravity.y));
            }

            KeeperDropProgress = Mathf.Clamp01(KeeperDropProgress + dt / dropDuration);
            var t = KeeperDropProgress;
            var contact = owner.transform.position + owner.transform.forward * 0.62f;
            var centre = Vector3.Lerp(dropStart, contact, t);
            centre.y = Mathf.Lerp(dropStart.y, GroundY, t * t);
            body.position = centre;
            return t >= 1f;
        }

        private void EndKeeperHold()
        {
            if (!IsHeldByKeeper)
                return;
            IsHeldByKeeper = false;
            KeeperDropProgress = 0f;
            // A catch suspends physics on the ball. Every release path needs to restore these settings.
            body.useGravity = body.detectCollisions = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Steal(FootballPlayerController player)
        {
            if (player == null || IsHeldByKeeper)
                return;

            var match = MatchManager3D.Instance;
            if (match != null &&
                (!MatchManager3D.IsLive || match.CheckOffsideContact(player, true)))
                return;

            if (CheckRestartDoubleTouch(player))
                return;

            match?.RegisterKickoffTouch(player);
            attribution.Reset();
            IntendedReceiver = null;
            ClearRestartFlags();
            LastKicker = player.transform;
            lastTouchTime = Time.time;
            ShieldPressure = null;
            owner = player;
            cooldownUntil = Time.time + 0.1f;
            IgnoreCollisionsWith(player, 0.4f);
            // Carry the defender's momentum into the first touch after a clean win.
            CushionReception(player, false);
        }

        public void ReleasePossession(bool touched = true)
        {
            EndKeeperHold();
            if (owner != null)
            {
                if (touched)
                    lastTouchTime = Time.time;
                LastKicker = owner.transform;
            }

            owner = null;
            IntendedReceiver = null;
            ClearRestartFlags();
            cooldownUntil = Time.time + ReclaimDelay;
            RestoreCollisions();
        }
    }
}
