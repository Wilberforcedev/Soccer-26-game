using System.Collections.Generic;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class SquadLayoutTests
{
    [TestCase(352, 208)]
    [TestCase(448, 208)]
    [TestCase(536, 249)]
    [TestCase(536, 250)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(580, 330)]
    [TestCase(620, 460)]
    [TestCase(820, 680)]
    public void AllTacticsAndAWholePlayerFitAboveTheFooter(int width, int height)
    {
        var panel = new Rect(36, 24, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var view = new SquadLayout(panel, header.BodyTop);
        header = new HubHeaderLayout(panel, true, true, view.Rating.width + 12f);

        var controls = new List<Rect>();
        for (int i = 0; i < CareerFormationSystem.FormationIds.Length; i++)
            controls.Add(view.Formation(i));
        for (int i = 0; i < CareerFormationSystem.TacticalStyles.Length; i++)
            controls.Add(view.Mentality(i));
        int actions = view.CanShowPitch ? 3 : 2;
        for (int i = 0; i < actions; i++)
            controls.Add(view.Footer(i));
        foreach (var button in controls)
        {
            Assert.That(button.height, Is.GreaterThanOrEqualTo(40f));
            Assert.That(button.width, Is.GreaterThanOrEqualTo(width < 400 && view.SingleRow ? 40f : 52f));
        }

        controls.AddRange(new[] { header.Back, header.Title, header.Subtitle, header.Divider, view.Rating, view.Body });
        if (view.FormationLabel.width > 0f)
            controls.AddRange(new[] { view.FormationLabel, view.MentalityLabel });
        LayoutAssert.Separate(panel, controls);
        Assert.That(header.Title.width, Is.GreaterThanOrEqualTo(120f));

        var list = new SquadListLayout(view.Body);
        if (!list.Compact)
            LayoutAssert.Separate(view.Body, new[] { list.Header, list.Viewport });
        else
            LayoutAssert.Inside(view.Body, list.Viewport);
        Assert.That(list.Row(0).height, Is.InRange(40f, list.Viewport.height));
        Assert.That(list.Row(0).width, Is.LessThan(list.Viewport.width));
        int last = CareerTransferSystem.MaxSquadSize - 1;
        var content = list.Content(last + 1);
        var rows = new List<Rect>();
        for (int i = 0; i <= last; i++)
            rows.Add(list.Row(i));
        LayoutAssert.Separate(content, rows);
        Assert.That(list.Row(last).yMax, Is.EqualTo(content.yMax).Within(.001f));
    }

    [TestCase(252, 240)]
    [TestCase(268, 380)]
    [TestCase(332, 60)]
    [TestCase(338, 433)]
    [TestCase(530, 76)]
    [TestCase(788, 274)]
    public void LineupMarkersNamesAndFitnessHaveSeparateSpace(int width, int height)
    {
        var list = new SquadListLayout(new Rect(42, 151, width, height));
        var row = list.Row(10);
        var cells = new List<Rect>();
        if (list.Compact)
        {
            var compact = new CompactSquadRow(row);
            cells.AddRange(new[] { compact.Status, compact.Name, compact.Details, compact.Rating, compact.Fitness });
            if (compact.Portrait.width > 0f)
                cells.Add(compact.Portrait);
            Assert.That(compact.Name.width, Is.GreaterThanOrEqualTo(120f));
        }
        else
        {
            for (int i = 0; i < 10; i++)
                cells.Add(SquadListLayout.Cell(row, i));
        }
        LayoutAssert.Separate(row, cells);
        Assert.That(cells[0].width, Is.GreaterThanOrEqualTo(36f));

        // Promoting the last substitute to the XI must bring the moved row back into view.
        float fromBench = list.Reveal(10, list.Row(20).y);
        Assert.That(fromBench, Is.EqualTo(row.y));
        float fromTop = list.Reveal(10, 0f);
        Assert.That(row.yMax - fromTop, Is.LessThanOrEqualTo(list.Viewport.height + .001f));
        Assert.That(list.Reveal(10, fromTop), Is.EqualTo(fromTop));
    }

    [TestCase(560, 250)]
    [TestCase(720, 320)]
    [TestCase(800, 250)]
    [TestCase(800, 430)]
    public void EveryStarterHasAnIndependentTapTarget(int width, int height)
    {
        var area = new Rect(50, 140, width, height);
        var layout = new SquadPitchLayout(area);
        LayoutAssert.Separate(area, new[] { layout.Pitch, layout.Bench });

        // Different tactics can move cards closer together even when the formation stays the same.
        foreach (string formation in CareerFormationSystem.FormationIds)
        foreach (string style in CareerFormationSystem.TacticalStyles)
        {
            var positions = CareerFormationSystem.GetPositions(formation, style);
            var cards = new Rect[11];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = layout.Starter(i, positions[i], formation);
                Assert.That(cards[i].width, Is.GreaterThanOrEqualTo(40f));
                Assert.That(cards[i].height, Is.GreaterThanOrEqualTo(40f));
            }
            LayoutAssert.Separate(layout.Pitch, cards);
            Assert.That(cards[0].y, Is.GreaterThan(cards[1].yMax));
        }
    }
}
