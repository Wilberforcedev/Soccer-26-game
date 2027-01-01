using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class ScoreboardLayoutTests
{
    [TestCase(320, 568)]
    [TestCase(400, 260)]
    [TestCase(480, 320)]
    [TestCase(568, 320)]
    [TestCase(844, 390)]
    [TestCase(1280, 540)]
    [TestCase(1920, 1080)]
    public void TeamNamesCannotCoverTheScoreOrClock(int width, int height)
    {
        var safe = new Rect(37f, 14f, width, height);
        var board = MatchTouchControls.Scoreboard(safe);
        var pause = MatchTouchControls.PauseButton(safe);
        var layout = new ScoreboardLayout(board, pause);

        LayoutAssert.Inside(board, layout.Panel);
        Assert.That(layout.Panel.Overlaps(pause), Is.False);
        Assert.That(layout.Score.center.x, Is.EqualTo(layout.Panel.center.x).Within(.001f));
        Assert.That(layout.HomeName.width, Is.EqualTo(layout.AwayName.width));
        Assert.That(layout.HomeName.width, Is.GreaterThanOrEqualTo(45f));
        Assert.That(layout.Score.width, Is.GreaterThanOrEqualTo(72f));
        Assert.That(layout.Clock.width, Is.GreaterThanOrEqualTo(120f));
        Assert.That(layout.Clock.height, Is.GreaterThanOrEqualTo(20f));
        Assert.That(layout.Possession.width, Is.GreaterThanOrEqualTo(96f));

        var areas = new[] { layout.HomeCrest, layout.HomeName, layout.Score, layout.AwayName,
            layout.AwayCrest, layout.Clock, layout.Possession };
        LayoutAssert.Separate(layout.Panel, areas);
    }

    [TestCase(480, 260)]
    [TestCase(480, 320)]
    [TestCase(540, 360)]
    [TestCase(568, 320)]
    [TestCase(844, 390)]
    [TestCase(1920, 1080)]
    public void RestartInstructionsLeaveRoomForTheMeterRadarAndControls(int width, int height)
    {
        var safe = new Rect(31f, 12f, width, height);
        var board = MatchTouchControls.Scoreboard(safe);
        float radius = Mathf.Clamp(height * .115f, 64f, 94f);
        var map = TacticalRadar.Bounds(safe, board, radius);
        var controls = new MatchTouchControls();
        // Include the power meter below the scoreboard when checking the banner's upper edge.
        float meterBottom = board.yMax + 44f;
        foreach (var context in new[] { TouchContext.Corner, TouchContext.Carrying })
        {
            controls.BeginFrame(safe, radius, map, context);
            controls.EndFrame();
            var banner = ScoreboardLayout.Banner(safe, meterBottom, map, controls, radius);
            LayoutAssert.Inside(safe, banner);
            Assert.That(banner.yMin, Is.GreaterThan(meterBottom));
            Assert.That(banner.width, Is.GreaterThanOrEqualTo(160f));
            Assert.That(banner.Overlaps(map), Is.False);
            var stick = controls.StickCenter;
            Assert.That(banner.Overlaps(new Rect(stick.x - radius, stick.y - radius,
                2f * radius, 2f * radius)), Is.False);
            for (var action = MatchControl.Shoot; action < MatchControl.Count; action++)
                Assert.That(banner.Overlaps(controls.Area(action)), Is.False, $"{context} / {action}");
        }
    }
}
