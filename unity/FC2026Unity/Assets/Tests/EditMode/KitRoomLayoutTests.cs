using System.Collections.Generic;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class KitRoomLayoutTests
{
    [TestCase(448, 208)]
    [TestCase(382, 228)]
    [TestCase(536, 268)]
    [TestCase(272, 458)]
    [TestCase(288, 536)]
    [TestCase(400, 320)]
    [TestCase(560, 375)]
    [TestCase(820, 680)]
    public void AllSlotsAndPalettesFitBesideOrBelowThePreview(int width, int height)
    {
        var panel = new Rect(57f, 12f, width, height);
        var header = new HubHeaderLayout(panel, true, true);
        var view = new KitRoomLayout(panel, header.BodyTop, 4, 6);
        var areas = new List<Rect> { header.Back, header.Title, header.Subtitle, header.Divider, view.Preview };
        for (int i = 0; i < 4; i++)
        {
            var tab = view.Tab(i);
            Assert.That(tab.width, Is.GreaterThanOrEqualTo(60f));
            Assert.That(tab.height, Is.GreaterThanOrEqualTo(40f));
            areas.Add(tab);
        }
        for (int i = 0; i < 6; i++)
        {
            var preset = view.Palette(i);
            Assert.That(preset.Card.width, Is.GreaterThanOrEqualTo(60f));
            Assert.That(preset.Card.height, Is.GreaterThanOrEqualTo(40f));
            Assert.That(preset.Label.height, Is.GreaterThanOrEqualTo(28f));
            // Check the selection marker inside every card so it cannot cover a swatch or the palette name.
            LayoutAssert.Separate(preset.Card, new[] { preset.Primary, preset.Secondary, preset.Label, preset.Marker });
            areas.Add(preset.Card);
        }
        LayoutAssert.Separate(panel, areas);
        LayoutAssert.Separate(view.Preview, new[] { view.Shirt, view.SlotName, view.PaletteName,
            view.Colour(0), view.Colour(1) });
        Assert.That(view.Shirt.width, Is.EqualTo(view.Shirt.height));
        Assert.That(view.Shirt.width, Is.GreaterThanOrEqualTo(60f));
        Assert.That(view.PaletteName.width, Is.GreaterThanOrEqualTo(84f));
        Assert.That(view.PaletteName.height, Is.GreaterThanOrEqualTo(28f));
        Assert.That(view.Colour(0).height, Is.GreaterThanOrEqualTo(16f));
    }
}
