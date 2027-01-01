using System.Collections;
using System.Linq;
using System.Reflection;
using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class QuickMatchTests
{
    private GameObject root;

    [UnityTearDown]
    public IEnumerator CleanUp()
    {
        if (root != null)
            Object.Destroy(root);
        yield return null;
    }

    [UnityTest]
    public IEnumerator QuickMatchPlaysBallScoresAndRestarts()
    {
        var hub = Object.FindFirstObjectByType<CareerHubManager>();
        Assert.That(hub, Is.Not.Null, "Bootstrap did not start the career hub");
        root = hub.gameObject;
        var portraits = root.GetComponent<PlayerPortraitCache>();
        Assert.That(portraits, Is.Not.Null);
        hub.SendMessage("StartQuickMatch", SendMessageOptions.RequireReceiver);
        Assert.That(root.GetComponents<PlayerPortraitCache>().Single(), Is.SameAs(portraits));
        var match = root.GetComponent<MatchManager3D>();
        Assert.That(match, Is.Not.Null);
        yield return WaitForLive(match);

        var players = root.GetComponentsInChildren<FootballPlayerController>();
        Assert.That(players.Length, Is.EqualTo(22));
        foreach (var side in new[] { 1, -1 })
        {
            Assert.That(players.Count(p => p.TeamId == side), Is.EqualTo(11));
            Assert.That(players.Count(p => p.TeamId == side && p.IsGoalkeeper), Is.EqualTo(1));
        }
        Assert.That(players.Count(p => p.IsUserControlled), Is.EqualTo(1));
        Assert.That(players.All(p => p.Body != null && p.GetComponent<CapsuleCollider>().enabled));
        var camera = root.GetComponentInChildren<BroadcastCameraController>().GetComponent<Camera>();
        Assert.That(camera.isActiveAndEnabled);
        CheckStadium(root.transform, players.Length);
        CheckKits(players);
        foreach (var name in new[] { "South LED Fascia", "North LED Fascia" })
        {
            var board = root.transform.Find(name).GetComponent<Renderer>().bounds;
            Assert.That(Mathf.Abs(board.center.z) - board.extents.z, Is.GreaterThan(55f));
        }
        var ball = root.GetComponentInChildren<BallController>();
        Assert.That(ball.Body.isKinematic, Is.False);
        var screen = camera.WorldToViewportPoint(ball.Position);
        Assert.That(screen.z, Is.Positive);
        Assert.That(screen.x, Is.InRange(0f, 1f));
        Assert.That(screen.y, Is.InRange(0f, 1f));

        var taker = ball.Owner;
        Assert.That(taker, Is.Not.Null);
        Assert.That(taker.TeamId, Is.EqualTo(1));
        Assert.That(taker.IsUserControlled);
        // The match is live at kickoff, but the clock waits for the taker's first kick.
        var clock = match.RemainingMatchFraction;
        yield return new WaitForSeconds(0.2f);
        Assert.That(match.RemainingMatchFraction, Is.EqualTo(clock));
        CheckKickoff(players, ball, match);
        if (!Application.isMobilePlatform)
        {
            // Supply a held button in the Editor without a physical touch device.
            taker.SetMobilePassHeld(true);
            yield return new WaitForSeconds(.32f);
            Assert.That(taker.LobReady, Is.True);
        }
        try
        {
            match.SendMessage("OnApplicationFocus", false);
            Assert.That(match.Live, Is.EqualTo(!Application.isMobilePlatform));
            match.SendMessage("OnApplicationPause", true);
            match.SendMessage("OnApplicationPause", false);
            match.SendMessage("OnApplicationFocus", true);
            Assert.That(match.Live, Is.False, "Returning to the app must wait for Resume");
            Assert.That(taker.PassHold01, Is.Zero);
        }
        finally
        {
            match.SendMessage("ResumeMatch");
        }
        yield return null;
        yield return new WaitForFixedUpdate();
        Assert.That(ball.Owner, Is.SameAs(taker), "Pause must cancel the charge without passing");
        var origin = ball.Body.position;
        var expectedReceiver = taker.PreviewPassTarget(false);
        Assert.That(expectedReceiver, Is.Not.Null);
        Assert.That(taker.AttemptPass(false), Is.True);
        Assert.That(ball.IntendedReceiver, Is.SameAs(expectedReceiver));
        Assert.That(match.IsKickoffTaker(taker), Is.False);
        Assert.That(ball.Owner, Is.Null);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Assert.That(Vector3.Distance(origin, ball.Body.position), Is.GreaterThan(0.1f));

        // Isolate the goal line from keeper and defender decisions.
        foreach (var ai in root.GetComponentsInChildren<SimpleFootballAI>())
            ai.enabled = false;
        CheckKeeperSaves(players, ball);
        var north = root.transform.Find("North goal net").GetComponent<MeshFilter>().sharedMesh;
        var south = root.transform.Find("South goal net").GetComponent<MeshFilter>().sharedMesh;
        // Keep a copy of the untouched mesh to detect a goal that accidentally deforms both nets.
        var rest = north.vertices;
        Assert.That(south.vertices, Is.EqualTo(rest));
        ball.ResetBall(new Vector3(2.9f, 1f, 51.5f));
        Physics.SyncTransforms();
        yield return null;
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.Zero);
        Assert.That(match.Goals, Is.Empty);
        ball.Kick(Vector3.forward, 15f, 0f, taker.transform);
        var deadline = Time.realtimeSinceStartup + 5f;
        while (match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.Live, Is.False, "Goal did not stop play");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.EqualTo(1));
        var openingGoal = match.Goals.Single();
        Assert.That(openingGoal.TeamId, Is.EqualTo(taker.TeamId));
        Assert.That(openingGoal.Scorer.Number, Is.EqualTo(taker.ShirtNumber));
        Assert.That(openingGoal.Scorer.Name, Is.EqualTo(taker.gameObject.name));
        Assert.That(openingGoal.Scorer.FaceVariant, Is.EqualTo(taker.FaceVariant));
        Assert.That(openingGoal.OwnGoal || openingGoal.Assist.Known, Is.False);
        Assert.That(openingGoal.HomeScore, Is.EqualTo(1));
        Assert.That(openingGoal.AwayScore, Is.Zero);
        var crowd = root.transform.Find("North Stand").GetComponent<MeshRenderer>().sharedMaterial;
        if (crowd.HasProperty("_Goal"))
        {
            var reaction = crowd.GetVector("_Goal");
            Assert.That(reaction.x, Is.EqualTo(1f), "Home supporters should celebrate");
            Assert.That(reaction.y, Is.EqualTo(Time.timeSinceLevelLoad).Within(0.5f));
        }
        var limit = Time.time + 0.65f;
        var moved = false;
        while (Time.time < limit && !moved)
        {
            yield return null;
            var current = north.vertices;
            for (var i = 0; i < rest.Length; i++)
            {
                var delta = current[i] - rest[i];
                if (rest[i].z == 0f || rest[i].y == 0f)
                    Assert.That(delta, Is.EqualTo(Vector3.zero), "Frame and floor must stay pinned");
                if (delta.z > 0.01f && rest[i].x > 2f)
                    moved = true;
            }
        }
        Assert.That(moved, Is.True, "Shot into the right side should flex the nearby cords");
        Assert.That(south.vertices, Is.EqualTo(rest), "Only the struck net moves");
        Assert.That(ball.Body.position.z, Is.InRange(52.5f, 54.56f));
        var broadcast = camera.GetComponent<BroadcastCameraController>();
        var scorerRig = taker.GetComponent<ProceduralHumanoidRig>();
        yield return new WaitForSeconds(0.75f);
        Assert.That(broadcast.ShowingCelebration, Is.True);
        CheckVisible(camera, scorerRig.Head.position);
        CheckVisible(camera, scorerRig.Hips.position);
        Assert.That(Vector3.Dot(camera.transform.forward, scorerRig.VisualRoot.forward), Is.LessThan(-0.8f));
        yield return WaitForLive(match);
        Assert.That(broadcast.ShowingCelebration, Is.False);
        Assert.That(taker.GetComponent<FootballMotionAnimator>().IsCelebrating, Is.False);
        Assert.That(north.vertices, Is.EqualTo(rest), "Net returns to rest for kickoff");
        Assert.That(ball.Owner, Is.Not.Null);
        Assert.That(ball.Owner.TeamId, Is.EqualTo(-1));
        CheckVisible(camera, ball.Position);
        Assert.That(camera.fieldOfView, Is.GreaterThanOrEqualTo(40f));
        CheckKickoff(players, ball, match);
        var cpu = ball.Owner;
        cpu.GetComponent<SimpleFootballAI>().enabled = true;
        deadline = Time.realtimeSinceStartup + 4f;
        while (match.IsKickoffTaker(cpu) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.IsKickoffTaker(cpu), Is.False, "CPU did not restart play");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.EqualTo(1));
        Assert.That(match.Goals.Single(), Is.SameAs(openingGoal), "Kickoff must preserve exactly one goal");
        CheckOffsideRebound(players, ball, match, cpu);
        foreach (var ai in root.GetComponentsInChildren<SimpleFootballAI>())
            ai.enabled = false;
        yield return CheckPassDeflections(players, ball, taker, cpu);
        CheckReceiverControl(players, ball);
        match.RegisterPassForOffside(null);
        foreach (var direction in new[] { 1, -1 })
        {
            var runner = players.First(p => p.TeamDirection == direction && !p.IsGoalkeeper && !p.IsUserControlled);
            var ai = runner.GetComponent<SimpleFootballAI>();
            ai.enabled = true;
            runner.transform.position = new Vector3(0f, runner.transform.position.y, 8f * direction);
            runner.Body.linearVelocity = Vector3.forward * (6f * direction);
            ball.ResetBall(new Vector3(0f, .2f, 0f));
            ball.Body.linearVelocity = Vector3.forward * (18f * direction);
            ball.SetIntendedReceiver(runner);
            ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
            Assert.That(runner.Body.linearVelocity.z * direction, Is.GreaterThan(6f),
                "Keep running onto a through ball arriving from behind");

            runner.Body.linearVelocity = Vector3.zero;
            ball.Body.linearVelocity = Vector3.forward * (12f * direction);
            ai.SendMessage("UpdateOutfield", ball, SendMessageOptions.RequireReceiver);
            Assert.That(runner.Body.linearVelocity.z * direction, Is.Negative,
                "A stationary receiver should step toward an approaching pass");
            CheckInterceptionAndCover(players, ball, direction);
        }
        CheckDribbling(players, ball);
        CheckKeeperDistribution(players, ball);
        CheckTackling(players, ball, match);
        yield return CheckQueuedHeader(players, ball, match);
        CheckMatchBall(ball);
        CheckThrowInRelease(players.First(p => !p.IsGoalkeeper), ball);
        yield return CheckWhistleGoalAndRestart(match, ball, cpu);
        match.BeginSecondHalf();
        yield return WaitForLive(match);
        yield return CheckFirstTimeFouls(players, ball, match);
    }

    private static IEnumerator CheckWhistleGoalAndRestart(MatchManager3D match, BallController ball,
        FootballPlayerController awayScorer)
    {
        // Sample either side of the line in the same physics step. This tests the
        // order of the referee's decisions without depending on a particular FPS.
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(MatchManager3D);
        var tick = type.GetMethod("Update", instance);
        var clock = type.GetField("halfElapsed", instance);
        var breakPending = type.GetField("halfTimePending", instance);
        var duration = (float)type.GetField("HalfDurationSeconds",
            BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();

        Assert.That(match.Live, Is.True);
        ball.ResetBall(new Vector3(0f, 1f, -52f));
        ball.Kick(Vector3.back, 15f, 0f, awayScorer.transform);
        Physics.SyncTransforms();
        tick.Invoke(match, null);
        Assert.That(match.Goals.Count, Is.EqualTo(2));

        clock.SetValue(match, duration - Time.deltaTime);
        ball.Body.position = new Vector3(0f, 1f, -53f);
        tick.Invoke(match, null);
        Assert.That(match.Live, Is.False);
        Assert.That(match.Goals.Count, Is.EqualTo(3), "A goal on the whistle frame must count");
        var awayGoal = match.Goals[2];
        Assert.That(awayGoal.Minute, Is.EqualTo(45));
        Assert.That(awayGoal.TeamId, Is.EqualTo(-1));
        Assert.That(awayGoal.Scorer.Number, Is.EqualTo(awayScorer.ShirtNumber));
        Assert.That(awayGoal.HomeScore, Is.EqualTo(2));
        Assert.That(awayGoal.AwayScore, Is.EqualTo(1));

        float deadline = Time.realtimeSinceStartup + 15f;
        while (!(bool)breakPending.GetValue(match) && Time.realtimeSinceStartup < deadline)
        {
            Assert.That(match.Live, Is.False, "No extra first-half kickoff after the whistle");
            yield return null;
        }
        Assert.That((bool)breakPending.GetValue(match), Is.True, "Half time did not follow the goal");
        match.BeginSecondHalf();
        yield return WaitForLive(match);
        Assert.That(awayScorer.TeamDirection, Is.EqualTo(1));
        Assert.That(match.Goals.Count, Is.EqualTo(3));
        Assert.That(match.Goals[2], Is.SameAs(awayGoal));
        Assert.That(awayGoal.Scorer.TeamId, Is.EqualTo(-1), "Changing ends must preserve the scorer's team");

        // Pause with a throw-in pending and restart before the taker releases it.
        ball.Kick(Vector3.right, 15f, 0f, awayScorer.transform);
        ball.Body.position = new Vector3(35f, 1f, 0f);
        tick.Invoke(match, null);
        yield return WaitForLive(match);
        var thrower = ball.Owner;
        Assert.That(thrower, Is.Not.Null);
        Assert.That(match.IsThrowInTaker(thrower), Is.True);
        match.SendMessage("PauseMatch", SendMessageOptions.RequireReceiver);
        match.SendMessage("RestartMatch", SendMessageOptions.RequireReceiver);
        yield return WaitForLive(match);
        Assert.That(match.IsThrowInTaker(thrower), Is.False, "Kickoff must clear the old set piece");
        Assert.That(match.Goals, Is.Empty, "Restarting the match must clear the history");
        Assert.That(match.GetGoalDifferenceForTeam(1), Is.Zero);
        Assert.That(awayScorer.TeamDirection, Is.EqualTo(-1));

        // A direct throw-in still cannot score, even if it crosses on the last frame.
        ball.ForcePossession(awayScorer);
        ball.ThrowIn(Vector3.back, 12f, .28f, awayScorer.transform);
        ball.Body.position = new Vector3(0f, 1f, -53f);
        clock.SetValue(match, duration - Time.deltaTime);
        tick.Invoke(match, null);
        Assert.That(match.Goals, Is.Empty);
        Assert.That((bool)breakPending.GetValue(match), Is.True, "No goal kick after the whistle");
    }

    private static void CheckThrowInRelease(FootballPlayerController thrower, BallController ball)
    {
        var rig = thrower.GetComponent<ProceduralHumanoidRig>();
        var motion = thrower.GetComponent<FootballMotionAnimator>();
        thrower.Body.linearVelocity = Vector3.zero;
        foreach (var side in new[] { -1, 1 })
            foreach (var along in new[] { -1, 1 })
            {
                thrower.transform.position = Vector3.right * (34f * side);
                thrower.transform.rotation = Quaternion.LookRotation(Vector3.left * side);
                ball.ResetBall(thrower.transform.position + Vector3.up);
                ball.ForcePossession(thrower);
                motion.SendMessage("ThrowInOrigin", Vector3.zero, SendMessageOptions.RequireReceiver);
                var ready = (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
                Assert.That(ready.y, Is.GreaterThan(rig.Head.position.y + 0.23f));
                Assert.That(Vector3.Distance(rig.LeftHand.position, rig.RightHand.position),
                    Is.EqualTo(0.30f).Within(0.005f));
                var left = rig.LeftFoot.position;
                var right = rig.RightFoot.position;

                ball.ThrowIn(Vector3.forward * along, 13f, 0.32f, thrower.transform);
                var release = (rig.LeftHand.position + rig.RightHand.position) * 0.5f;
                Assert.That(Vector3.Distance(ball.Body.position, release), Is.LessThan(0.005f));
                Assert.That(Vector3.Distance(release, rig.Head.position), Is.GreaterThan(0.30f));
                Assert.That(ball.Velocity.x * side, Is.Negative);
                Assert.That(ball.Velocity.z * along, Is.Positive);
                Assert.That(ball.IsDirectThrowInDelivery, Is.True);
                Assert.That(ball.Owner, Is.Null);
                Assert.That(Vector3.Distance(left, rig.LeftFoot.position), Is.LessThan(0.005f));
                Assert.That(Vector3.Distance(right, rig.RightFoot.position), Is.LessThan(0.005f));
                motion.SendMessage("UpdatePose", 0.2f, SendMessageOptions.RequireReceiver);
                Assert.That(rig.LeftHand.position.y, Is.LessThan(release.y));
                Assert.That(rig.RightHand.position.y, Is.LessThan(release.y));
            }
    }

    private static void CheckKickoff(FootballPlayerController[] players, BallController ball, MatchManager3D match)
    {
        Assert.That(new Vector2(ball.Position.x, ball.Position.z).magnitude, Is.LessThan(0.05f));
        Assert.That(match.IsKickoffTaker(ball.Owner));
        foreach (var player in players)
        {
            var position = player.transform.position;
            // Multiplying by the attack direction makes a player's own half negative at either end.
            Assert.That(position.z * player.TeamDirection, Is.LessThanOrEqualTo(0f));
            Assert.That(match.ShouldHoldForSetPiece(player), Is.EqualTo(player != ball.Owner));
            if (player.TeamId != ball.Owner.TeamId)
                Assert.That(new Vector2(position.x, position.z).magnitude, Is.GreaterThanOrEqualTo(9.15f));
        }
    }

    private static IEnumerator WaitForLive(MatchManager3D match)
    {
        var deadline = Time.realtimeSinceStartup + 15f;
        while (!match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(match.Live, "Timed out waiting for kickoff");
    }
}
