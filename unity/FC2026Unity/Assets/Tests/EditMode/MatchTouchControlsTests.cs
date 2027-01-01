using FC2026.Core;
using NUnit.Framework;
using UnityEngine;
using static FC2026.Core.MatchControl;
using static UnityEngine.TouchPhase;

public sealed class MatchTouchControlsTests
{
    private const float Radius = 64f;
    private readonly Rect safe = new Rect(35f, 12f, 844f, 390f);
    private MatchTouchControls controls;
    private TacticalRadar radar;
    private Rect map;

    [SetUp]
    public void SetUp()
    {
        controls = new MatchTouchControls();
        radar = new TacticalRadar();
        map = TacticalRadar.Bounds(safe, MatchTouchControls.Scoreboard(safe), Radius);
        Frame(TouchContext.Carrying);
    }

    private void Frame(TouchContext context, params (int finger, TouchPhase phase, Vector2 point)[] touches)
    {
        controls.BeginFrame(safe, Radius, radar.HitArea(map), context);
        foreach (var touch in touches)
            controls.Read(touch.finger, touch.phase, touch.point);
        controls.EndFrame();
    }

    [TestCase(0, -1, 0, 1)]
    [TestCase(0, 1, 0, -1)]
    [TestCase(-1, 0, -1, 0)]
    [TestCase(1, 0, 1, 0)]
    public void StickPreservesVisualDirectionAndClampsMovement(int dx, int dy, int x, int z)
    {
        var center = controls.StickCenter;
        var drag = new Vector2(dx, dy);
        Frame(TouchContext.Carrying, (4, Began, center + drag * 2f));
        Assert.That(controls.Move, Is.EqualTo(Vector2.zero), "Ignore small thumb jitter");

        Frame(TouchContext.Carrying, (4, Moved, center + drag * (Radius * 3f)));
        Assert.That(controls.StickOffset, Is.EqualTo(drag * Radius));
        Assert.That(controls.Move, Is.EqualTo(new Vector2(x, z)));
    }

    [Test]
    public void ReorderingTouchesKeepsBothHoldsAndLosingOneReleasesOnlyThatControl()
    {
        var stick = controls.StickCenter + Vector2.right * (Radius / 2f);
        var shot = controls.Area(Shoot).center;
        Frame(TouchContext.Carrying, (19, Began, stick), (2, Began, shot));
        // Swap the array order while both fingers stay still. Each hold must follow its finger ID.
        Frame(TouchContext.Carrying, (2, Stationary, shot), (19, Stationary, stick));
        Assert.That(controls.Move, Is.EqualTo(Vector2.right * .5f));
        Assert.That(controls.Held(Shoot), Is.True);
        Assert.That(controls.Tapped(Shoot), Is.False);

        Frame(TouchContext.Carrying, (2, Stationary, shot));
        Assert.That(controls.Canceled(Stick), Is.True);
        Assert.That(controls.Move, Is.EqualTo(Vector2.zero));
        Assert.That(controls.Held(Shoot), Is.True);
        Frame(TouchContext.Carrying, (2, Canceled, shot));
        Assert.That(controls.Canceled(Stick), Is.False);
        Assert.That(controls.Canceled(Shoot), Is.True);
        Assert.That(controls.Held(Shoot) || controls.Tapped(Shoot), Is.False);
    }

