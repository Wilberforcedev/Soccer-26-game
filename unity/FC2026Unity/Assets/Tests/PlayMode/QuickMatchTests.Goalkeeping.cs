using System.Collections;
using System.Linq;
using System.Reflection;
using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed partial class QuickMatchTests
{
    private static IEnumerator CheckQueuedHeader(FootballPlayerController[] players, BallController ball,
        MatchManager3D match)
    {
        var winger = players.Single(p => p.IsUserControlled);
        var runner = players.First(p => p.TeamId == winger.TeamId && p != winger && !p.IsGoalkeeper);
        var direction = winger.TeamDirection;
        match.RegisterPassForOffside(null);
        ball.ResetBall(Vector3.up * 0.15f);
        for (var i = 0; i < players.Length; i++)
        {
            var player = players[i];
            player.GetComponent<SimpleFootballAI>().enabled = false;
            player.Body.linearVelocity = Vector3.zero;
            var depth = player.TeamId == winger.TeamId ? 12f : 49f;
            player.Body.position = new Vector3(-27f + i * 2.5f, 0f, depth * direction);
        }
        // Let previous kick locks expire before creating a new delivery.
        yield return new WaitForSeconds(0.55f);
        winger.transform.position = new Vector3(20f, 0f, 40f * direction);
        runner.transform.position = new Vector3(-3.3f, 0f, 44f * direction);
        // Put the pass within reach before its release delay has elapsed.
        ball.ResetBall(runner.transform.position + Vector3.up * .2f);
        ball.Kick(Vector3.left, 10f, 0f, winger.transform);
        ball.SetIntendedReceiver(runner);
        Assert.That(runner.AttemptPass(false, dinked: true), Is.False);
        Assert.That(runner.AttemptCross(), Is.False);
        Assert.That(runner.AttemptClearance(), Is.False);
        Assert.That(runner.AttemptShot(), Is.False);
        Assert.That(ball.LastKicker, Is.EqualTo(winger.transform));
        Assert.That(ball.IntendedReceiver, Is.EqualTo(runner));

        var spot = runner.transform.position + Vector3.up * 2.2f;
        ball.ResetBall(spot + Vector3.right * 1.6f);
        Assert.That(runner.AttemptShot(), Is.False, "Cannot head a distant ball");
        ball.ResetBall(runner.transform.position + Vector3.up * 1.55f + Vector3.right * 1.6f);
        Assert.That(runner.AttemptShot(), Is.False, "Do not use ground reach on a missed header");
        Assert.That(runner.AttemptPass(false, dinked: true), Is.False);
        Assert.That(runner.AttemptCross(), Is.False);
        Assert.That(runner.AttemptClearance(), Is.False);
        ball.ResetBall(winger.transform.position + Vector3.up * 0.15f);
        ball.ForcePossession(winger);
        Assert.That(winger.AttemptCross(), Is.True);
        Assert.That(ball.IntendedReceiver, Is.EqualTo(runner));

        // Isolate the last few metres of the flight from random crossing error.
        ball.ResetBall(spot + Vector3.right * 2.4f);
        ball.Kick(Vector3.left, 10f, 0f, winger.transform);
        ball.SetIntendedReceiver(runner);
        winger.QueuePass();
        winger.QueueShot();
        Physics.SyncTransforms();
        for (var step = 0; step < Mathf.CeilToInt(0.3f / Time.fixedDeltaTime) && ball.LastKicker == winger.transform; step++)
            yield return new WaitForFixedUpdate();
        Assert.That(ball.LastKicker, Is.EqualTo(runner.transform));
        Assert.That(ball.Owner, Is.Null);
        Assert.That(ball.IntendedReceiver, Is.Null);
        Assert.That(ball.Position.y, Is.GreaterThan(1.7f));
        Assert.That(ball.Velocity.z * direction, Is.Positive);
        Assert.That(runner.IsUserControlled, Is.True);
        Assert.That(players.Count(p => p.IsUserControlled), Is.EqualTo(1));

        // Fix the finish just inside the net, independent of shot accuracy and keeper AI.
        ball.Body.position = new Vector3(0f, 1f, 53f * direction);
        typeof(MatchManager3D).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(match, null);
        Assert.That(match.Goals.Count, Is.EqualTo(2));
        var header = match.Goals[1];
        Assert.That(header.Detail, Is.EqualTo("Header"));
        Assert.That(header.Scorer.Number, Is.EqualTo(runner.ShirtNumber));
        Assert.That(header.Assist.Number, Is.EqualTo(winger.ShirtNumber));
        Assert.That(header.Assist.Name, Is.EqualTo(winger.gameObject.name));
        Assert.That(header.HomeScore, Is.EqualTo(2));
        yield return WaitForLive(match);
    }

    private static void CheckKeeperDistribution(FootballPlayerController[] players, BallController ball)
    {
        foreach (var keeper in players.Where(p => p.IsGoalkeeper))
        {
            var direction = keeper.TeamDirection;
            var active = players.Single(p => p.IsUserControlled);
            var outlet = players.First(p => p.TeamId == keeper.TeamId && !p.IsGoalkeeper && p != active);
            var marker = players.First(p => p.TeamId != keeper.TeamId && !p.IsGoalkeeper);
            var spot = new Vector3(0f, .2f, -47f * direction);
            foreach (var player in players)
            {
                player.transform.position = new Vector3(20f, player.transform.position.y, 0f);
                player.Body.linearVelocity = Vector3.zero;
            }
            keeper.transform.position = new Vector3(0f, keeper.transform.position.y, spot.z);
            outlet.transform.position = new Vector3(-11f, outlet.transform.position.y, -29f * direction);
            marker.transform.position = outlet.transform.position;
            ball.ResetBall(new Vector3(0f, 2.2f, spot.z));
            ball.Kick(Vector3.back * direction, 6f, 0f, outlet.transform);
            ball.SetIntendedReceiver(keeper);
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "No handling a teammate's back pass");

            ball.ResetBall(spot);
            ball.ForcePossession(keeper);
            Assert.That(ball.IsHeldByKeeper, Is.False, "Restart possession stays at the feet");
            var ai = keeper.GetComponent<SimpleFootballAI>();
            ai.enabled = true;
            ai.SendMessage("DistributeFromGoal", ball, SendMessageOptions.RequireReceiver);
            Assert.That(ball.IntendedReceiver, Is.Null, "Avoid the marked outlet");
            Assert.That(ball.Velocity.x, Is.Positive, "Clear toward the free right flank");
            Assert.That(ball.Velocity.z * direction, Is.Positive);

            // Pressure one keeper to trigger a lofted pass and leave the other free to play along the ground.
            var pressed = direction < 0;
            marker.transform.position = pressed
                ? new Vector3(3f, marker.transform.position.y, spot.z)
                : new Vector3(20f, marker.transform.position.y, 0f);
            ball.ResetBall(spot);
            ball.Claim(keeper);
            var motion = keeper.GetComponent<FootballMotionAnimator>();
            motion.SendMessage("UpdatePose", 1f, SendMessageOptions.RequireReceiver);
            var height = ball.Body.position.y;
            Assert.That(height, Is.GreaterThan(1f));
            var steps = 0;
            while (ball.IsHeldByKeeper && steps < Mathf.CeilToInt(1f / Time.fixedDeltaTime))
            {
                steps++;
                ai.SendMessage("DistributeFromGoal", ball, SendMessageOptions.RequireReceiver);
                motion.SendMessage("UpdatePose", Time.fixedDeltaTime, SendMessageOptions.RequireReceiver);
                Assert.That(ball.Body.position.y, Is.LessThan(height), "The gloves must not recapture the drop");
                height = ball.Body.position.y;
            }
            Assert.That(steps * Time.fixedDeltaTime, Is.InRange(0.4f, 0.7f));
            Assert.That(ball.IsHeldByKeeper, Is.False);
            Assert.That(height, Is.EqualTo(0.115f).Within(0.01f));
            Assert.That(ball.IntendedReceiver, Is.EqualTo(outlet));
            if (pressed)
                Assert.That(ball.Velocity.y, Is.GreaterThan(3f), "Lift the pass under pressure");
            else
                Assert.That(ball.Velocity.y, Is.LessThan(1f), "Use the ground when unpressured");
            ball.transform.position = new Vector3(-11f, .2f, outlet.transform.position.z);
            ball.Body.linearVelocity = Vector3.forward * (5f * direction);
            ball.Claim(outlet);
            Assert.That(ball.Owner, Is.EqualTo(outlet));
            Assert.That(FootballPlayerController.ActiveUserPlayer,
                Is.EqualTo(keeper.TeamId == active.TeamId ? outlet : active));
        }
    }

    private static void CheckKeeperSaves(FootballPlayerController[] players, BallController ball)
    {
        foreach (var keeper in players.Where(p => p.IsGoalkeeper))
        {
            var direction = keeper.TeamDirection;
            ball.ResetBall(new Vector3(0f, 2.2f, -36f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.True, "Penalty-area line");
            ball.ResetBall(new Vector3(0f, 2.2f, -35.95f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.True, "Ball overlaps line");
            ball.ResetBall(new Vector3(20.26f, 2.2f, -35.90f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Ball clear of box corner");
            ball.ResetBall(new Vector3(0f, 2.2f, -35f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Outside penalty area");
            ball.ResetBall(new Vector3(21f, 2.2f, -49f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Beyond side of box");
            ball.ResetBall(new Vector3(0f, 2.2f, 49f * direction));
            Assert.That(ball.CanBeControlledBy(keeper), Is.False, "Opposite penalty area");

            // Aiming at the far post should leave room for the bend at either end.
            ball.ResetBall(new Vector3(0f, .14f, -32.5f * direction));
            var target = new Vector3(2.8f, 0f, -(20f + ball.WorldRadius) * direction);
            var spin = -7f * direction;
            var aim = ball.AimFinesse(target.normalized, target.magnitude, 24f, .11f, spin);
            Assert.That(aim.x, Is.LessThan(target.normalized.x));
            ball.Kick(aim, 24f, .11f, curve: spin);
            Assert.That(ball.ReadFlight().TryAtGoal(-direction, out var goal), Is.True);
            Assert.That(goal.x, Is.EqualTo(2.8f).Within(.1f));

            // Start a dive, then deliver a reachable shot before the action timer expires.
            var ai = keeper.GetComponent<SimpleFootballAI>();
            var previousPosition = keeper.transform.position;
            keeper.transform.position = new Vector3(0f, previousPosition.y, -50f * direction);
            ai.enabled = true;
            ball.ResetBall(new Vector3(2.5f, .2f, -44f * direction));
            ball.Body.linearVelocity = Vector3.back * (direction * 20f);
            ai.SendMessage("UpdateGoalkeeper", ball, SendMessageOptions.RequireReceiver);
            var motion = keeper.GetComponent<FootballMotionAnimator>();
            Assert.That(motion.IsDiving, Is.True, "Commit to a reachable shot");
            motion.SendMessage("UpdatePose", 0.3f, SendMessageOptions.RequireReceiver);
            var rig = keeper.GetComponent<ProceduralHumanoidRig>();
            var glove = direction > 0 ? rig.RightHand : rig.LeftHand;
            Assert.That(glove.position.x, Is.GreaterThan(keeper.transform.position.x + 0.8f));
            ball.ResetBall(new Vector3(1.2f, .2f, -50f * direction));
            ball.Body.linearVelocity = Vector3.back * (direction * 6f);
            ai.SendMessage("UpdateGoalkeeper", ball, SendMessageOptions.RequireReceiver);
            Assert.That(ball.Owner, Is.EqualTo(keeper), "Diving must not disable saves");
            Assert.That(ball.IsHeldByKeeper, Is.True);
            var attacker = players.First(p => p.TeamId != keeper.TeamId && !p.IsGoalkeeper);
            ball.Steal(attacker);
            ball.Claim(attacker);
            Assert.That(ball.Owner, Is.EqualTo(keeper));
            // Follow the glove midpoint through the landing. The ball can drift even when ownership is correct.
            foreach (var step in new[] { 0.05f, 0.25f, 0.4f })
            {
                motion.SendMessage("UpdatePose", step, SendMessageOptions.RequireReceiver);
                var centre = (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
                Assert.That(Vector3.Distance(ball.Body.position, centre), Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(rig.LeftHand.position, rig.RightHand.position),
                    Is.EqualTo(0.33f).Within(0.015f));
            }
            ball.Kick(Vector3.forward * direction, 12f, 0f, keeper.transform);
            Assert.That(ball.IsHeldByKeeper, Is.False);
            Assert.That(ball.Body.detectCollisions && ball.Body.useGravity, Is.True);
            Assert.That(ball.Body.position.y, Is.LessThan(0.15f));
            Assert.That(ball.Velocity.z * direction, Is.Positive);
            ai.enabled = false;
            keeper.transform.position = previousPosition;

            // Above 24 m/s the low shot must spill regardless of keeper rating.
            foreach (var side in new[] { -1, 1 })
                foreach (var lateralSpeed in new[] { -4f, 4f })
                {
                    ball.ResetBall(new Vector3(2f * side, 0.2f, -50f * direction));
                    ball.Body.linearVelocity = new Vector3(lateralSpeed, 0f, -26f * direction);
                    ball.Claim(keeper);
                    Assert.That(ball.Owner, Is.Null);
                    Assert.That(ball.LastKicker, Is.EqualTo(keeper.transform));
                    Assert.That(ball.IsHeldByKeeper, Is.False);
                    Assert.That(ball.Velocity.x * side, Is.Positive, "Spill must go wide");
                    Assert.That(ball.Velocity.z * direction, Is.Positive, "Spill must travel upfield");
                    Assert.That(ball.IsFree, Is.False, "Prevent immediate reclaim");
                }
        }
    }
}
