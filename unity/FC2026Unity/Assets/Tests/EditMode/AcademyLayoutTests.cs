using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class AcademyLayoutTests
{
    [TestCase(10, 10, 548, 300)]
    [TestCase(57, 22, 730, 337)]
    [TestCase(42, 109, 940, 550)]
    [TestCase(490, 265, 940, 550)]
    public void IntakeKeepsChoicesAndConfirmationInsideTheSafePanel(int x, int y, int width, int height)
    {
        var panel = new Rect(x, y, width, height);
        var layout = new AcademyLayout(panel);
        CheckAreas(panel, layout.Header, layout.List, layout.Details, layout.Back, layout.Promote);
        CheckAreas(layout.List, layout.Row(0), layout.Row(1), layout.Row(2), layout.Row(3));
        CheckAreas(layout.Details, layout.Identity, layout.Terms, layout.Hint,
            layout.Attribute(0), layout.Attribute(1), layout.Attribute(2),
            layout.Attribute(3), layout.Attribute(4), layout.Attribute(5));
        Assert.That(layout.Row(0).height, Is.GreaterThanOrEqualTo(40f));
        Assert.That(layout.Promote.height, Is.GreaterThanOrEqualTo(40f));
        Assert.That(layout.Back.height, Is.GreaterThanOrEqualTo(40f));
    }

    private static void CheckAreas(Rect container, params Rect[] areas)
    {
        for (int i = 0; i < areas.Length; i++)
        {
            var area = areas[i];
            Assert.That(area.width > 0f && area.height > 0f, Is.True);
            Assert.That(area.xMin >= container.xMin - .001f && area.xMax <= container.xMax + .001f &&
                        area.yMin >= container.yMin - .001f && area.yMax <= container.yMax + .001f,
                        Is.True, $"{area} outside {container}");
            for (int j = 0; j < i; j++)
                Assert.That(area.Overlaps(areas[j]), Is.False, $"{area} overlaps {areas[j]}");
        }
    }
}