    [TestCase(3)]
    [TestCase(9)]
    public void FreshPressAfterAMissedReleaseStartsANewCharge(int nextFinger)
    {
        var pass = controls.Area(Pass).center;
        Frame(TouchContext.Carrying, (3, Began, pass));
        Frame(TouchContext.Carrying, (nextFinger, Began, pass));

        Assert.That(controls.Canceled(Pass), Is.True, "Discard the interrupted charge");
        Assert.That(controls.Held(Pass), Is.True, "Keep the new press even when the finger ID was reused");
        Assert.That(controls.Tapped(Pass), Is.False);
        Frame(TouchContext.Carrying, (nextFinger, Stationary, pass));
        Assert.That(controls.Canceled(Pass), Is.False);
        Assert.That(controls.Held(Pass), Is.True);
        Frame(TouchContext.Carrying, (nextFinger, Ended, pass));
        Assert.That(controls.Tapped(Pass), Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void OnlyAnInterruptedStickCanBeClaimedByAnotherThumb(bool secondThumbFirst)
    {
        var left = controls.StickCenter + Vector2.left * Radius;
        var right = controls.StickCenter + Vector2.right * Radius;
        Frame(TouchContext.Carrying, (1, Began, left));
        if (secondThumbFirst)
            Frame(TouchContext.Carrying, (2, Began, right), (1, Stationary, left));
        else
            Frame(TouchContext.Carrying, (1, Stationary, left), (2, Began, right));
        Assert.That(controls.Move, Is.EqualTo(Vector2.left));
        Assert.That(controls.Canceled(Stick), Is.False);

        Frame(TouchContext.Carrying, (2, Stationary, right), (4, Began, right));
        Assert.That(controls.Canceled(Stick), Is.True);
        Assert.That(controls.Move, Is.EqualTo(Vector2.right));
        Frame(TouchContext.Carrying, (2, Stationary, right), (4, Ended, right));
        Assert.That(controls.Move, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void ResetPreventsOldTouchesFromResumingMovementOrReleasingAPass()
    {
        var stick = controls.StickCenter + Vector2.left * Radius;
        var pass = controls.Area(Pass).center;
        Frame(TouchContext.Carrying, (7, Began, stick), (3, Began, pass));
        Assert.That(controls.Held(Pass), Is.True);
        controls.Reset();
        Assert.That(controls.Move, Is.EqualTo(Vector2.zero));
        Assert.That(controls.Held(Stick) || controls.Held(Pass), Is.False);

        Frame(TouchContext.Carrying, (7, Stationary, stick), (3, Ended, pass));
        Assert.That(controls.Move, Is.EqualTo(Vector2.zero));
        Assert.That(controls.Tapped(Pass), Is.False);
    }

    [Test]
    public void ManualSwitchRetainsSteeringAndSprintButDropsThePreviousCharge()
    {
        var stick = controls.StickCenter + Vector2.left * Radius;
        var sprint = controls.Area(Sprint).center;
        var shot = controls.Area(Shoot).center;
        Frame(TouchContext.Carrying, (21, Began, stick), (9, Began, sprint), (1, Began, shot));
        controls.CancelActions();
        Assert.That(controls.Move, Is.EqualTo(Vector2.left));
        Assert.That(controls.Held(Sprint), Is.True);
        Assert.That(controls.Held(Shoot), Is.False);
        Frame(TouchContext.Supporting, (1, Ended, shot), (9, Stationary, sprint), (21, Stationary, stick));
        Assert.That(controls.Tapped(Shoot), Is.False);
        Assert.That(controls.Held(Sprint), Is.True);
        Assert.That(controls.Move, Is.EqualTo(Vector2.left));
    }

    [Test]
    public void ThroughTapAndDinkHoldCanShareTheSameFrame()
    {
        var dink = controls.Area(Dink).center;
        var through = controls.Area(Through).center;
        Frame(TouchContext.Carrying, (8, Began, dink), (2, Began, through));
        Frame(TouchContext.Carrying, (2, Ended, through), (8, Stationary, dink));
        Assert.That(controls.Held(Dink) && controls.Tapped(Through), Is.True);
        Frame(TouchContext.Carrying, (8, Ended, dink));
        Assert.That(controls.Held(Dink) || controls.Tapped(Through), Is.False);
    }

    [Test]
    public void SlidingFromTackleToShootCannotActivateEitherTap()
    {
        var shot = controls.Area(Shoot).center;
        Frame(TouchContext.Carrying, (8, Began, controls.Area(Tackle).center));
        Frame(TouchContext.Carrying, (8, Moved, shot));
        Assert.That(controls.Held(Tackle), Is.True);
        Assert.That(controls.Held(Shoot), Is.False);
        Frame(TouchContext.Carrying, (8, Ended, shot));
        Assert.That(controls.Tapped(Tackle) || controls.Tapped(Shoot), Is.False);
    }

    [TestCase(Tackle, false)]
    [TestCase(Pause, false)]
    [TestCase(Pass, true)]
    [TestCase(Sprint, true)]
    public void DraggingOutsideOnlyDimsButtonsThatNeedAReleaseInside(MatchControl action, bool staysLit)
    {
        var button = controls.Area(action).center;
        Frame(TouchContext.Carrying, (2, Began, button));
        Assert.That(controls.Highlighted(action), Is.True);
        Frame(TouchContext.Carrying, (2, Moved, safe.center));
        Assert.That(controls.Held(action), Is.True);
        Assert.That(controls.Highlighted(action), Is.EqualTo(staysLit));
        Frame(TouchContext.Carrying, (2, Moved, button));
        Assert.That(controls.Highlighted(action), Is.True);
        Frame(TouchContext.Carrying, (2, Ended, button));
        Assert.That(controls.Highlighted(action), Is.False);
    }

    [TestCase(TouchContext.Carrying)]
    [TestCase(TouchContext.Corner)]
    public void SecondFingerCanCollapseAndReopenRadarWithoutInterruptingMovement(TouchContext context)
    {
        var stick = controls.StickCenter + Vector2.down * Radius;
        Frame(context, (1, Began, stick), (5, Began, map.center));
        Assert.That(controls.Tapped(Radar), Is.False);
        Frame(context, (5, Ended, map.center), (1, Stationary, stick));
        Assert.That(controls.Tapped(Radar), Is.True);
        Assert.That(controls.Move, Is.EqualTo(Vector2.up));
        radar.Toggle();

        var button = radar.HitArea(map);
        Assert.That(button.height, Is.LessThan(map.height));
        Assert.That(radar.HitArea(Rect.zero), Is.EqualTo(Rect.zero));
        var outside = new Vector2(map.center.x, map.yMax - 2f);
        Frame(context, (1, Stationary, stick), (6, Began, outside));
        Assert.That(controls.Held(Radar) || controls.Tapped(Radar), Is.False);
        Frame(context, (1, Stationary, stick), (6, Ended, button.center));
        Assert.That(controls.Tapped(Radar), Is.False);

        Frame(context, (1, Stationary, stick), (7, Began, button.center));
        Frame(context, (1, Stationary, stick), (7, Ended, button.center));
        Assert.That(controls.Tapped(Radar), Is.True);
        Assert.That(controls.Move, Is.EqualTo(Vector2.up));
        radar.Toggle();
        Assert.That(radar.HitArea(map), Is.EqualTo(map));
    }

    [TestCase(TouchContext.Defending, Press, TouchContext.Carrying, Through)]
    [TestCase(TouchContext.Carrying, Dink, TouchContext.Supporting, Run)]
    [TestCase(TouchContext.Corner, Deliver, TouchContext.Carrying, Shoot)]
    public void ChangingTheButtonUnderAFingerCancelsTheOriginalAction(
        TouchContext before, MatchControl original, TouchContext after, MatchControl replacement)
    {
        Frame(before);
        var point = controls.Area(original).center;
        Frame(before, (3, Began, point));
        Assert.That(controls.Held(original), Is.True);
        // Release at the original point after the action changes so movement cannot explain the cancellation.
        Frame(after, (3, Ended, point));
        Assert.That(controls.Area(replacement).Contains(point), Is.True);
        Assert.That(controls.Canceled(original), Is.True);
        Assert.That(controls.Tapped(original) || controls.Tapped(replacement), Is.False);
    }

    [TestCase(540, 360)]
    [TestCase(568, 320)]
    [TestCase(844, 390)]
    [TestCase(1024, 768)]
    public void ActiveControlsFitTheSafeAreaAndDoNotOverlap(int width, int height)
    {
        var screen = new Rect(35f, 12f, width, height);
        float radius = Mathf.Clamp(height * .115f, 64f, 94f);
        var board = MatchTouchControls.Scoreboard(screen);
        var radarArea = TacticalRadar.Bounds(screen, board, radius);
        Assert.That(radarArea.width, Is.Positive);
        foreach (TouchContext context in System.Enum.GetValues(typeof(TouchContext)))
        {
            controls.BeginFrame(screen, radius, radarArea, context, crossAvailable: true, canQueueFinish: true);
            controls.EndFrame();
            Assert.That(controls.ActionSize, Is.GreaterThanOrEqualTo(42f));
            for (var control = Radar; control < MatchControl.Count; control++)
            {
                var area = controls.Area(control);
                if (area.width <= 0f)
                    continue;
                string label = $"{context} / {control}";
                Assert.That(screen.Contains(area.min) && screen.Contains(area.max), Is.True, label);
                Assert.That(area.Overlaps(board), Is.False, label);
                var center = controls.StickCenter;
                var nearest = new Vector2(Mathf.Clamp(center.x, area.xMin, area.xMax),
                    Mathf.Clamp(center.y, area.yMin, area.yMax));
                Assert.That((center - nearest).sqrMagnitude, Is.GreaterThan(radius * radius * 2.6f), label);
                for (var other = Radar; other < control; other++)
                    Assert.That(area.Overlaps(controls.Area(other)), Is.False, $"{label} overlaps {other}");
            }
        }
    }
}
