using System.Collections.Generic;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;

public sealed class ClubBrowserLayoutTests
{
    [TestCase(288, 536)]
    [TestCase(352, 208)]
    [TestCase(382, 228)]
    [TestCase(382, 260)]
    [TestCase(448, 208)]
    [TestCase(448, 228)]
    [TestCase(536, 288)]
    [TestCase(740, 401)]
    [TestCase(820, 680)]
    public void TabsAndNavigationLeaveRoomForAWholeRow(int width, int height)
    {
        var panel = new Rect(57, 21, width, height);
        float top = new HubHeaderLayout(panel, true, true).BodyTop;
        var body = new Rect(panel.x, top, width, panel.yMax - top);
        foreach (bool countries in new[] { true, false })
        {
            var layout = new ClubBrowserLayout(panel, body.y, countries);
            var controls = new List<Rect> { layout.Viewport, layout.Hint };
            int tabCount = countries ? 6 : 3;
            for (int i = 0; i < tabCount; i++)
            {
                var tab = layout.Tab(i);
                Assert.That(tab.height, Is.GreaterThanOrEqualTo(40f));
                Assert.That(tab.width, Is.GreaterThanOrEqualTo(countries && (i == 1 || i == 2) ? 80f : 48f));
                controls.Add(tab);
            }
            LayoutAssert.Separate(body, controls);
            Assert.That(layout.Viewport.height, Is.GreaterThanOrEqualTo(layout.Item(0).height));

            // Use an odd country count so a partially filled final row still contributes its full height.
            int count = countries ? 43 : WorldDatabase.ClubsPerLeague;
            var items = new List<Rect>();
            for (int i = 0; i < count; i++)
                items.Add(layout.Item(i));

            var content = layout.Content(count);
            LayoutAssert.Separate(content, items);
            Assert.That(content.width, Is.LessThan(layout.Viewport.width));
            Assert.That(items[0].width, Is.GreaterThanOrEqualTo(countries ? 156f : 204f));
            Assert.That(items[0].height, Is.GreaterThanOrEqualTo(42f));
            Assert.That(items[count - 1].yMax, Is.EqualTo(content.yMax).Within(.001f));
        }
    }

    [TestCase(288, 536)]
    [TestCase(448, 208)]
    [TestCase(536, 288)]
    [TestCase(820, 680)]
    public void CareerWarningNeverSitsBehindReplaceOrCancel(int width, int height)
    {
        var panel = new Rect(43, 16, width, height);
        float top = new HubHeaderLayout(panel, true, false).BodyTop;
        var body = new Rect(panel.x, top, width, panel.yMax - top);
        var layout = new ClubConfirmationLayout(panel, body.y);
        LayoutAssert.Separate(body, new[] { layout.Card, layout.Replace, layout.Cancel });
        LayoutAssert.Separate(layout.Card, new[] { layout.Crest, layout.Club, layout.League, layout.Divider, layout.Warning });
        Assert.That(layout.Warning.height, Is.GreaterThanOrEqualTo(20f));
        Assert.That(layout.Cancel.height, Is.GreaterThanOrEqualTo(44f));
        Assert.That(layout.Replace.height, Is.EqualTo(layout.Cancel.height));
        var clubs = new ClubBrowserLayout(panel, new HubHeaderLayout(panel, true, true).BodyTop, false);
        Assert.That(layout.Replace.Overlaps(clubs.Viewport), Is.False);
    }
}
