using System.Collections.Generic;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class TransferLayoutTests
{
    [TestCase(448, 208)]
    [TestCase(352, 208)]
    [TestCase(382, 228)]
    [TestCase(382, 260)]
    [TestCase(536, 268)]
    [TestCase(560, 320)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(820, 680)]
    public void FiltersAndNavigationLeaveAtLeastOneWholeRow(int width, int height)
    {
        var panel = new Rect(43f, 17f, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        foreach (bool countries in new[] { false, true })
        {
            var view = new TransferLayout(panel, header.BodyTop, countries);
            var regions = new List<Rect> { header.Back, header.Title, header.Subtitle, header.Divider,
                view.List, view.Notice };
            for (int i = 0; i < 3; i++)
                regions.Add(view.Tab(i));

            if (countries && !view.CycleRegions)
            {
                for (int i = 0; i < 6; i++)
                    regions.Add(view.Confederations.Tab(i));
            }
            else
            {
                regions.Add(view.Toolbar);
                LayoutAssert.Separate(view.Toolbar, new[] { view.Option(0, 2), view.Option(1, 2) });
                LayoutAssert.Separate(view.Toolbar, new[] { view.Option(0, 3), view.Option(1, 3), view.Option(2, 3) });
            }
            LayoutAssert.Separate(panel, regions);
            var grid = new TransferGridLayout(view.List, 37, !countries);
            Assert.That(grid.Item(0).height, Is.InRange(40f, view.List.height));
            LayoutAssert.Inside(grid.Content, grid.Item(36));
            Assert.That(grid.Item(36).yMax, Is.EqualTo(grid.Content.yMax).Within(.001f));
        }
    }

    [TestCase(448, 208)]
    [TestCase(536, 268)]
    [TestCase(660, 278)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(820, 680)]
    public void DoubleTappingACardOrContractActionCannotConfirmIt(int width, int height)
    {
        var panel = new Rect(35, 21, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var view = new TransferLayout(panel, header.BodyTop);
        LayoutAssert.Separate(panel, new[] { header.Back, header.Title, header.Subtitle,
            header.Divider, view.Decision(0), view.Decision(1), view.Review });
        Assert.That(view.Decision(1).Overlaps(view.List), Is.False);
        Assert.That(view.Decision(1).Overlaps(view.Toolbar), Is.False);

        var terms = new TransferTermsLayout(view.Review);
        var lines = new List<Rect>();
        if (terms.Portrait.height > 0f)
            lines.AddRange(new[] { terms.Portrait, terms.Attack, terms.Defence });
        for (int i = 0; i < 5; i++)
        {
            Assert.That(terms.Line(i).height, Is.GreaterThanOrEqualTo(18f));
            lines.Add(terms.Line(i));
        }
        LayoutAssert.Inside(view.Review, terms.Card);
        LayoutAssert.Separate(terms.Card, lines);
    }

    [TestCase(432, 44)]
    [TestCase(513, 112)]
    [TestCase(252, 246)]
    [TestCase(444, 124)]
    [TestCase(700, 90)]
    [TestCase(786, 376)]
    public void VisibleRangeIncludesEveryPartiallyVisibleCardAndStopsAtRowBoundaries(int width, int height)
    {
        const int count = 375;
        var grid = new TransferGridLayout(new Rect(41f, 24f, width, height), count);
        foreach (int i in new[] { 0, 1, 17, count - 1 })
        {
            var rect = grid.Item(i);
            LayoutAssert.Inside(grid.Content, rect);
            var card = new TransferCardLayout(rect, grid.Compact);
            LayoutAssert.Separate(rect, new[] { card.Rating, card.Position, card.Portrait, card.Name, card.Detail, card.Price });
        }

        foreach (float scroll in new[] { 0f, 3.5f, grid.Item(17).y, grid.Content.height - height })
        {
            int first = grid.FirstVisible(scroll);
            int end = grid.EndVisible(scroll + height);
            Assert.That(end - first, Is.LessThan(24));
            // Check every card against the viewport independently of the grid's rounded row indices.
            for (int i = 0; i < count; i++)
            {
                var card = grid.Item(i);
                if (card.yMax > scroll && card.yMin < scroll + height)
                    Assert.That(i, Is.InRange(first, end - 1));
            }
        }
    }
}
