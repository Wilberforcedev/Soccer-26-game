using System;
using UnityEngine;

namespace FC2026
{
    // Resolve the last physics step before MatchManager advances the clock.
    [DefaultExecutionOrder(-20)]
    public sealed class ArenaPlayController : MonoBehaviour
    {
        private MatchManager match;
        private BallController ball;
        private Vector3 lastBallPosition;
        private MatchCameraController broadcast;
        private TacticalAI presser;
        private float messageUntil;
        private string message;

        public FootballerController[] Home { get; private set; }
        public FootballerController[] Away { get; private set; }
        public FootballerController Controlled { get; private set; }
        public MobileInputController Controls { get; private set; }
        public Camera MatchCamera { get; private set; }
        public string Notice => Time.time < messageUntil ? message : string.Empty;
        public event Action<ArenaExit> BallExited;

        public void Initialize(MatchManager manager, BallController matchBall, FootballerController[] home,
            FootballerController[] away, MatchCameraController cameraRig)
        {
            match = manager;
            ball = matchBall;
            broadcast = cameraRig;
            MatchCamera = broadcast.GetComponent<Camera>();
            Home = home;
            Away = away;
            Controls = gameObject.AddComponent<MobileInputController>();
            Controls.PassPressed += Pass;
            Controls.ShootPressed += Shoot;
            Controls.SwitchPlayerPressed += SwitchPlayer;
        }

        public void Kickoff(FootballerController taker)
        {
            lastBallPosition = new Vector3(0f, ArenaBoundary.GroundY + ArenaBoundary.BallRadius + .01f, 0f);
            ball.ResetAt(lastBallPosition);
            Select(taker);
        }

        private void Select(FootballerController player)
        {
            if (Controlled != null)
                Controlled.Initialize(Controlled.Player);
            Controlled = player;
            if (player == null)
                return;

            player.Initialize(player.Player, Controls);
            broadcast.SetFollowTarget(player.transform);
        }

        private void SwitchPlayer()
        {
            if (match.State != MatchState.Playing)
                return;

            var nearest = ArenaTargets.ClosestOutfielder(Home, ball.Position);
            if (nearest == Controlled)
                nearest = ArenaTargets.ClosestOutfielder(Home, ball.Position, Controlled);
            if (nearest != null)
                Select(nearest);
        }

        private bool ReadyToKick()
        {
            if (match.State != MatchState.Playing || Controlled == null)
                return false;
            if (Controlled.CanKick(ball))
                return true;
            if (!Controlled.CanControlBall(ball))
                Show("Move closer to the ball");
            return false;
        }

        private void Pass()
        {
            if (!ReadyToKick())
                return;

            var receiver = ArenaTargets.PassReceiver(Home, Controlled, Controls.Move);
            if (receiver == null)
            {
                Show("No teammate in range");
                return;
            }

            // Control switches as soon as the pass leaves the foot. The receiver may
            // still be too far from the ball for the next kick.
            Controlled.Pass(ball, receiver.transform.position);
            Select(receiver);
        }

        private void Shoot()
        {
            if (ReadyToKick())
                Controlled.Shoot(ball, ArenaTargets.ShotTarget(Controls.Move.x, true));
        }

        private void Show(string text)
        {
            message = text;
            messageUntil = Time.time + 1.6f;
        }

        private void Update()
        {
            // A goal can cross on the final physics step before a whistle.
            if (match != null && match.State == MatchState.Playing)
                CheckBoundary();
        }

        private bool CheckBoundary()
        {
            var current = ball.Position;
            var result = ArenaBoundary.Classify(lastBallPosition, current);
            lastBallPosition = current;
            if (result == ArenaExit.None)
                return false;

            Show(result switch
            {
                ArenaExit.HomeGoal => "GOAL!",
                ArenaExit.AwayGoal => "Away goal",
                _ => "Out of play"
            });
            BallExited?.Invoke(result);
            return true;
        }

        private void FixedUpdate()
        {
            if (match == null || match.State != MatchState.Playing || CheckBoundary())
                return;

            var current = ball.Position;
            var defender = ArenaTargets.ClosestOutfielder(Away, current);
            if (defender != null)
            {
                var next = defender.GetComponent<TacticalAI>();
                // Only one defender should chase at a time. Release the old presser when
                // the nearest outfielder changes.
                if (presser != next)
                {
                    if (presser != null)
                        presser.ChaseBall = false;
                    presser = next;
                    presser.ChaseBall = true;
                }

                if (defender.CanKick(ball) && IsCloser(defender, Controlled, current))
                {
                    float side = current.x > 0f ? -.7f : .7f;
                    defender.Shoot(ball, ArenaTargets.ShotTarget(side, false));
                    return;
                }
            }
            if (Controlled != null)
                Controlled.Dribble(ball);
        }

        private static bool IsCloser(FootballerController challenger, FootballerController carrier, Vector3 point) =>
            carrier == null || (challenger.transform.position - point).sqrMagnitude <
                               (carrier.transform.position - point).sqrMagnitude;
    }
}
