using FC2026.Core;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed partial class FootballPlayerController
    {
        private void TryClaimLooseBall()
        {
            var ball = BallController.Instance;
            if (CanControlLooseBall(ball))
                ball.Claim(this);
        }

        public bool CanControlLooseBall(BallController ball)
        {
            if (ball == null || !ball.CanContest(this) || kickLock > 0f || !ball.CanBeControlledBy(this))
                return false;
            if (!IsGoalkeeper && ball.Position.y - transform.position.y >= HeaderContactMinHeight)
                return false;

            var delta = ball.Position - transform.position;
            delta.y = 0f;
            var horizontalSpeed = ball.ReceptionSpeed(this);
            var controlRadiusAtSpeed = controlRadius * Mathf.Lerp(
                1f, 0.55f, Mathf.InverseLerp(8f, 24f, horizontalSpeed));
            if (playStyles.Has(PlayerPlayStyle.Intercept))
                controlRadiusAtSpeed *= 1.07f;

            // AI defenders must get closer to loose balls touched by an opponent.
            // A well-timed manual interception keeps its full reach.
            if (!IsUserControlled && !IsGoalkeeper && ball.LastKicker != null)
            {
                var lastTouch = ball.LastKicker.GetComponent<FootballPlayerController>();
                if (lastTouch != null && lastTouch.TeamId != TeamId)
                    controlRadiusAtSpeed *= 0.82f;
            }

            return delta.sqrMagnitude <= controlRadiusAtSpeed * controlRadiusAtSpeed;
        }

        private bool CanPlayBall(BallController ball)
        {
            if (ball == null)
                return false;
            if (ball.Owner == this)
                return true;
            if (!ball.CanContest(this) || !ball.CanBeControlledBy(this))
                return false;

            var delta = ball.Position - transform.position;
            // A high cross must be met within heading reach, even if the
            // player presses pass or clearance instead of shoot.
            if (!IsGoalkeeper && delta.y >= HeaderContactMinHeight)
                return false;
            delta.y = 0f;
            return delta.sqrMagnitude <= kickReach * kickReach;
        }

        internal void ReceiveTouch(Vector3 contact, Vector3 incoming)
        {
            motion?.TriggerReception(contact, incoming - body.linearVelocity);
        }

        // Use the preferred foot for central contact and the near foot for wider balls.
        private bool SelectLeftFoot(Vector3 ballPosition)
        {
            var localX = transform.InverseTransformPoint(ballPosition).x;
            return Mathf.Abs(localX) < 0.12f ? prefersLeftFoot : localX < 0f;
        }

        public float TackleCooldown => tackleCooldown;

        // Measure how much of the path to the ball is blocked by the carrier.
        // The same geometry guides CPU footwork and resolves the challenge.
        internal float TackleCover(FootballPlayerController carrier, Vector3 ballPosition)
        {
            var path = Flat(ballPosition - transform.position);
            var toCarrier = Flat(carrier.transform.position - transform.position);
            var along = Vector3.Dot(toCarrier, path);
            if (along <= 0f || along >= path.sqrMagnitude)
                return 0f;
            var clearance = (toCarrier - path * (along / path.sqrMagnitude)).magnitude;
            return Mathf.InverseLerp(0.65f, 0.18f, clearance);
        }

        public bool AttemptTackle()
        {
            var ball = BallController.Instance;
            var match = MatchManager3D.Instance;
            if (ball == null || ball.IsHeldByKeeper || tackleCooldown > 0f || kickLock > 0f ||
                (match != null && (!MatchManager3D.IsLive || match.ShouldHoldForSetPiece(this))))
                return false;

            var carrier = ball.Owner;
            if ((carrier == null && !ball.IsFree) || (carrier != null && carrier.TeamId == TeamId))
                return false;
            if (carrier != null && match != null && (match.IsCornerRestartTaker(carrier) ||
                match.IsGoalKickTaker(carrier) || match.IsThrowInTaker(carrier) ||
                match.IsIndirectFreeKickTaker(carrier) || match.IsDirectFreeKickTaker(carrier)))
                return false;

            var delta = Flat(ball.Position - transform.position);
            var distance = delta.magnitude;
            var reach = IsUserControlled ? 2.28f : 2.05f;
            var direction = distance > 0.01f ? delta / distance : transform.forward;
            var facingBall = Vector3.Dot(transform.forward, direction);
            // A ball at the player's feet needs no lunge. Farther away, require
            // the tackler to turn toward it before committing to the challenge.
            if (distance > reach || ball.Position.y > MaxTackleBallHeight ||
                (distance > 0.75f && facingBall < -0.15f))
                return false;

            // Past this point even a missed challenge spends the cooldown and commits the player to the lunge.
            tackleCooldown = 0.58f;
            var lateral = Vector3.Dot(transform.right, delta) / Mathf.Max(0.75f, distance);
            motion?.TriggerTackle(SelectLeftFoot(ball.Position), lateral);
            var lunge = Mathf.InverseLerp(0.6f, reach, distance);
            body.AddForce(direction * (2.1f * lunge), ForceMode.VelocityChange);

            // Recoveries are not dispossessions. A difficult touch can also spill.
            if (carrier == null)
            {
                ball.Claim(this);
                return ball.IsOwnedBy(this);
            }

            var approachBonus = Mathf.Lerp(-0.12f, 0.06f, Mathf.Clamp01((facingBall + 1f) * 0.5f));
            var defenderBonus = Role == PlayerRole.Defender ? 0.12f : Role == PlayerRole.Midfielder ? 0.05f : 0f;
            var skillBonus = (defendingStat - 0.6f) * 0.24f;
            var carrierResistance = (carrier.PhysicalStat - 0.5f) * 0.10f +
                                    (carrier.BalanceStat - 0.5f) * 0.10f +
                                    (carrier.DribblingStat - 0.5f) * 0.08f;

            var cover = TackleCover(carrier, ball.Position);
            var shielded = carrier.IsShielding;
            var protection = cover * (shielded ? 0.48f : 0.22f);
            var chance = Mathf.Clamp(
                Mathf.Lerp(0.36f, 0.78f, stamina) + defenderBonus + skillBonus + approachBonus -
                carrierResistance - protection, 0f, 0.9f);

            if ((shielded && cover >= 1f) || Random.value >= chance)
            {
                var toCarrier = Flat(carrier.transform.position - transform.position);
                var challengeFromBehind = Vector3.Dot(carrier.transform.forward, toCarrier.normalized) > 0.15f;
                var foulChance = Mathf.Lerp(0.2f, 0.08f, defendingStat);
                if (IsUserControlled)
                {
                    foulChance *= 0.75f;
                }
                else
                {
                    var ai = GetComponent<SimpleFootballAI>();
                    if (ai != null && ai.TacticPreset == MatchTacticPreset.HighPress)
                        foulChance *= 1.15f;
                }

                if (challengeFromBehind && Random.value < Mathf.Clamp01(foulChance))
                    MatchManager3D.Instance?.AwardFoul(carrier.TeamDirection, carrier.transform.position);
                return false;
            }

            // Offside or a second touch can still stop play. Count a win only if Steal transfers possession.
            ball.Steal(this);
            if (!ball.IsOwnedBy(this))
                return false;
            match?.RecordTackleWon(TeamId);
            return true;
        }

        public float SelectShotTargetX() => ChooseShotTargetX();

        public bool AttemptShot(bool chip = false, bool finesse = false, float? targetXOverride = null,
            float powerCharge01 = 0f, bool lowDriven = false)
        {
            var ball = BallController.Instance;
            var header = CanHeaderBall(ball);
            if ((!header && !CanPlayBall(ball)) || kickLock > 0f)
                return false;
            if (MatchManager3D.Instance != null && MatchManager3D.Instance.IsThrowInTaker(this))
                return false;

            var goalZ = TeamDirection * (PitchBoundary.PitchLength * 0.5f + ball.WorldRadius);
            var targetX = targetXOverride ?? ChooseShotTargetX();
            var flat = new Vector3(targetX - ball.Position.x, 0f, goalZ - ball.Position.z);
            var distance = flat.magnitude;
            if (distance > 44f || distance < 0.1f || !ball.TryBeginKick(this))
                return false;
            flat.Normalize();

            if (header)
                return AttemptHeaderShot(ball, distance, flat, powerCharge01);

            var useLeftFoot = SelectLeftFoot(ball.Position);
            var footAccuracy = useLeftFoot == prefersLeftFoot ? 1f : 0.88f;
            var pressureDistance = NearestOpponentDistance(transform.position);
            // A close marker makes accurate placement harder, even for a skilled shooter.
            var pressureAccuracy = Mathf.Lerp(0.78f, 1f, Mathf.InverseLerp(1.4f, 5f, pressureDistance));
            var accuracy = Mathf.Lerp(0.55f, 0.95f, shootingStat)
                           * Mathf.Clamp01(1.18f - distance * 0.011f)
                           * Mathf.Lerp(0.82f, 1f, stamina)
                           * footAccuracy
                           * pressureAccuracy
                           * Mathf.Lerp(1f, 0.9f, Mathf.Clamp01(powerCharge01))
                           * (finesse && playStyles.Has(PlayerPlayStyle.FinesseShot) ? 1.06f : 1f);
            var error = (1f - Mathf.Min(0.99f, accuracy)) * (0.10f + distance * 0.0035f);
            flat = (flat + Vector3.Cross(Vector3.up, flat) * Random.Range(-error, error)).normalized;

            // Longer shots need more pace. BallController enforces the global speed limit.
            var distancePower = Mathf.Lerp(1f, 1.4f, Mathf.InverseLerp(20f, 44f, distance));
            var power = Mathf.Lerp(15.5f, 26.5f, shootingStat) *
                        Mathf.Lerp(0.92f, 1.07f, Mathf.Clamp01(distance / 36f)) * distancePower *
                        Mathf.Lerp(1f, 1.2f, Mathf.Clamp01(powerCharge01));
            if (chip)
                power *= 0.72f;
            else if (finesse)
                power *= 0.95f;

            var lift = lowDriven ? 0.02f : chip ? 0.5f : finesse ? 0.11f :
                Mathf.Clamp(0.085f + distance * 0.0014f, 0.085f, 0.155f);
            var curve = finesse && !lowDriven
                ? TeamDirection * Mathf.Sign(targetX - ball.Position.x) * (3.5f + shootingStat * 5.5f) *
                  (playStyles.Has(PlayerPlayStyle.FinesseShot) ? 1.14f : 1f)
                : 0f;

            if (curve != 0f)
            {
                curve = ShotFlight.FinesseSpin(curve, flat.z);
                flat = ball.AimFinesse(flat, distance, power, lift, curve);
            }

            motion?.TriggerShot(useLeftFoot, flat, lift, curve, powerCharge01,
                ball.Position.y - transform.position.y);
            ball.Shoot(flat, power, lift, transform, curve);
            kickLock = 0.32f;
            return true;
        }

        internal bool CanHeaderBall(BallController ball)
        {
            if (ball == null || IsGoalkeeper || kickLock > 0f || !ball.CanContest(this))
                return false;

            var delta = ball.Position - transform.position;
            if (delta.y < HeaderContactMinHeight || delta.y > HeaderContactMaxHeight)
                return false;

            delta.y = 0f;
            return delta.sqrMagnitude <= HeaderReach * HeaderReach;
        }

        internal bool AttemptBufferedHeader(float aim, float power) =>
            AttemptShot(targetXOverride: ChooseShotTargetX(aim), powerCharge01: power);

        private bool AttemptHeaderShot(BallController ball, float distance, Vector3 flat, float powerCharge01)
        {
            var pressureDistance = NearestOpponentDistance(transform.position);
            var contact = ball.Position - transform.position;
            var stretch = Mathf.InverseLerp(0.35f, HeaderReach, Flat(contact).magnitude);
            var contactQuality = Mathf.Clamp01(1f - Mathf.Abs(contact.y - 1.8f) * 0.55f - stretch * 0.22f);
            var pressureAccuracy = Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(1.2f, 5f, pressureDistance));
            var accuracy = Mathf.Lerp(0.3f, 0.78f, shootingStat) * contactQuality *
                           pressureAccuracy * Mathf.Lerp(0.82f, 1f, stamina) *
                           Mathf.Lerp(1f, 0.92f, Mathf.Clamp01(powerCharge01)) *
                            (playStyles.Has(PlayerPlayStyle.Aerial) ? 1.06f : 1f);
            var error = (1f - accuracy) * (0.16f + distance * 0.0045f);
            var lateral = Vector3.Cross(Vector3.up, flat).normalized;
            flat = (flat + lateral * Random.Range(-error, error)).normalized;

            var horizontalSpeed = Mathf.Lerp(12.5f, 16f, shootingStat) *
                                  Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(powerCharge01));
            var flightTime = Mathf.Max(0.08f, distance / horizontalSpeed);
            var targetHeight = Mathf.Lerp(0.65f, 1.45f, shootingStat);
            var gravity = Mathf.Max(1f, -Physics.gravity.y);
            var verticalSpeed = (targetHeight - ball.Position.y +
                                 0.5f * gravity * flightTime * flightTime) / flightTime;
            var power = Mathf.Sqrt(horizontalSpeed * horizontalSpeed + verticalSpeed * verticalSpeed);
            var lift = power > 0.01f ? verticalSpeed / power : 0f;

            motion?.TriggerHeader(contact.y, contact, flat);
            ball.Shoot(flat, power, lift, transform, 0f, header: true);
            kickLock = 0.46f;
            return true;
        }

        private float ChooseShotTargetX(float? aimOverride = null)
        {
            var keeperX = 0f;
            var foundKeeper = false;
            foreach (var candidate in Registry)
            {
                if (candidate == null || candidate.TeamDirection == TeamDirection || !candidate.IsGoalkeeper)
                    continue;
                keeperX = candidate.transform.position.x;
                foundKeeper = true;
                break;
            }

            var side = foundKeeper && Mathf.Abs(keeperX) > 0.2f
                ? -Mathf.Sign(keeperX)
                : Mathf.Sign(transform.position.x);
            if (side == 0f)
                side = Random.value < 0.5f ? -1f : 1f;

            // Only the user-controlled player reads directional aim input.
            // CPU shot placement must not change with the human player's movement.
            var aimInput = aimOverride ?? (IsUserControlled
                ? (Application.isMobilePlatform ? mobileMove.x : Input.GetAxisRaw("Horizontal"))
                : 0f);
            return PitchBoundary.ShotTargetX(side, aimInput);
        }
    }
}
