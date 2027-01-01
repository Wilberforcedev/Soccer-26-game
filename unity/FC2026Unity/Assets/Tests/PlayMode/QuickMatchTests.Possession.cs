using System.Linq;
using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed partial class QuickMatchTests
{
    private static void CheckTackling(FootballPlayerController[] players, BallController ball,
        MatchManager3D match)
    {
        var carrier = players.Single(p => p.IsUserControlled);
        var defenders = players.Where(p => p.TeamId != carrier.TeamId && !p.IsGoalkeeper &&
                                           p.TackleCooldown <= 0f).ToArray();
        var defender = defenders[0];
        var wins = match.GetTacklesWon(defender.TeamId);
        defender.transform.position = Vector3.zero;
        defender.transform.rotation = Quaternion.identity;
        defender.Body.linearVelocity = Vector3.zero;
        ball.ResetBall(new Vector3(0f, .2f, 1.3f));
        ball.ForcePossession(defenders[1]);
        Assert.That(defender.AttemptTackle(), Is.False, "Do not lunge at a teammate");
        ball.ResetBall(new Vector3(0f, .2f, -1.3f));
        Assert.That(defender.AttemptTackle(), Is.False, "Turn before reaching behind");
        ball.ResetBall(new Vector3(0f, 2f, 1.3f));
        Assert.That(defender.AttemptTackle(), Is.False, "High delivery");
        Assert.That(defender.TackleCooldown, Is.Zero, "No recovery for invalid inputs");
        ball.ResetBall(new Vector3(0f, .2f, 1.3f));
        Assert.That(defender.AttemptTackle(), Is.True);
        Assert.That(ball.Owner, Is.EqualTo(defender));
        Assert.That(defender.TackleCooldown, Is.Positive);
        Assert.That(match.GetTacklesWon(defender.TeamId), Is.EqualTo(wins), "Recovery is not a tackle win");

        foreach (var opponent in players.Where(p => p.TeamId != carrier.TeamId))
            opponent.transform.position = new Vector3(15f, 0f, 15f);
        var challenger = defenders[1];
        challenger.transform.position = Vector3.back;
        challenger.transform.rotation = Quaternion.identity;
        challenger.Body.linearVelocity = Vector3.zero;
        carrier.transform.position = Vector3.zero;
        carrier.transform.rotation = Quaternion.identity;
        ball.ResetBall(new Vector3(0f, .2f, .58f));
        ball.ForcePossession(carrier);
        carrier.SetMobileShieldHeld(true);
        Physics.SyncTransforms();
        var ai = challenger.GetComponent<SimpleFootballAI>();
        ai.enabled = true;
        ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(Mathf.Abs(challenger.Body.linearVelocity.x), Is.Positive, "Step around the shield");
        Assert.That(challenger.TackleCooldown, Is.Zero);
        Assert.That(challenger.AttemptTackle(), Is.False, "Cannot reach straight through a shield");
        Assert.That(ball.Owner, Is.EqualTo(carrier));
        Assert.That(match.GetTacklesWon(challenger.TeamId), Is.EqualTo(wins));
        carrier.SetMobileShieldHeld(false);

        ball.ForcePossession(challenger);
        challenger.transform.position = Vector3.forward * 2f;
        ball.Body.position = new Vector3(0.55f, 0.12f, 2f);
        carrier.Body.linearVelocity = Vector3.zero;
        var motion = carrier.GetComponent<FootballMotionAnimator>();
        var rig = carrier.GetComponent<ProceduralHumanoidRig>();
        motion.SendMessage("UpdatePose", 3f, SendMessageOptions.RequireReceiver);
        var rest = rig.VisualRoot.localPosition.y;
        carrier.SetMobileJockeyHeld(true);
        Assert.That(carrier.IsJockeying, Is.True);
        motion.SendMessage("UpdatePose", 0.2f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.VisualRoot.localPosition.y, Is.LessThan(rest - 0.05f));
        Assert.That(Vector3.Distance(rig.LeftFoot.position, rig.RightFoot.position), Is.GreaterThan(0.35f));
        foreach (var side in new[] { -1, 1 })
        {
            carrier.Body.linearVelocity = carrier.transform.right * (4f * side);
            for (var step = 0; step < 24; step++)
            {
                motion.SendMessage("UpdatePose", 0.025f, SendMessageOptions.RequireReceiver);
                // Use signed separation along the player's right axis. Distance alone would miss crossed feet.
                var gap = Vector3.Dot(rig.RightFoot.position - rig.LeftFoot.position, carrier.transform.right);
                Assert.That(gap, Is.GreaterThan(0.1f), "Keep the boots apart during a defensive shuffle");
            }
        }
        carrier.Body.linearVelocity = Vector3.zero;
        ball.ForcePossession(carrier);
        Assert.That(carrier.IsJockeying, Is.False);
        motion.SendMessage("UpdatePose", 0.2f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.VisualRoot.localPosition.y, Is.EqualTo(rest).Within(0.02f));
        carrier.SetMobileJockeyHeld(false);
    }

    private static void CheckDribbling(FootballPlayerController[] players, BallController ball)
    {
        var carrier = players.Single(p => p.IsUserControlled);
        var opponents = players.Where(p => p.TeamId != carrier.TeamId).ToArray();
        carrier.transform.position = new Vector3(0f, carrier.transform.position.y, 0f);
        carrier.transform.rotation = Quaternion.identity;
        foreach (var opponent in opponents)
            opponent.transform.position = new Vector3(12f, opponent.transform.position.y, 0f);
        // A waist-high delivery avoids the random ground-ball miscontrol branch.
        ball.ResetBall(new Vector3(0f, .75f, .5f));
        Physics.SyncTransforms();
        carrier.Body.linearVelocity = Vector3.forward * 6f;
        ball.Body.linearVelocity = Vector3.back * 19f;
        ball.Claim(carrier);
        Assert.That(ball.Owner, Is.EqualTo(carrier));
        Assert.That((ball.Velocity - carrier.Body.linearVelocity).magnitude, Is.LessThanOrEqualTo(3.21f));

        // Start each comparison with the ball at the normal 72 cm carry distance.
        ball.Body.position = new Vector3(0f, .12f, .72f);
        carrier.Body.linearVelocity = Vector3.forward * 9f;
        ball.Body.linearVelocity = carrier.Body.linearVelocity;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Velocity.z, Is.GreaterThan(9f), "Sprint touch should roll ahead");

        carrier.Body.linearVelocity = Vector3.right * 6f;
        ball.Body.linearVelocity = carrier.Body.linearVelocity;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Velocity.z, Is.Negative, "A sharp cut should shorten the touch");

        carrier.Body.linearVelocity = Vector3.zero;
        var motion = carrier.GetComponent<FootballMotionAnimator>();
        var rig = carrier.GetComponent<ProceduralHumanoidRig>();
        motion.SendMessage("UpdatePose", 3f, SendMessageOptions.RequireReceiver);
        var restHeight = rig.VisualRoot.localPosition.y;
        carrier.SetMobileShieldHeld(true);
        foreach (var side in new[] { -1, 1 })
        {
            opponents[0].Body.position = new Vector3(side * 1.5f, 0f, 0f);
            ball.Body.linearVelocity = Vector3.zero;
            ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
            Assert.That(ball.Velocity.x * side, Is.Negative, "Protect the ball on the far foot");
            motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
            Assert.That(rig.VisualRoot.localPosition.y, Is.LessThan(restHeight - 0.05f));
            Assert.That((rig.Chest.localRotation * Vector3.forward).x * side, Is.GreaterThan(0.2f));
            Assert.That((rig.LeftFoot.position.z - rig.RightFoot.position.z) * side,
                Is.GreaterThan(0.16f), "Plant the far boot ahead of the near boot");
        }
        // The loop leaves the first defender on the right. Mirror that position to balance the pressure.
        opponents[1].Body.position = new Vector3(-1.5f, 0f, 0f);
        ball.Body.linearVelocity = Vector3.zero;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Velocity.x, Is.EqualTo(0f).Within(.001f), "Balanced pressure keeps the ball central");
        motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.LeftFoot.position.z, Is.EqualTo(rig.RightFoot.position.z).Within(0.02f));

        var centre = carrier.Body.position;
        foreach (var side in new[] { -1, 1 })
        {
            // Running parallel to the line, with the defender on the inside.
            carrier.Body.position = new Vector3(33.9f * side, centre.y, 0f);
            opponents[0].Body.position = new Vector3(32.4f * side, centre.y, 0f);
            ball.Body.position = new Vector3(33.9f * side, .12f, .72f);
            ball.Body.linearVelocity = Vector3.zero;
            ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
            Assert.That(ball.Velocity.x, Is.EqualTo(0f).Within(0.001f), "Avoid an automatic touch out of play");
        }
        carrier.Body.position = centre;
        carrier.SetMobileShieldHeld(false);
        motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
        Assert.That(rig.VisualRoot.localPosition.y, Is.EqualTo(restHeight).Within(0.02f));

        ball.Body.position = new Vector3(3f, .12f, 0f);
        ball.Body.linearVelocity = Vector3.right * 8f;
        ball.SendMessage("UpdateDribble", SendMessageOptions.RequireReceiver);
        Assert.That(ball.Owner, Is.Null, "A deflection beyond reach must break possession");
        Assert.That(ball.Velocity.x, Is.EqualTo(8f).Within(.001f), "Keep the loose ball moving");
    }

    private static void CheckInterceptionAndCover(FootballPlayerController[] players,
        BallController ball, int direction)
    {
        var team = players.Where(p => p.TeamDirection == direction && !p.IsGoalkeeper).ToArray();
        var defenders = team.Where(p => p.Role == PlayerRole.Defender && !p.IsUserControlled).ToArray();
        var interceptor = defenders[0];
        var marker = defenders[1];
        var trailing = team.First(p => p != interceptor && p != marker && !p.IsUserControlled);
        var runner = players.First(p => p.TeamDirection != direction && !p.IsGoalkeeper);
        foreach (var mate in team)
        {
            mate.transform.position = new Vector3(25f, mate.transform.position.y, 15f * direction);
            mate.Body.linearVelocity = Vector3.zero;
        }

        // The closest player is behind the pass and cannot catch it.
        trailing.transform.position = new Vector3(0f, trailing.transform.position.y, 2.5f * direction);
        interceptor.transform.position = new Vector3(0f, interceptor.transform.position.y, -10f * direction);
        marker.transform.position = new Vector3(0f, marker.transform.position.y, -15f * direction);
        runner.transform.position = new Vector3(-3f, runner.transform.position.y, -16f * direction);
        runner.Body.linearVelocity = Vector3.right * 7f;
        ball.ResetBall(new Vector3(0f, .2f, 0f));
        ball.Body.linearVelocity = Vector3.back * (16f * direction);
        ball.SetIntendedReceiver(runner);

        foreach (var defender in new[] { interceptor, marker })
        {
            var ai = defender.GetComponent<SimpleFootballAI>();
            ai.enabled = true;
            ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        }
        Assert.That(interceptor.Body.linearVelocity.z * direction, Is.Positive,
            "The defender ahead of the pass should step out to intercept");
        Assert.That(marker.Body.linearVelocity.x, Is.Positive,
            "The covering defender should anticipate the runner crossing to the right");
        Assert.That(marker.Body.linearVelocity.z * direction, Is.Negative,
            "Cover should stay goal-side instead of chasing the same pass");

        // Identical closing momentum gives both players a zero arrival estimate.
        // Keep the rebound above their reach while checking the movement decision.
        ball.ResetBall(new Vector3(0f, 3f, 35.4f * direction));
        var tied = new[] { interceptor, marker };
        foreach (var defender in tied)
        {
            defender.transform.position = new Vector3(0f, defender.transform.position.y, 35f * direction);
            defender.Body.linearVelocity = Vector3.forward * (3f * direction);
        }
        foreach (var defender in tied)
            defender.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(tied.Count(p => p.Body.linearVelocity.z * direction > 3f), Is.EqualTo(1),
            "Exactly one defender should accelerate toward a tied rebound");
    }
}
