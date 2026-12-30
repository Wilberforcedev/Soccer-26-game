using System.Linq;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

public sealed class NationsLayoutTests
{
    [TestCase(10, 10, 548, 300)]
    [TestCase(72, 16, 700, 320)]
    [TestCase(30, 20, 860, 400)]
    [TestCase(108, 60, 940, 550)]
    public void CallUpsDrawAndActionsStayWithinTheSafePanel(int x, int y, int width, int height)
    {
        var panel = new Rect(x, y, width, height);
        var layout = new NationsLayout(panel);
        Separate(panel, layout.Back, layout.Title, layout.Record, layout.Body, layout.Status, layout.Footer);
        Separate(layout.Body, layout.Players(false), layout.Players(true));
        Separate(layout.Body, layout.Hero, layout.Stage(0), layout.Stage(1), layout.Stage(2));
        Assert.GreaterOrEqual(layout.Back.height, 40);
        Assert.GreaterOrEqual(layout.PlayerHeight - 2, 40);
        Assert.Greater(layout.Players(true).height - layout.HeadingHeight, layout.PlayerHeight * 2);
        for (int count = 1; count <= 4; count++)
        {
            var actions = Enumerable.Range(0, count).Select(i => layout.Action(i, count)).ToArray();
            Separate(layout.Footer, actions);
            Assert.IsTrue(actions.All(rect => rect.width >= 95 && rect.height >= 40));
            Separate(layout.Body, Enumerable.Range(0, count).Select(i => layout.Tie(i, count)).ToArray());
        }
    }

    private static void Separate(Rect outer, params Rect[] children)
    {
        for (int i = 0; i < children.Length; i++)
        {
            var rect = children[i];
            Assert.IsTrue(rect.width > 0 && rect.height > 0);
            Assert.IsTrue(rect.xMin >= outer.xMin - .01f && rect.xMax <= outer.xMax + .01f &&
                rect.yMin >= outer.yMin - .01f && rect.yMax <= outer.yMax + .01f);
            for (int j = 0; j < i; j++)
                Assert.IsFalse(rect.Overlaps(children[j]));
        }
    }
}
