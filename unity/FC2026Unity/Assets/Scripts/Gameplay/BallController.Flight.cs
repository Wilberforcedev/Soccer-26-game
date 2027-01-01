using UnityEngine;
using FC2026.Core;

namespace FC2026.Gameplay
{
    public sealed partial class BallController
    {
        private void UpdateFreeBall()
        {
            var velocity = body.linearVelocity;
            var spin = body.angularVelocity;

            if (velocity.sqrMagnitude > MaxSpeed * MaxSpeed)
                velocity = velocity.normalized * MaxSpeed;

            var grounded = transform.position.y <= GroundY + 0.07f && velocity.y <= 0.6f;
            if (grounded)
            {
                var horizontal = new Vector3(velocity.x, 0f, velocity.z);
                var speed = horizontal.magnitude;
                if (speed > 0.02f)
                {
                    var drop = (rollingFriction + speed * 0.06f) * Time.fixedDeltaTime;
                    horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, drop);
                }

                // A rolling ball curves gently, like a real ground pass with spin.
                if (Mathf.Abs(spin.y) > 0.4f && speed > 1.2f)
                {
                    var side = Vector3.Cross(Vector3.up, horizontal).normalized;
                    horizontal += side * (spin.y * ShotFlight.RollingCurve * Time.fixedDeltaTime);
                }

                velocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
                body.angularVelocity = new Vector3(spin.x, spin.y * ShotFlight.TurfSpinRetention, spin.z);
            }
            else
            {
                var magnus = Vector3.Cross(spin, velocity) * magnusCoefficient;
                velocity += magnus * Time.fixedDeltaTime;
            }

            if (transform.position.y < -0.5f)
            {
                ResetBall(new Vector3(transform.position.x, GroundY, transform.position.z));
                return;
            }

            body.linearVelocity = velocity;

            if (trail != null)
                trail.emitting = velocity.sqrMagnitude > 14f * 14f;
        }

        // Physics caps angular velocity at the start of each step. Apply that
        // same cap at release so the stat and the keeper read the same curl.
        internal ShotFlight ReadFlight()
        {
            var p = Position;
            var v = Velocity;
            var spin = Vector3.ClampMagnitude(body.angularVelocity, body.maxAngularVelocity);
            return new ShotFlight((p.x, p.y, p.z), (v.x, v.y, v.z), WorldRadius,
                Physics.gravity.y, spin.y, magnusCoefficient);
        }

        internal Vector3 AimFinesse(Vector3 aim, float distance, float power, float lift, float curve)
        {
            // Predict the bend in the shooter's frame, then start the ball on
            // the opposite side of the chosen line. The aiming error still applies.
            var speed = Mathf.Clamp(power, 2.5f, MaxSpeed);
            var velocity = LaunchVelocity(Vector3.forward, speed, lift);
            var spin = Mathf.Clamp(curve, -body.maxAngularVelocity, body.maxAngularVelocity);
            var flight = new ShotFlight((0f, Position.y, 0f), (0f, velocity.y, velocity.z),
                WorldRadius, Physics.gravity.y, spin, magnusCoefficient);
            if (!flight.TryAtDepth(distance, out var target))
                return aim;
            return (aim * distance - Vector3.Cross(Vector3.up, aim) * target.x).normalized;
        }

        // Power is total speed, so adding loft leaves less pace along the pitch.
        private static Vector3 LaunchVelocity(Vector3 flat, float speed, float lift)
        {
            var vertical = speed * lift;
            var horizontal = Mathf.Sqrt(Mathf.Max(0.04f, speed * speed - vertical * vertical));
            return flat * horizontal + Vector3.up * vertical;
        }

        public void ThrowIn(Vector3 direction, float power, float lift, Transform thrower)
        {
            var player = thrower != null ? thrower.GetComponent<FootballPlayerController>() : null;
            var side = player != null ? Mathf.Sign(player.transform.position.x) : 0f;
            // Aim the hands along the same inward line as the ball.
            direction.y = 0f;
            if (player != null)
                direction.x = -side * Mathf.Max(0.05f, -side * direction.x);
            var origin = player != null
                ? player.ThrowInOrigin(direction)
                : transform.position + Vector3.up * 1.5f;
            transform.position = origin;
            body.position = origin;
            Kick(direction, power, lift, thrower);
            IsDirectThrowInDelivery = true;
        }

        internal void RecordDelivery(FootballPlayerController sender) => attribution.Pass(sender);

