using System.Collections;
using System.Linq;
using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed partial class QuickMatchTests
{
    private static void CheckReceptionPose(FootballPlayerController receiver, BallController ball)
    {
        var motion = receiver.GetComponent<FootballMotionAnimator>();
        var rig = receiver.GetComponent<ProceduralHumanoidRig>();
        var root = receiver.transform;
        var previous = receiver.Body.linearVelocity;
        receiver.Body.linearVelocity = Vector3.zero;
        motion.SendMessage("UpdatePose", 3f, SendMessageOptions.RequireReceiver);
        foreach (var side in new[] { -1, 1 })
            foreach (var height in new[] { 0.2f, 1f })
            {
                var foot = side < 0 ? rig.LeftFoot : rig.RightFoot;
                var support = side < 0 ? rig.RightFoot : rig.LeftFoot;
                ball.ResetBall(root.TransformPoint(new Vector3(side * 0.26f, height, 0.46f)));
                ball.Body.linearVelocity = -root.forward * 5f;
                ball.Claim(receiver);
                Assert.That(ball.Owner, Is.EqualTo(receiver));
                motion.SendMessage("UpdatePose", 0.02f, SendMessageOptions.RequireReceiver);
                var raised = root.InverseTransformPoint(foot.position);
                Assert.That(raised.z, Is.GreaterThan(0.14f));
                Assert.That(raised.y, Is.InRange(height < 0.5f ? 0.1f : 0.4f, height < 0.5f ? 0.3f : 0.7f));
                Assert.That(root.InverseTransformPoint(support.position).y, Is.LessThan(0.12f));
                motion.SendMessage("UpdatePose", 0.35f, SendMessageOptions.RequireReceiver);
                Assert.That(root.InverseTransformPoint(foot.position).y, Is.LessThan(0.12f));
            }
        receiver.Body.linearVelocity = previous;
    }

    private static void CheckReceiverControl(FootballPlayerController[] players, BallController ball)
    {
        var passer = players.Single(p => p.IsUserControlled);
        var teammates = players.Where(p => p.TeamId == passer.TeamId && !p.IsGoalkeeper && p != passer).ToArray();
        var receiver = teammates[0];
        var other = teammates[1];
        var spot = new Vector3(0f, 0.2f, -10f * passer.TeamDirection);
        receiver.transform.position = new Vector3(0f, receiver.transform.position.y, spot.z);
        other.transform.position = new Vector3(3f, other.transform.position.y, spot.z);

        CheckReceptionPose(receiver, ball);

        // A different teammate picking up a deflected pass must not force a switch.
        ball.ResetBall(spot);
        ball.Kick(Vector3.right, 5f, 0f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        passer.QueueThroughBall();
        ball.Claim(other);
        Assert.That(ball.Owner, Is.EqualTo(other));
        Assert.That(passer.IsUserControlled, Is.True);

        ball.ResetBall(spot);
        ball.Kick(Vector3.forward * passer.TeamDirection, 5f, 0f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        receiver.GetComponent<SimpleFootballAI>().enabled = true;
        passer.transform.position = new Vector3(0f, passer.transform.position.y, spot.z - 8f * passer.TeamDirection);
        foreach (var opponent in players.Where(p => p.TeamId != passer.TeamId))
            opponent.transform.position = new Vector3(-7f, opponent.transform.position.y, spot.z);
        ball.Claim(receiver);
        Assert.That(ball.Owner, Is.EqualTo(receiver));
        Assert.That(FootballPlayerController.ActiveUserPlayer, Is.EqualTo(receiver));
        Assert.That(players.Count(p => p.IsUserControlled), Is.EqualTo(1));
        Assert.That(receiver.GetComponent<SimpleFootballAI>().enabled, Is.False);
        Assert.That(passer.GetComponent<SimpleFootballAI>().enabled, Is.True);

        passer.Body.linearVelocity = Vector3.zero;
        passer.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(passer.Body.linearVelocity.x, Is.Positive, "Offer a return pass on the unmarked right side");

        // Lead a moving loose ball instead of choosing the player behind it.
        ball.ResetBall(spot);
        foreach (var mate in players.Where(p => p.TeamId == receiver.TeamId && p != receiver))
            mate.transform.position = new Vector3(-15f, mate.transform.position.y, spot.z);
        passer.transform.position = new Vector3(-0.5f, passer.transform.position.y, spot.z);
        other.transform.position = new Vector3(3f, other.transform.position.y, spot.z);
        ball.Body.linearVelocity = Vector3.right * 12f;
        Assert.That(receiver.SwitchToNearestTeammate(), Is.EqualTo(other));

        // Give the receiving player one legal forward outlet. A later ground-pass
        // command supersedes an earlier lob before the ball reaches their feet.
        foreach (var mate in players.Where(p => p.TeamId == receiver.TeamId && p != receiver && p != passer))
            mate.transform.position = new Vector3(-30f, mate.transform.position.y, spot.z - 20f * receiver.TeamDirection);
        receiver.transform.position = new Vector3(0f, receiver.transform.position.y, spot.z);
        passer.transform.position = new Vector3(0f, passer.transform.position.y, spot.z + 7f * receiver.TeamDirection);
        passer.Body.linearVelocity = Vector3.zero;
        // All opponents are behind the outlet, but it is still in its own half.
        foreach (var opponent in players.Where(p => p.TeamId != passer.TeamId))
            opponent.transform.position = new Vector3(-7f, opponent.transform.position.y, -20f * passer.TeamDirection);
        ball.ResetBall(spot);
        ball.Kick(Vector3.forward * other.TeamDirection, 5f, 0f, other.transform);
        ball.SetIntendedReceiver(receiver);
        other.QueueLoftedPass();
        other.QueueChipShot();
        other.QueuePass();
        ball.Claim(receiver);
        Assert.That(receiver.IsUserControlled, Is.True);
        Assert.That(ball.Owner, Is.Null, "The receiver should play the ball immediately");
        Assert.That(ball.LastKicker, Is.EqualTo(receiver.transform));
        Assert.That(ball.IntendedReceiver, Is.EqualTo(passer));
        Assert.That(ball.Velocity.y, Is.InRange(0f, 1f), "Only the final ground pass should fire");

        // Use a fresh shooter for each delivery so the previous kick lock cannot expire early.
        var supplier = receiver;
        var finishSpot = new Vector3(0f, .2f, 40f * receiver.TeamDirection);
        for (var i = 0; i < 4; i++)
        {
            var shooter = teammates[i + 2];
            shooter.transform.position = new Vector3(0f, shooter.transform.position.y, finishSpot.z);
            ball.ResetBall(finishSpot);
            ball.Kick(Vector3.right, 5f, 0f, supplier.transform);
            ball.SetIntendedReceiver(shooter);
            // Queue both commands before the catch. The receiver must execute the later shot on the first touch.
            supplier.QueuePass();
            switch (i)
            {
                case 0:
                    supplier.QueueLowDrivenShot();
                    break;
                case 1:
                    supplier.QueueChipShot();
                    break;
                case 2:
                    supplier.QueueFinesseShot();
                    break;
                default:
                    supplier.QueueShot();
                    break;
            }
            ball.Claim(shooter);
            Assert.That(shooter.IsUserControlled, Is.True);
            Assert.That(ball.Owner, Is.Null);
            Assert.That(ball.LastKicker, Is.EqualTo(shooter.transform));
            Assert.That(ball.IntendedReceiver, Is.Null, "The shot replaces the pass");
            Assert.That(ball.Velocity.z * shooter.TeamDirection, Is.Positive);
            var lift = ball.Velocity.y / ball.Speed;
            if (i == 0)
                Assert.That(lift, Is.EqualTo(.02f).Within(.001f));
            if (i == 1)
                Assert.That(lift, Is.EqualTo(.5f).Within(.001f));
            if (i == 2)
                Assert.That(Mathf.Abs(ball.Body.angularVelocity.y), Is.Positive);
            if (i == 3)
                Assert.That(lift, Is.InRange(.09f, .12f));
            supplier = shooter;
        }
    }

    private static IEnumerator CheckPassDeflections(FootballPlayerController[] players,
        BallController ball, FootballPlayerController passer, FootballPlayerController lastCpuKicker)
    {
        var steps = Mathf.CeilToInt(.12f / Time.fixedDeltaTime);
        var receiver = players.First(p => p.TeamId == passer.TeamId && p != passer && !p.IsGoalkeeper);
        var blocker = players.First(p => p.TeamId != passer.TeamId && !p.IsGoalkeeper && p != lastCpuKicker);

        // Keep the ball away from the kickoff formation and use actual physics contacts.
        ball.ResetBall(new Vector3(30f, .16f, -4f));
        ball.Kick(Vector3.forward, 12f, -.15f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        for (var step = 0; step < steps; step++)
            yield return new WaitForFixedUpdate();
        Assert.That(ball.IntendedReceiver, Is.EqualTo(receiver), "A bounce keeps the pass active");
        Assert.That(ball.IsFree, Is.False, "The normal reclaim delay is still active");
        var receiverStart = receiver.transform.position;
        var blockerStart = blocker.transform.position;
        var passerStart = passer.transform.position;
        var runnerVelocity = receiver.Body.linearVelocity;
        ball.Body.linearVelocity = Vector3.forward * 16f;
        receiver.transform.position = ball.Position + Vector3.forward * 0.85f;
        receiver.Body.linearVelocity = Vector3.zero;
        Assert.That(receiver.CanControlLooseBall(ball), Is.False, "A driven pass needs a closer trap");
        receiver.Body.linearVelocity = Vector3.forward * 8f;
        Assert.That(receiver.CanControlLooseBall(ball), Is.True, "Match the pace of a through ball");
        receiver.Body.linearVelocity = Vector3.back * 8f;
        Assert.That(receiver.CanControlLooseBall(ball), Is.False, "Running against the pass gives no bonus");
        blocker.transform.position = ball.Position + Vector3.left * 0.4f;
        passer.transform.position = ball.Position + Vector3.right * 0.4f;
        Assert.That(blocker.CanControlLooseBall(ball), Is.True, "A defender can cut out a short pass");
        Assert.That(passer.CanControlLooseBall(ball), Is.False, "The kicker cannot reclaim early");
        receiver.transform.position = receiverStart;
        receiver.Body.linearVelocity = runnerVelocity;
        blocker.transform.position = blockerStart;
        passer.transform.position = passerStart;

        // The first path clips the right post and the second clips the bar. Neither contact changes the kicker.
        foreach (var start in new[] { new Vector3(3.72f, 1f, 51f), new Vector3(0f, 2.5f, 51f) })
        {
            ball.ResetBall(start);
            ball.Kick(Vector3.forward, 20f, 0f, passer.transform);
            ball.SetIntendedReceiver(receiver);
            for (var step = 0; step < steps; step++)
                yield return new WaitForFixedUpdate();
            Assert.That(ball.IntendedReceiver, Is.Null, "Frame rebound releases the receiver");
            Assert.That(ball.LastKicker, Is.EqualTo(passer.transform), "The frame is not a player touch");
            Assert.That(ball.Velocity.z, Is.LessThan(5f), "Ball struck the frame");
        }

        blocker.Body.position = new Vector3(30f, 0f, 0f);
        blocker.Body.linearVelocity = Vector3.zero;
        ball.ResetBall(new Vector3(30f, .85f, -2f));
        ball.Kick(Vector3.forward, 20f, 0f, passer.transform);
        ball.SetIntendedReceiver(receiver);
        for (var step = 0; step < steps; step++)
            yield return new WaitForFixedUpdate();
        Assert.That(ball.LastKicker, Is.EqualTo(blocker.transform));
        Assert.That(ball.Owner, Is.Null);
        Assert.That(ball.IntendedReceiver, Is.Null, "Blocked passes become loose balls");
    }

    private static IEnumerator CheckFirstTimeFouls(FootballPlayerController[] players,
        BallController ball, MatchManager3D match)
    {
        // Let the kickoff travel clear of the taker before staging a second touch.
        var taker = ball.Owner;
        Assert.That(taker, Is.Not.Null);
        Assert.That(match.IsKickoffTaker(taker), Is.True);
        ball.Kick(Vector3.right, 12f, 0f, taker.transform);
        yield return new WaitForSeconds(.3f);
        Assert.That(ball.IsFree, Is.True);
        taker.transform.position = new Vector3(ball.Position.x - .6f, 0f, ball.Position.z);
        Assert.That(taker.AttemptClearance(), Is.False, "A clearance counts as a second touch");
        Assert.That(match.Live, Is.False);
        yield return WaitForLive(match);

        var passer = ball.Owner;
        Assert.That(passer, Is.Not.Null);
        Assert.That(passer.TeamId, Is.Not.EqualTo(taker.TeamId));
        Assert.That(match.IsIndirectFreeKickTaker(passer), Is.True);
        var runner = players.First(p => p.TeamId == passer.TeamId && p != passer && !p.IsGoalkeeper);
        runner.transform.position = new Vector3(2f, 0f, 50f * passer.TeamDirection);
        ball.Kick(Vector3.forward * passer.TeamDirection, 15f, 0f, passer.transform);
        Assert.That(match.IsPendingOffside(runner), Is.True);

        // Skip the flight without disturbing the referee's snapshot of the pass.
        ball.ResetBall(runner.transform.position + Vector3.up * .2f);
        Assert.That(runner.AttemptShot(), Is.False, "A first-time finish still counts as offside");
        Assert.That(match.Live, Is.False);
        yield return WaitForLive(match);
        Assert.That(ball.Owner, Is.Not.Null);
        Assert.That(ball.Owner.TeamId, Is.EqualTo(taker.TeamId));
        Assert.That(match.IsIndirectFreeKickTaker(ball.Owner), Is.True);
    }

    private static void CheckOffsideRebound(FootballPlayerController[] players, BallController ball,
        MatchManager3D match, FootballPlayerController shooter)
    {
        var direction = shooter.TeamDirection;
        var runner = players.First(p => p.TeamDirection == direction && !p.IsGoalkeeper && p != shooter);
        var keeper = players.Single(p => p.TeamDirection != direction && p.IsGoalkeeper);
        runner.transform.position = new Vector3(2f, runner.transform.position.y, 50f * direction);
        ball.ResetBall(new Vector3(0f, .2f, 30f * direction));
        match.RegisterPassForOffside(shooter);
        Assert.That(match.IsPendingOffside(runner), Is.True);
        Assert.That(match.IsPendingOffside(shooter), Is.False);

        ball.ResetBall(new Vector3(2f, .2f, 50f * direction));
        ball.Body.linearVelocity = Vector3.forward * (26f * direction);
        ball.Claim(keeper);
        Assert.That(ball.Owner, Is.Null);
        Assert.That(match.IsPendingOffside(runner), Is.True, "A parry preserves the original phase");

        // Place the loose rebound at the runner's feet without waiting for cooldown.
        ball.ResetBall(new Vector3(2f, .2f, 50f * direction));
        ball.SetIntendedReceiver(runner);
        runner.GetComponent<SimpleFootballAI>().enabled = true;
        runner.Body.linearVelocity = Vector3.zero;
        runner.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(Mathf.Abs(runner.Body.linearVelocity.x), Is.Positive, "Step out of the lane");
        Assert.That(match.Live, Is.True, "The flagged AI runner must leave the ball");
        Assert.That(ball.Owner, Is.Null);
        Assert.That(match.IsPendingOffside(runner), Is.True);

        shooter.transform.position = new Vector3(2f, shooter.transform.position.y, 46f * direction);
        shooter.Body.linearVelocity = Vector3.zero;
        shooter.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
        Assert.That(shooter.Body.linearVelocity.z * direction, Is.Positive,
            "The eligible shooter should follow up despite the nearer offside runner");
        ball.Claim(keeper);
        Assert.That(ball.Owner, Is.EqualTo(keeper));
        Assert.That(match.IsPendingOffside(runner), Is.False, "A clean catch ends the phase");
    }
}
