using System.Linq;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class FacilityLayoutTests
{
    [TestCase(22, 10, 448, 208)]
    [TestCase(24, 12, 382, 228)]
    [TestCase(30, 17, 536, 268)]
    [TestCase(28, 10, 272, 458)]
    [TestCase(12, 10, 288, 536)]
    [TestCase(10, 10, 548, 300)]
    [TestCase(57, 22, 730, 337)]
    [TestCase(12, 12, 780, 400)]
    [TestCase(42, 109, 940, 550)]
    [TestCase(140, 32, 820, 680)]
    public void CostsAndActionsStaySeparatedFromTheTrainingList(int x, int y, int width, int height)
    {
        var panel = new Rect(x, y, width, height);
        var view = new FacilityLayout(panel);
        var header = new HubHeaderLayout(panel, true, true, view.LoadReserve);
        LayoutAssert.Separate(panel, new[] { header.Back, header.Title, header.Subtitle, header.Divider,
            view.Load, view.Body, view.Status, view.Footer });
        LayoutAssert.Separate(view.Body, new[] { view.Card(0), view.Card(1) });
        for (int i = 0; i < 2; i++)
        {
            var upgrade = view.Upgrade(i);
            LayoutAssert.Inside(view.Card(i), upgrade);
            Assert.That(upgrade.height, Is.GreaterThanOrEqualTo(40f));
            Assert.That(upgrade.y - view.Card(i).y, Is.GreaterThanOrEqualTo(width >= 548 ? 100f : 34f));
            // Confirm occupies the second footer slot. It must stay clear of the upgrade button that opened it.
            Assert.That(upgrade.Overlaps(view.Action(1, 2)), Is.False);
        }

        foreach (int count in new[] { 2, 4 })
        {
            var actions = Enumerable.Range(0, count).Select(i => view.Action(i, count)).ToArray();
            LayoutAssert.Separate(view.Footer, actions);
            Assert.That(actions.All(a => a.width >= (width >= 548 ? 90f : 60f) && a.height >= 40f), Is.True);
        }
        Assert.That(view.Load.height, Is.GreaterThanOrEqualTo(40f));
        Assert.That(view.Rows, Is.InRange(height >= 300 ? 3 : 1, 8));
        Assert.That(view.Row(0).height, Is.GreaterThanOrEqualTo(40f));
        LayoutAssert.Separate(view.Body, new[] { view.Columns }.Concat(Enumerable.Range(0, view.Rows).Select(view.Row)).ToArray());
    }
}
