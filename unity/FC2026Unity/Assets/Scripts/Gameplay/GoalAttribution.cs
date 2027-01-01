#nullable enable
using System;

namespace FC2026.Gameplay
{
    // Physical last touch remains authoritative for restarts. Scoring also needs
    // to remember the deliberate play before an incidental block or keeper spill.
    internal sealed class GoalAttribution<T> where T : class
    {
        private readonly Func<T, int> team;
        private T? passer;
        private T? receiver;
        private T? shooter;
        private bool onTarget;
        private string detail = "";

        internal GoalAttribution(Func<T, int> team) => this.team = team;

        internal void Reset()
        {
            passer = receiver = shooter = null;
            onTarget = false;
            detail = "";
        }

        internal void Pass(T sender)
        {
            Reset();
            passer = sender;
        }

        // The first teammate actually reached gets the assist link, even for
        // an untargeted cross. Another player touching it breaks that link.
        internal void Contact(T player)
        {
            if (passer == null || shooter != null)
                return;
            if (player == passer || team(player) != team(passer) ||
                (receiver != null && receiver != player))
                Reset();
            else
                receiver = player;
        }

        internal void Control(T player)
        {
            if (shooter != null)
                Reset();  // A rebound is not a pass.
            Contact(player);
        }

        internal void Shot(T player, bool aimedAtGoal, string description)
        {
            Control(player);  // A first-time header may bypass possession entirely.
            shooter = player;
            onTarget = aimedAtGoal;
            detail = description;
        }

        internal void FrameContact()
        {
            // Break a cross rebounding off the frame, but keep a shot that
            // glances in off the post or a keeper until the next deliberate play.
            if (shooter == null)
                Reset();
        }

        internal (T? scorer, T? assist, string detail) Credit(int teamId, T? lastTouch)
        {
            // An on-target shot keeps its scorer through a deflection. An off-target one follows the last touch.
            var scorer = onTarget && shooter != null && team(shooter) == teamId ? shooter : lastTouch;
            if (scorer == null || team(scorer) != teamId)
                return (scorer, null, "");
            return (scorer, scorer == receiver ? passer : null, scorer == shooter ? detail : "");
        }
    }
}
