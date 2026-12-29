using System.Linq;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class FacilityLayoutTests
{
    [TestCase(10, 10, 548, 300)]
    [TestCase(57, 22, 730, 337)]
    [TestCase(12, 12, 780, 400)]
    [TestCase(42, 109, 940, 550)]
    public void CostsAndActionsStaySeparatedFromTheTrainingList(int x, int y, int width, int height)
    {
        var panel = new Rect(x, y, width, height);
        var view = new FacilityLayout(panel);
        Separate(panel, view.Title, view.Balance, view.Body, view.Status, view.Footer);
        Separate(view.Body, view.Card(0), view.Card(1));
        for (int i = 0; i < 2; i++)
        {
            var upgrade = view.Upgrade(i);
            Separate(view.Card(i), upgrade);
            Assert.That(upgrade.height, Is.GreaterThanOrEqualTo(40f));
            Assert.That(upgrade.y - view.Card(i).y, Is.GreaterThan(100f));
        }

        // Confirmation, club navigation and squad training each use a
        // different number of actions in the same fixed footer.
        foreach (var count in new[] { 2, 3, 5 })
        {
            var actions = Enumerable.Range(0, count).Select(i => view.Action(i, count)).ToArray();
            Separate(view.Footer, actions);
            Assert.That(actions.All(a => a.width >= 90f && a.height >= 40f), Is.True);
        }
        Assert.That(view.Balance.height, Is.GreaterThanOrEqualTo(40f));
        Assert.That(view.Rows, Is.InRange(3, 8));
        Assert.That(view.Row(0).height, Is.GreaterThanOrEqualTo(40f));
        Separate(view.Body, new[] { view.Columns }.Concat(Enumerable.Range(0, view.Rows).Select(view.Row)).ToArray());
    }

    private static void Separate(Rect parent, params Rect[] areas)
    {
        for (int i = 0; i < areas.Length; i++)
        {
            var area = areas[i];
            Assert.That(area.width > 0f && area.height > 0f, Is.True);
            Assert.That(area.xMin >= parent.xMin - .001f && area.xMax <= parent.xMax + .001f &&
                        area.yMin >= parent.yMin - .001f && area.yMax <= parent.yMax + .001f, Is.True,
                        $"{area} outside {parent}");
            for (int j = 0; j < i; j++)
                Assert.That(area.Overlaps(areas[j]), Is.False, $"{area} overlaps {areas[j]}");
        }
    }
}
