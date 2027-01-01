using System.Collections.Generic;
using FC2026.Core;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;

public sealed class CompetitionLayoutTests
{
    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(820, 680)]
    public void AllFiveDestinationsAndEveryCupRoundFitOnScreen(int width, int height)
    {
        var panel = new Rect(42, 18, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var view = new CompetitionLayout(panel, header.BodyTop);
        LayoutAssert.Separate(panel, new[] { header.Back, header.Title, header.Subtitle, header.Divider, view.Body });
        Assert.That(view.MenuContent.height, Is.LessThanOrEqualTo(view.Body.height));
        var items = new List<Rect>();
        for (int i = 0; i < 5; i++)
        {
            var item = view.MenuItem(i);
            Assert.That(item.height, Is.GreaterThanOrEqualTo(40f));
            Assert.That(item.width, Is.GreaterThanOrEqualTo(170f));
            items.Add(item);
        }
        LayoutAssert.Separate(view.MenuContent, items);

        var rounds = new List<Rect>();
        for (int i = 0; i < CareerCupSystem.Rounds; i++)
        {
            var row = view.Round(i);
            rounds.Add(row);
            var result = new CupRoundLayout(row, true);
            LayoutAssert.Separate(row, new[] { result.Round, result.Opponent, result.Score });
            Assert.That(result.Opponent.width, Is.GreaterThanOrEqualTo(158f));
            Assert.That(result.Score.width, Is.GreaterThanOrEqualTo(110f));
            var upcoming = new CupRoundLayout(row, false);
            LayoutAssert.Separate(row, new[] { upcoming.Round, upcoming.Opponent });
        }
        LayoutAssert.Separate(view.Body, rounds);
    }

    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(820, 680)]
    public void StandingsKeepTheTabsAndHeadingClearOfAllSixteenClubs(int width, int height)
    {
        var panel = new Rect(56, 27, width, height);
        var page = new CompetitionLayout(panel, new HubHeaderLayout(panel, true, true).BodyTop);
        // Two tabs switch divisions. Saving a previous season adds another pair to switch years.
        foreach (int tabs in new[] { 0, 2, 4 })
        {
            int count = WorldDatabase.ClubsPerLeague;
            var table = new LeagueTableLayout(page, count, tabs > 0, tabs == 4);
            Assert.That(table.TabCount, Is.EqualTo(tabs));
            var regions = new List<Rect> { table.Header, table.Viewport };
            for (int i = 0; i < tabs; i++)
            {
                var button = table.Tab(i);
                Assert.That(button.height, Is.GreaterThanOrEqualTo(40f));
                Assert.That(button.width, Is.GreaterThanOrEqualTo(60f));
                regions.Add(button);
            }
            LayoutAssert.Separate(page.Body, regions);
            Assert.That(table.Content.width, Is.LessThanOrEqualTo(table.Viewport.width));
            Assert.That(table.Row(0).height, Is.LessThanOrEqualTo(table.Viewport.height));
            var rows = new List<Rect>();
            for (int i = 0; i < count; i++)
                rows.Add(table.Row(i));
            LayoutAssert.Separate(table.Content, rows);
            Assert.That(rows[count - 1].yMax, Is.EqualTo(table.Content.height).Within(.001f));
            var cells = new List<Rect>();
            for (int i = 0; i < 8; i++)
                cells.Add(table.Cell(rows[0], i));
            LayoutAssert.Separate(rows[0], cells);
            Assert.That(cells[1].width, Is.GreaterThanOrEqualTo(140f));
            Assert.That(cells[0].x, Is.GreaterThan(4f), "Promotion/relegation stripe covers the rank");
        }
    }

    [TestCase(272, 458, 1)]
    [TestCase(448, 208, CareerCupSystem.MaxHonours)]
    [TestCase(820, 680, CareerCupSystem.MaxHonours)]
    public void LastTrophyIsReachableAtTheEndOfTheList(int width, int height, int count)
    {
        var panel = new Rect(41, 13, width, height);
        var layout = new CompetitionLayout(panel, new HubHeaderLayout(panel, true, true).BodyTop);
        var content = layout.Honours(count);
        var rows = new List<Rect>();
        for (int i = 0; i < count; i++)
            rows.Add(layout.Honour(content, i));
        LayoutAssert.Separate(content, rows);
        Assert.That(rows[count - 1].yMax, Is.EqualTo(content.height).Within(.001f));
        // The list should give up horizontal space only when it needs a vertical scrollbar.
        Assert.That(content.width < layout.Body.width, Is.EqualTo(content.height > layout.Body.height));
    }
}
