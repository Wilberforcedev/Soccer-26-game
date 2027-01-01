using System.Collections.Generic;
using UnityEngine;

namespace FC2026
{
    public static class ArenaTargets
    {
        public static FootballerController PassReceiver(IReadOnlyList<FootballerController> team,
            FootballerController passer, Vector2 stick)
        {
            var aim = new Vector3(stick.x, 0f, stick.y).normalized;
            FootballerController best = null;
            var bestScore = float.NegativeInfinity;

            foreach (var player in team)
            {
                if (player == null || player == passer)
                    continue;

                var offset = player.transform.position - passer.transform.position;
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance < 1f || distance > 35f)
                    continue;

                // A directed pass favours the lane under the stick. With no
                // direction, choose a short outlet, preferring forward runs.
                var alignment = stick.sqrMagnitude > .01f
                    ? Vector3.Dot(aim, offset / distance)
                    : .25f * offset.z / distance;
                var score = alignment - distance / 45f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = player;
                }
            }
            return best;
        }

        public static FootballerController ClosestOutfielder(IReadOnlyList<FootballerController> team,
            Vector3 ball, FootballerController exclude = null)
        {
            FootballerController nearest = null;
            var shortest = float.PositiveInfinity;
            foreach (var player in team)
            {
                // Manual switching and the defending AI share this search. The keeper
                // stays in goal even when closest to a loose ball.
                if (player == null || player == exclude || player.Player.isGoalkeeper)
                    continue;

                var offset = player.transform.position - ball;
                float distance = offset.x * offset.x + offset.z * offset.z;
                if (distance < shortest)
                {
                    nearest = player;
                    shortest = distance;
                }
            }
            return nearest;
        }

        public static Vector3 ShotTarget(float horizontalAim, bool home)
        {
            float corner = ArenaBoundary.GoalHalfWidth - ArenaBoundary.BallRadius - .25f;
            return new Vector3(Mathf.Clamp(horizontalAim, -1f, 1f) * corner, 0f,
                home ? ArenaBoundary.HalfLength : -ArenaBoundary.HalfLength);
        }
    }
}