        public void SetIntendedReceiver(FootballPlayerController receiver)
        {
            IntendedReceiver = receiver != null && receiver != owner ? receiver : null;
            if (LastKicker == null || !LastKicker.TryGetComponent<FootballPlayerController>(out var sender))
                return;

            // A cross can be aimed at space, with no pre-selected receiver.
            if (owner == null)
                RecordDelivery(sender);
            var active = FootballPlayerController.ActiveUserPlayer;
            if (IntendedReceiver != null && active != null && receiver.TeamId == active.TeamId &&
                sender.IsGoalkeeper && sender.TeamId == active.TeamId)
                keeperOutletUser = active;
        }

        public void Kick(Vector3 direction, float power, float lift = 0.08f, Transform kicker = null, float curve = 0f) =>
            Launch(direction, power, lift, kicker, curve, false, false);

        internal void Shoot(Vector3 direction, float power, float lift, Transform kicker, float curve, bool header = false) =>
            Launch(direction, power, lift, kicker, curve, true, header);

        private void Launch(Vector3 direction, float power, float lift, Transform kicker, float curve, bool shot, bool header)
        {
            var flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude < 0.001f)
                flat = transform.forward;
            flat.Normalize();

            var kickerController = kicker != null ? kicker.GetComponent<FootballPlayerController>() : null;
            var match = MatchManager3D.Instance;
            var hasTaker = kickerController != null && match != null;
            // Snapshot the restart before the match clears its taker. The ball carries these rules into flight.
            var isIndirectFreeKick = hasTaker && match.IsIndirectFreeKickTaker(kickerController);
            var isDirectFreeKick = hasTaker && match.IsDirectFreeKickTaker(kickerController);
            var isGoalKick = hasTaker && match.IsGoalKickTaker(kickerController);
            var isCornerRestart = hasTaker && match.IsCornerRestartTaker(kickerController);
            var isThrowIn = hasTaker && match.IsThrowInTaker(kickerController);
            var isPenalty = hasTaker && match.IsPenaltyTaker(kickerController);
            var isKickoff = hasTaker && match.IsKickoffTaker(kickerController);

            IntendedReceiver = null;
            ClearRestartFlags();
            if (IsHeldByKeeper)
            {
                // Start the outlet at boot height so the existing pass trajectory still applies.
                var release = KeeperDropProgress >= 1f
                    ? body.position
                    : owner.transform.position + flat * DribbleDistance;
                release.y = GroundY;
                body.position = release;
                visual?.ResetPose(release);
            }
            if (kickerController != null || IsHeldByKeeper)
                ReleasePossession(false);
            else
                owner = null;

            IsIndirectFreeKickDelivery = isIndirectFreeKick;
            IsDirectFreeKickDelivery = isDirectFreeKick;
            IsDirectGoalKickDelivery = isGoalKick;
            IsDirectCornerDelivery = isCornerRestart;
            IsDirectKickoffDelivery = isKickoff;
            restartSecondTouchPlayer = (isIndirectFreeKick || isDirectFreeKick || isGoalKick ||
                                        isCornerRestart || isThrowIn || isPenalty || isKickoff)
                ? kickerController
                : null;
            if (isIndirectFreeKick)
                match.CompleteIndirectFreeKick(kickerController);
            if (isDirectFreeKick)
                match.CompleteDirectFreeKick(kickerController);
            if (isGoalKick)
                match.CompleteGoalKick(kickerController);
            if (isCornerRestart)
                match.CompleteCornerRestart(kickerController);
            if (isThrowIn)
                match.CompleteThrowIn(kickerController);
            if (isPenalty)
                match.CompletePenalty(kickerController);
            if (isKickoff)
                match.CompleteKickoff(kickerController);

            if (kickerController != null)
                match?.RegisterPassForOffside(kickerController);

            LastKicker = kicker;
            lastTouchTime = Time.time;
            cooldownUntil = Time.time + ReclaimDelay;

            var speed = Mathf.Clamp(power, 2.5f, MaxSpeed);
            var lift01 = Mathf.Clamp(lift, -0.35f, 0.92f);
            body.linearVelocity = LaunchVelocity(flat, speed, lift01);
            body.angularVelocity = Vector3.up * Mathf.Clamp(curve, -14f, 14f);
            visual?.Launch(flat, speed, lift01);

            if (shot && kickerController != null)
            {
                var onTarget = ReadFlight().TryAtGoal(kickerController.TeamDirection, out _);
                var detail = isPenalty ? "Penalty" : isDirectFreeKick ? "Free kick" : header ? "Header" : "";
                attribution.Shot(kickerController, onTarget, detail);
                match?.RecordShot(kickerController.TeamId, onTarget);
            }
            else
                attribution.Reset();

            if (kickerController != null)
                IgnoreCollisionsWith(kickerController, 0.22f);
        }
    }
}
