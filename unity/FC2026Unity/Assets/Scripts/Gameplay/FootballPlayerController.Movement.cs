using FC2026.Core;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class FootballPlayerController
    {
        private void HoldPosition()
        {
            ClearQueuedActions();
            Decelerate(acceleration);
            UpdateStamina(false, 0f);
        }

        private void UpdateMovement(MatchManager3D match)
        {
            var move = ReadMove();
            var setPieceBall = BallController.Instance;
            var cornerTakerWithBall = match != null && match.CornerPrepTaker == this &&
                                      setPieceBall != null && setPieceBall.IsOwnedBy(this);
            // Keep the original stick input available for aiming while the taker stands still.
            if (match != null &&
                (match.IsPenaltyTaker(this) || match.IsFreeKickTaker(this) ||
                 match.IsKickoffTaker(this) || match.IsThrowInTaker(this) || cornerTakerWithBall))
                move = Vector2.zero;

            var shielding = IsShielding;
            var jockeying = IsJockeying;
            var desired = MoveDirection(move);
            var followingPass = FollowPass(move, jockeying, ref desired);
            var sprinting = ReadSprint() && move.sqrMagnitude > 0.02f &&
                            stamina > 0.04f && !shielding && !jockeying && !followingPass;
            var desiredSpeed = MovementSpeed(sprinting, shielding, jockeying, followingPass);

            var horizontal = Flat(body.linearVelocity);
            if (desired.sqrMagnitude > 0.01f)
            {
                lastMoveDirection = desired.normalized;
                var targetVelocity = desired * desiredSpeed;
                var agilityFactor = Mathf.Lerp(0.84f, 1.16f, agilityStat);
                var contactAcceleration = (offBalanceTimer > 0f
                    ? acceleration * offBalanceAccelerationFactor
                    : acceleration) * agilityFactor * (jockeying ? 1.12f : 1f);
                var changed = Vector3.MoveTowards(horizontal, targetVelocity, contactAcceleration * Time.fixedDeltaTime);
                body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);

                if (!jockeying)
                    FaceMoveDirection();
            }
            else
            {
                Decelerate(acceleration * (jockeying ? 1.15f : 0.85f));
            }

            if (jockeying)
                FaceBallCarrier();

            UpdateStamina(sprinting, horizontal.magnitude);
        }

        private static Vector3 MoveDirection(Vector2 move)
        {
            var desired = new Vector3(move.x, 0f, move.y);
            if (desired.sqrMagnitude > 1f)
                desired.Normalize();
            return desired;
        }

        private float MovementSpeed(bool sprinting, bool shielding, bool jockeying, bool followingPass)
        {
            var carryFactor = HasBall ? 0.93f : 1f;
            var fatigueFactor = Mathf.Lerp(0.74f, 1f, stamina);
            var shieldingFactor = shielding ? 0.68f : 1f;

            float speed;
            if (jockeying)
            {
                var jockeySpeedFactor = Mathf.Lerp(1.06f, 1.18f, agilityStat);
                speed = moveSpeed * jockeySpeedFactor * paceMultiplier * fatigueFactor;
            }
            else if (followingPass)
            {
                speed = moveSpeed * 0.92f * paceMultiplier * fatigueFactor;
            }
            else
            {
                var baseSpeed = sprinting
                    ? sprintSpeed * (playStyles.Has(PlayerPlayStyle.Rapid) ? 1.045f : 1f)
                    : moveSpeed;
                speed = baseSpeed * paceMultiplier * fatigueFactor * carryFactor * shieldingFactor;
            }
            return speed * ContactSpeedFactor;
        }

        private void FaceMoveDirection()
        {
            var look = Quaternion.LookRotation(lastMoveDirection, Vector3.up);
            var turnRate = rotationSpeed * Mathf.Lerp(0.84f, 1.16f, agilityStat);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, turnRate * Time.fixedDeltaTime);
        }

        private void FaceBallCarrier()
        {
            // Track the attacker's hips through small touches, but turn
            // toward the exposed ball as it moves out of their control.
            var ball = BallController.Instance;
            var hips = ball.Owner.transform.position;
            var reach = Flat(ball.Position - hips);
            var focus = hips + reach * Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(0.75f, 1.8f, reach.magnitude));
            var facing = Flat(focus - transform.position);
            if (facing.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing),
                    rotationSpeed * 1.35f * Time.fixedDeltaTime);
        }

        private void UpdateCornerPrepMovement() =>
            MoveCornerRunner(ReadMove(), ReadSprint(), mobileCornerShieldHeld || Input.GetKey(KeyCode.V));

        internal void MoveCornerRunner(Vector2 move, bool sprintHeld, bool shielding)
        {
            var sprinting = sprintHeld && move.sqrMagnitude > 0.02f && stamina > 0.04f && !shielding;
            var desired = MoveDirection(move);

            var speed = (sprinting ? sprintSpeed : moveSpeed) * paceMultiplier *
                        Mathf.Lerp(0.74f, 1f, stamina) * (shielding ? 0.68f : 1f);
            var moving = desired.sqrMagnitude > 0.01f;
            var velocity = body.linearVelocity;
            var target = moving ? desired * speed : Vector3.zero;
            var rate = moving ? acceleration : acceleration * (shielding ? 1.5f : 0.85f);
            body.linearVelocity = CornerRunVelocity(body.position, velocity, target, rate, Time.fixedDeltaTime);
            if (moving)
            {
                lastMoveDirection = desired.normalized;
                FaceMoveDirection();
            }

            UpdateStamina(sprinting, Flat(velocity).magnitude);
        }

        internal static Vector3 CornerRunVelocity(Vector3 position, Vector3 velocity, Vector3 target,
            float rate, float step)
        {
            // Physics advances the runner once. Cap both running and braking by the
            // space left on each axis so the player can keep moving along a line.
            var next = Vector3.MoveTowards(Flat(velocity), Flat(target), rate * step);
            next.x = LimitCornerAxis(position.x, next.x, PitchBoundary.PitchWidth * 0.5f - 1.5f, step);
            next.z = LimitCornerAxis(position.z, next.z, PitchBoundary.PitchLength * 0.5f - 1f, step);
            next.y = velocity.y;
            return next;
        }

        private static float LimitCornerAxis(float position, float speed, float limit, float step)
        {
            // A collision can already have pushed the runner outside the staging
            // area. Block further outward motion without launching them back in.
            var room = limit - Mathf.Sign(speed) * position;
            if (room <= 0f)
                return 0f;
            return Mathf.Abs(speed) * step <= room ? speed : Mathf.Sign(speed) * room / step;
        }

        private void Decelerate(float rate)
        {
            var horizontal = Flat(body.linearVelocity);
            var changed = Vector3.MoveTowards(horizontal, Vector3.zero, rate * Time.fixedDeltaTime);
            body.linearVelocity = new Vector3(changed.x, body.linearVelocity.y, changed.z);
        }

        private void UpdateStamina(bool sprinting, float speed)
        {
            var drainFactor = Mathf.Lerp(1.15f, 0.85f, physicalStat);
            var recoveryFactor = Mathf.Lerp(0.85f, 1.15f, physicalStat);
            if (sprinting)
                stamina -= staminaDrain * drainFactor * Time.fixedDeltaTime;
            else
                stamina += (speed < 1.2f ? staminaRecovery : staminaRecovery * 0.55f) * recoveryFactor * Time.fixedDeltaTime;
            stamina = Mathf.Clamp(stamina, 0f, staminaLimit);
        }

        private void BeginPassFollowRun(Vector3 receiverPosition)
        {
            passFollowStart = Flat(transform.position);
            var receiver = Flat(receiverPosition);
            var startProgress = passFollowStart.z * TeamDirection;
            var receiverProgress = receiver.z * TeamDirection;
            var targetProgress = Mathf.Min(
                Mathf.Max(startProgress + 5.5f, receiverProgress + 6f),
                Mathf.Min(startProgress + 14f, 48f));
            passFollowSide = Mathf.Abs(receiver.x) > 3f
                ? -Mathf.Sign(receiver.x)
                : Mathf.Abs(passFollowStart.x) > 2f ? -Mathf.Sign(passFollowStart.x) : 1f;
            passFollowTarget = new Vector3(
                Mathf.Clamp(receiver.x + passFollowSide * 3.5f, -27f, 27f),
                0f,
                targetProgress * TeamDirection);
            passFollowTime = 2.7f;
            passFollowRunActive = true;
        }

        // Steer along the curved run until the user moves, jockeys or reaches the target.
        private bool FollowPass(Vector2 move, bool jockeying, ref Vector3 desired)
        {
            if (!passFollowRunActive)
                return false;
            if (jockeying || move.sqrMagnitude > 0.08f)
            {
                passFollowRunActive = false;
                return false;
            }

            var progress = 1f - Mathf.Clamp01(passFollowTime / 2.7f);
            var curve = Vector3.right * (Mathf.Sin(progress * Mathf.PI) * passFollowSide * 2.6f);
            var current = Flat(transform.position);
            var followPoint = Vector3.Lerp(passFollowStart, passFollowTarget, progress) + curve;
            var followDirection = followPoint - current;
            var remaining = passFollowTarget - current;
            if (remaining.sqrMagnitude < 1f || passFollowTime <= 0f)
            {
                passFollowRunActive = false;
                return false;
            }

            if (followDirection.sqrMagnitude < 0.2f)
                followDirection = remaining;
            desired = followDirection.normalized;
            passFollowTime = Mathf.Max(0f, passFollowTime - Time.fixedDeltaTime);
            return true;
        }

        public void SetCornerAvoidanceHeld(bool held)
        {
            if (cornerAvoidanceActive == held)
                return;

            cornerAvoidanceActive = held;
            if (held)
            {
                var ownCollider = GetComponent<Collider>();
                if (ownCollider == null)
                    return;

                foreach (var candidate in Registry)
                {
                    if (candidate == null || candidate.TeamDirection == TeamDirection)
                        continue;

                    var otherCollider = candidate.GetComponent<Collider>();
                    if (otherCollider == null || !ownCollider.enabled || !otherCollider.enabled)
                        continue;

                    Physics.IgnoreCollision(ownCollider, otherCollider, true);
                    cornerIgnoredCollisions.Add((ownCollider, otherCollider));
                }
                return;
            }

            RestoreCornerAvoidance();
        }

        private void RestoreCornerAvoidance()
        {
            // Restore the exact pairs we disabled, even if the original markers have moved away.
            foreach (var pair in cornerIgnoredCollisions)
            {
                if (pair.own != null && pair.other != null)
                    Physics.IgnoreCollision(pair.own, pair.other, false);
            }
            cornerIgnoredCollisions.Clear();
            cornerAvoidanceActive = false;
        }
    }
}
