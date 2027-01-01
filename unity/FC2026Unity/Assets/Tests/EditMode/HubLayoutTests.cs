using System.Collections.Generic;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class HubLayoutTests
{
    // Panel sizes after the notch, system bars and outer margin have been removed.
    [TestCase(448, 208)]
    [TestCase(536, 268)]
    [TestCase(604, 288)]
    [TestCase(680, 340)]
    [TestCase(272, 440)]
    [TestCase(272, 441)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(358, 680)]
    [TestCase(400, 480)]
    [TestCase(400, 481)]
    [TestCase(600, 680)]
    [TestCase(679, 500)]
    [TestCase(680, 499)]
    [TestCase(680, 500)]
    [TestCase(820, 680)]
    public void EveryHomeButtonHasItsOwnSpaceWithOrWithoutACareer(int width, int height)
    {
        var panel = new Rect(52, 23, width, height);
        foreach (bool saved in new[] { false, true })
        {
            var home = new HomeLayout(panel, saved);
            var buttons = new List<Rect> { home.Play, home.Career };
            for (int i = 0; i < 6; i++)
                buttons.Add(home.Shortcut(i));
            foreach (var button in buttons)
            {
                Assert.That(button.height, Is.GreaterThanOrEqualTo(36f));
                Assert.That(button.width, Is.GreaterThanOrEqualTo(112f));
            }

            var regions = new List<Rect>(buttons) { home.Title, home.Subtitle, home.Divider };
            if (home.ShowCards)
            {
                regions.Add(home.Season);
                regions.Add(home.Club);
                Assert.That(home.Club.height, Is.GreaterThanOrEqualTo(196f));
                if (saved)
                {
                    regions.Add(home.Budget);
                    regions.Add(home.Fixture);
                    Assert.That(home.Fixture.height, Is.GreaterThanOrEqualTo(140f));
                }
            }
            else if (home.Club.height > 0f)
            {
                regions.Add(home.Club);
                if (saved)
                    regions.Add(home.Fixture);
                foreach (var button in buttons)
                    Assert.That(button.height, Is.GreaterThanOrEqualTo(40f));
            }
            if (!saved)
                Assert.That(home.Fixture, Is.EqualTo(Rect.zero));
            LayoutAssert.Separate(panel, regions);
        }
    }

    [TestCase(272, 441)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(358, 680)]
    [TestCase(400, 481)]
    [TestCase(600, 680)]
    public void PortraitHomeShowsBothTeamsAbovePlayAndReclaimsMissingFixtureSpace(int width, int height)
    {
        var panel = new Rect(31, 49, width, height);
        var home = new HomeLayout(panel, true);
        Assert.That(home.Club.yMax, Is.LessThan(home.Fixture.y));
        Assert.That(home.Fixture.yMax, Is.LessThan(home.Play.y));
        foreach (var card in new[] { home.Club, home.Fixture })
        {
            var row = new HomeTeamRow(card);
            LayoutAssert.Separate(card, new[] { row.Crest, row.Caption, row.Name });
            Assert.That(row.Crest.width, Is.GreaterThanOrEqualTo(36f));
            Assert.That(row.Name.width, Is.GreaterThanOrEqualTo(174f));
            Assert.That(row.Name.height, Is.GreaterThanOrEqualTo(22f));
        }

        var idle = new HomeLayout(panel, false);
        Assert.That(idle.Club, Is.EqualTo(home.Club));
        Assert.That(idle.Fixture, Is.EqualTo(Rect.zero));
        Assert.That(idle.Play.y, Is.EqualTo(home.Fixture.y));
    }

    [TestCase(448, 208)]
    [TestCase(536, 268)]
    [TestCase(272, 440)]
    [TestCase(400, 480)]
    public void CompactHomeKeepsTheMenuWhenTwoTeamRowsWouldCrowdTheButtons(int width, int height)
    {
        var panel = new Rect(31, 49, width, height);
        var home = new HomeLayout(panel, true);
        Assert.That(home.Club, Is.EqualTo(Rect.zero));
        Assert.That(home.Fixture, Is.EqualTo(Rect.zero));
        Assert.That(home.Play.y, Is.EqualTo(home.Divider.yMax + HubLayout.Gap(panel)));
    }

    [TestCase(448, 208)]
    [TestCase(536, 268)]
    [TestCase(580, 339)]
    [TestCase(548, 340)]
    [TestCase(548, 380)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(680, 469)]
    [TestCase(680, 470)]
    [TestCase(820, 600)]
    [TestCase(820, 680)]
    public void DashboardShowsTheFixtureAndAllDestinationsWithoutScrolling(int width, int height)
    {
        var panel = new Rect(47, 19, width, height);
        CheckDashboard(panel, 0);
        CheckDashboard(panel, 3);
        CheckDashboard(panel, CareerMatchReport.MaxReports);
    }

    private static void CheckDashboard(Rect panel, int reportCount)
    {
        var header = new HubHeaderLayout(panel, true, true);
        var view = new DashboardLayout(panel, header.BodyTop, true, reportCount);
        var regions = new List<Rect> { view.Notice, view.Fixture };
        Assert.That(view.Fixture.height, Is.GreaterThanOrEqualTo(40f));
        Assert.That(view.Form.Count, Is.EqualTo(Mathf.Min(5, reportCount)));
        if (reportCount == 0)
            Assert.That(view.Form.Bounds, Is.EqualTo(Rect.zero));
        else
        {
            regions.Add(view.Form.Bounds);
            var badges = new List<Rect> { view.Form.Label };
            for (int i = 0; i < view.Form.Count; i++)
            {
                var badge = view.Form.Badge(i);
                Assert.That(badge.width, Is.GreaterThanOrEqualTo(26f));
                Assert.That(badge.height, Is.GreaterThanOrEqualTo(24f));
                if (i > 0)
                    Assert.That(badge.xMax, Is.LessThan(view.Form.Badge(i - 1).x));
                badges.Add(badge);
            }
            LayoutAssert.Separate(view.Form.Bounds, badges);
        }
        if (!view.Compact)
        {
            header = new HubHeaderLayout(panel, true, true, panel.xMax - view.Budget.x);
            regions.Add(view.Budget);
            regions.Add(view.Record);
            regions.Add(view.Season);
            Assert.That(view.Fixture.height, Is.GreaterThanOrEqualTo(140f));
            if (panel.height >= 600)
                regions.Add(view.Transfer);
        }
        regions.AddRange(new[] { header.Back, header.Title, header.Subtitle, header.Divider });
        for (int i = 0; i < 8; i++)
        {
            var button = view.Action(i);
            Assert.That(button.height, Is.GreaterThanOrEqualTo(36f));
            Assert.That(button.width, Is.GreaterThanOrEqualTo(92f));
            regions.Add(button);
        }
        LayoutAssert.Separate(panel, regions);
    }

    [TestCase(448, 208)]
    [TestCase(536, 288)]
    [TestCase(272, 458)]
    [TestCase(680, 500)]
    [TestCase(820, 680)]
    public void ControlGuideLeavesBothBackAndPagingButtonsAccessible(int width, int height)
    {
        var panel = new Rect(38, 25, width, height);
        var header = new HubHeaderLayout(panel, true, false);
        var view = new SettingsLayout(panel, header.BodyTop, 5);
        var regions = new List<Rect> { header.Back, header.Title, header.Divider };
        if (view.PageCount > 1)
        {
            regions.Add(view.Previous);
                regions.Add(view.Page);
            regions.Add(view.Next);
            Assert.That(view.Previous.width, Is.GreaterThanOrEqualTo(44f));
        }
        Assert.That(view.PageCount * view.CardsPerPage, Is.GreaterThanOrEqualTo(5));
        Assert.That((view.PageCount - 1) * view.CardsPerPage, Is.LessThan(5));
        for (int i = 0; i < view.CardsPerPage; i++)
        {
            var card = view.Card(i);
            Assert.That(card.height, Is.GreaterThanOrEqualTo(88f));
            regions.Add(card);
        }
        LayoutAssert.Separate(panel, regions);
    }

    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(680, 500)]
    [TestCase(820, 680)]
    public void CareerPagesAlignWithTheSameHeader(int width, int height)
    {
        var panel = new Rect(39, 16, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var top = header.BodyTop;
        var areas = new[]
        {
            new DashboardLayout(panel, top, true).Notice,
            new CompetitionLayout(panel, top).Body,
            new FacilityLayout(panel).Body,
            new NationsLayout(panel, top, 4).Body,
            new PlayerProfileLayout(panel, true, 6).Viewport,
            new SettingsLayout(panel, top, 5).Card(0),
            new SquadLayout(panel, top).Body,
            new TransferLayout(panel, top).List,
            new ClubBrowserLayout(panel, top, true).Viewport
        };
        var footer = HubLayout.Footer(panel);
        var actions = new[]
        {
            new AcademyLayout(panel).Promote,
            new FacilityLayout(panel).Action(1, 2),
            new NationsLayout(panel, top, 4).Action(3),
            new PlayerProfileLayout(panel, true, 6).Action(2),
            new SquadLayout(panel, top).Footer(0)
        };
        foreach (var action in actions)
        {
            LayoutAssert.Inside(footer, action);
            Assert.That(action.height, Is.EqualTo(footer.height).Within(.001f));
        }

        // Compare the outer edges with the divider. Each page may leave a different gap below the header.
        foreach (var area in areas)
        {
            LayoutAssert.Inside(panel, area);
            Assert.That(area.x, Is.EqualTo(header.Divider.x).Within(.001f));
            Assert.That(area.xMax, Is.EqualTo(header.Divider.xMax).Within(.001f));
            Assert.That(area.y, Is.GreaterThanOrEqualTo(top));
        }
    }
}
