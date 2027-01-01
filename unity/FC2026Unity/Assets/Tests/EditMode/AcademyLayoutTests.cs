using System.Collections.Generic;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class AcademyLayoutTests
{
    [TestCase(22, 18, 448, 208)]
    [TestCase(37, 18, 382, 228)]
    [TestCase(22, 18, 272, 458)]
    [TestCase(22, 18, 288, 536)]
    [TestCase(10, 10, 536, 268)]
    [TestCase(10, 10, 548, 300)]
    [TestCase(57, 22, 730, 337)]
    [TestCase(42, 109, 940, 550)]
    [TestCase(490, 265, 940, 550)]
    [TestCase(150, 65, 820, 680)]
    public void IntakeKeepsChoicesAndConfirmationInsideTheSafePanel(int x, int y, int width, int height)
    {
        var panel = new Rect(x, y, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var intake = new AcademyLayout(panel);
        foreach (bool confirming in new[] { false, true })
        {
            var view = new AcademyLayout(panel, confirming);
            var regions = new List<Rect> { header.Back, header.Title, header.Subtitle, header.Divider,
                view.Details, view.Promote };
            Assert.That(view.Promote.height, Is.GreaterThanOrEqualTo(40f));
            if (confirming)
            {
                regions.Add(view.Cancel);
                // Compare both screens at the same coordinates so a second tap on Promote cannot confirm the signing.
                Assert.That(view.Promote.Overlaps(intake.Promote), Is.False);
            }
            else if (view.ShowList)
            {
                regions.Add(view.List);
                LayoutAssert.Separate(view.List, new[] { view.Row(0), view.Row(1), view.Row(2), view.Row(3) });
                Assert.That(view.Row(0).height, Is.GreaterThanOrEqualTo(40f));
            }
            else
            {
                regions.AddRange(new[] { view.Previous, view.Page, view.Next });
                Assert.That(view.Previous.width, Is.GreaterThanOrEqualTo(40f));
                Assert.That(view.Next.width, Is.GreaterThanOrEqualTo(40f));
            }
            LayoutAssert.Separate(panel, regions);
            LayoutAssert.Separate(view.Details, new[] { view.Identity, view.Terms, view.Hint,
                view.Attribute(0), view.Attribute(1), view.Attribute(2),
                view.Attribute(3), view.Attribute(4), view.Attribute(5) });
            Assert.That(view.Attribute(0).height, Is.GreaterThanOrEqualTo(14f));
        }
    }
}
