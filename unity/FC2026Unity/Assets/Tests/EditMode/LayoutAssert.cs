using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

internal static class LayoutAssert
{
    internal static void Inside(Rect parent, Rect child)
    {
        // Allow rounding at the outer edge. Separate still rejects overlap between neighbouring controls.
        const float tolerance = .001f;
        Assert.That(child.width > 0f && child.height > 0f, Is.True, $"Empty area {child}");
        Assert.That(child.xMin >= parent.xMin - tolerance && child.xMax <= parent.xMax + tolerance &&
                    child.yMin >= parent.yMin - tolerance && child.yMax <= parent.yMax + tolerance,
                    Is.True, $"{child} outside {parent}");
    }

    internal static void Separate(Rect parent, IList<Rect> areas)
    {
        for (int i = 0; i < areas.Count; i++)
        {
            Inside(parent, areas[i]);
            for (int j = 0; j < i; j++)
                Assert.That(areas[i].Overlaps(areas[j]), Is.False, $"{areas[i]} overlaps {areas[j]}");
        }
    }
}
