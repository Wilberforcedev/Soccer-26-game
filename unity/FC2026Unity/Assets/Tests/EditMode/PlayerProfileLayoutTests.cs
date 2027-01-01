using System.Collections.Generic;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class PlayerProfileLayoutTests
{
    [TestCase(272, 458, true)]
    [TestCase(288, 536, true)]
    [TestCase(358, 680, false)]
    [TestCase(820, 508, false)]
    public void StarterCaptionAccountsForThePickButton(int width, int height, bool compact)
    {
        var panel = new Rect(16, 24, width, height);
        var view = new PlayerProfileLayout(panel, true, 1);
        var header = new HubHeaderLayout(panel, true, true, view.PickReserve);
        Assert.That(view.CompactStarter, Is.EqualTo(compact));
        // Even the shorter caption needs room for a shirt number and a surname like Chepngetich.
        Assert.That(header.Subtitle.width, Is.GreaterThanOrEqualTo(compact ? 104f : 164f));
        Assert.That(header.Subtitle.xMax, Is.LessThan(view.Pick.x));
    }

    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(390, 540)]
    [TestCase(568, 320)]
    [TestCase(820, 680)]
    public void TheStarterAndTrainingControlsStayOutsideTheScrollView(int width, int height)
    {
        var panel = new Rect(32, 13, width, height);
        foreach (bool nominated in new[] { false, true })
        {
            var view = new PlayerProfileLayout(panel, nominated, 6);
            var header = new HubHeaderLayout(panel, true, nominated, view.PickReserve);
            var areas = new List<Rect> { header.Back, header.Title, header.Divider, view.Pick,
                view.Viewport, view.Progress, view.ProgressBar, view.Hint };
            if (nominated)
                areas.Add(header.Subtitle);

            Assert.That(view.Pick.height, Is.GreaterThanOrEqualTo(40f));
            Assert.That(view.Viewport.height, Is.GreaterThanOrEqualTo(56f));
            Assert.That(view.Hint.height, Is.GreaterThanOrEqualTo(width < 400 ? 30f : 16f));
            if (width < 310)
                Assert.That(view.Progress.height, Is.GreaterThanOrEqualTo(34f));
            for (int i = 0; i < 3; i++)
            {
                var button = view.Action(i);
                Assert.That(button.width, Is.GreaterThanOrEqualTo(80f));
                Assert.That(button.height, Is.GreaterThanOrEqualTo(40f));
                areas.Add(button);
            }
            LayoutAssert.Separate(panel, areas);
        }
    }

    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(390, 540)]
    [TestCase(820, 680)]
    public void EveryBadgeAndAttributeCanScrollIntoView(int width, int height)
    {
        var panel = new Rect(32, 13, width, height);
        for (int count = 0; count <= 6; count++)
        {
            var view = new PlayerProfileLayout(panel, true, count);
            LayoutAssert.Separate(view.Identity, new[] { view.Rating, view.Portrait, view.Crest,
                view.Name, view.Club, view.Bio });
            Assert.That(view.Identity.height, Is.LessThanOrEqualTo(view.Viewport.height));
            Assert.That(view.Bio.width, Is.GreaterThanOrEqualTo(180f));
            Assert.That(view.Content.width, Is.LessThan(view.Viewport.width));
            var areas = new List<Rect> { view.Identity, view.BadgeTitle };
            // A player without a signature style still needs the first badge slot for the empty message.
            for (int i = 0; i < Mathf.Max(1, count); i++)
            {
                Assert.That(view.Badge(i).width, Is.GreaterThanOrEqualTo(90f));
                areas.Add(view.Badge(i));
            }
            for (int i = 0; i < 6; i++)
            {
                var stat = view.Stat(i);
                Assert.That(stat.width, Is.GreaterThanOrEqualTo(110f));
                Assert.That(stat.height, Is.InRange(38f, view.Viewport.height));
                areas.Add(stat);
            }
            LayoutAssert.Separate(view.Content, areas);
            Assert.That(view.Stat(5).yMax, Is.EqualTo(view.Content.yMax).Within(.001f));
        }
    }
}
