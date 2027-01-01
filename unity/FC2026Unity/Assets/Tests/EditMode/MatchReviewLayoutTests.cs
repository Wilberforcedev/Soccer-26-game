using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class MatchReviewLayoutTests
{
    // Adjacent rows can share an edge with subpixel rounding differences.
    private const float Epsilon = .001f;

    [TestCase(0, 0, 568, 320)]
    [TestCase(47, 12, 750, 357)]
    [TestCase(0, 0, 1024, 768)]
    [TestCase(0, 0, 1920, 1080)]
    public void ReviewFitsWithEmptyFullAndPagedGoalLists(int x, int y, int width, int height)
    {
        var safe = new Rect(x, y, width, height);
        Inside(safe, MatchReviewLayout.GoalCard(safe));
        int capacity = new MatchReviewLayout(safe, 0).Rows;
        Assert.That(capacity, Is.Positive);
        // One goal beyond the initial capacity introduces a pager that can itself reduce the row count.
        foreach (int goals in new[] { 0, capacity, capacity + 1, 23 })
        {
            var view = new MatchReviewLayout(safe, goals);
            Inside(safe, view.Panel);
            var areas = new[] { view.Header, view.Score, view.StatsTab, view.GoalsTab, view.Content, view.Actions };
            for (int i = 0; i < areas.Length; i++)
            {
                Inside(view.Panel, areas[i]);
                for (int j = 0; j < i; j++)
                    Assert.That(areas[i].Overlaps(areas[j]), Is.False, $"{areas[i]} overlaps {areas[j]}");
            }

            for (int i = 0; i < 5; i++)
            {
                Inside(view.Actions, view.Action(i));
                if (i > 0)
                    Assert.That(view.Action(i).yMin, Is.GreaterThan(view.Action(i - 1).yMax));
            }

            Assert.That(view.Rows, Is.Positive);
            Assert.That(view.Pages * view.Rows, Is.GreaterThanOrEqualTo(goals));
            if (goals > 0)
                Assert.That((view.Pages - 1) * view.Rows, Is.LessThan(goals), "Empty last page");
            if (goals <= capacity)
            {
                Assert.That(view.Pages, Is.EqualTo(1));
                Assert.That(view.Pager, Is.EqualTo(Rect.zero));
            }
            else
            {
                Assert.That(view.Pages, Is.GreaterThan(1));
                Inside(view.Content, view.Pager);
            }
            for (int i = 0; i < view.Rows && i < goals; i++)
            {
                var row = view.GoalRow(i);
                Inside(view.Content, row);
                if (i > 0)
                    Assert.That(row.yMin + Epsilon, Is.GreaterThanOrEqualTo(view.GoalRow(i - 1).yMax));
                if (view.Pages > 1)
                    Assert.That(row.yMax, Is.LessThan(view.Pager.yMin));
            }
        }
    }

    [TestCase(352, 208)]
    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(540, 380)]
    [TestCase(820, 680)]
    public void SavedReportsShareTheHubHeaderAndLeaveRoomForBothPagers(int width, int height)
    {
        var panel = new Rect(39, 15, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var view = MatchReviewLayout.ForReports(panel, 24);
        Assert.That(view.Score.y, Is.EqualTo(header.BodyTop));
        Assert.That(view.Score.x, Is.EqualTo(header.Divider.x));
        Assert.That(view.Score.xMax, Is.EqualTo(header.Divider.xMax));
        LayoutAssert.Separate(panel, new[] { header.Back, header.Title, header.Subtitle, header.Divider,
            view.Score, view.StatsTab, view.GoalsTab, view.Content, view.Actions });
        Assert.That(view.ActionCount, Is.InRange(2, 4));
        for (int i = 0; i < view.ActionCount; i++)
        {
            var row = view.Action(i);
            LayoutAssert.Inside(view.Actions, row);
            Assert.That(row.height, Is.GreaterThanOrEqualTo(40f));
            if (i > 0)
                Assert.That(row.y, Is.GreaterThan(view.Action(i - 1).yMax));
        }
        Assert.That(view.Pages * view.Rows, Is.GreaterThanOrEqualTo(24));
        LayoutAssert.Inside(view.Content, view.Pager);
        for (int i = 0; i < view.Rows; i++)
        {
            var row = view.GoalRow(i);
            LayoutAssert.Inside(view.Content, row);
            Assert.That(row.height, Is.GreaterThanOrEqualTo(32f));
            Assert.That(row.yMax, Is.LessThan(view.Pager.y));
        }
    }

    private static void Inside(Rect parent, Rect child)
    {
        Assert.That(child.width > 0f && child.height > 0f, Is.True, $"Empty area {child}");
        Assert.That(child.xMin >= parent.xMin - Epsilon && child.xMax <= parent.xMax + Epsilon &&
                    child.yMin >= parent.yMin - Epsilon && child.yMax <= parent.yMax + Epsilon,
                    Is.True, $"{child} outside {parent}");
    }
}
