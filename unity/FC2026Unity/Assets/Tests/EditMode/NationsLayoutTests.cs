using System.Linq;
using FC2026.Core;
using NUnit.Framework;
using UnityEngine;

[TestFixture(352, 208)]
[TestFixture(448, 208)]
[TestFixture(382, 228)]
[TestFixture(536, 268)]
[TestFixture(272, 458)]
[TestFixture(288, 536)]
[TestFixture(820, 680)]
[TestFixture(548, 300)]
[TestFixture(700, 320)]
[TestFixture(860, 400)]
[TestFixture(940, 550)]
public sealed class NationsLayoutTests
{
    private readonly Rect panel;
    private readonly HubHeaderLayout header;

    public NationsLayoutTests(int width, int height)
    {
        panel = new Rect(57f, 21f, width, height);
        header = new HubHeaderLayout(panel, true, true);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void ActionsStayClearOfTheHeaderAndContent(int count)
    {
        var view = new NationsLayout(panel, header.BodyTop, count);
        LayoutAssert.Separate(panel, new[]
        {
            header.Back, header.Title, header.Subtitle, header.Divider, view.Body, view.Status, view.Footer
        });
        var actions = Enumerable.Range(0, count).Select(view.Action).ToArray();
        LayoutAssert.Separate(view.Footer, actions);
        Assert.That(actions.All(button => button.width >= 80f && button.height >= 40f), Is.True);
    }

    [Test]
    public void ASecondTapOnSimulateCancelsInsteadOfSaving()
    {
        var overview = new NationsLayout(panel, header.BodyTop, 4);
        var review = new NationsLayout(panel, header.BodyTop, 2);
        LayoutAssert.Separate(review.Footer, new[] { review.Cancel, review.Confirm });
        // Simulate uses slot 2. Keep Confirm over Kick Off in slot 3, even when the footer wraps.
        Assert.That(review.Confirm.Overlaps(overview.Action(2)), Is.False);
        Assert.That(review.Cancel.Contains(overview.Action(2).center), Is.True);
        Assert.That(review.Confirm.Contains(overview.Action(3).center), Is.True);
    }

    [Test]
    public void AllCupRoundsAndTiesFitTheBody()
    {
        var view = new NationsLayout(panel, header.BodyTop, 4);
        LayoutAssert.Separate(view.Body, new[] { view.Hero, view.Stage(0), view.Stage(1), view.Stage(2) });
        Assert.That(view.Stage(0).height, Is.GreaterThanOrEqualTo(14f));

        var draw = new NationsLayout(panel, header.BodyTop, CareerNationsCup.Rounds);
        for (int ties = 4; ties > 0; ties /= 2)
            LayoutAssert.Separate(draw.Body, Enumerable.Range(0, ties).Select(i => draw.Tie(i, ties)).ToArray());
    }

    [Test]
    public void BothCallUpListsHaveRoomForASelectablePlayer()
    {
        var view = new NationsLayout(panel, header.BodyTop, 3);
        var starters = view.ListViewport(false);
        var candidates = view.ListViewport(true);
        LayoutAssert.Separate(view.Body, new[] { view.ListHeading(false), starters, view.ListHeading(true), candidates });
        Assert.That(starters.height, Is.GreaterThanOrEqualTo(view.PlayerHeight));
        Assert.That(candidates.height, Is.GreaterThanOrEqualTo(view.PlayerHeight));
        if (panel.width < 350f)
            Assert.That(starters.yMax, Is.LessThan(candidates.yMin));
        else
            Assert.That(starters.xMax, Is.LessThan(candidates.xMin));

        var row = view.PlayerRow(0);
        LayoutAssert.Inside(new Rect(0f, 0f, starters.width, starters.height), row);
        var player = new CallUpRow(row);
        var fields = new[] { player.Name, player.Detail, player.Rating };
        if (player.Portrait.width > 0f)
            fields = fields.Append(player.Portrait).ToArray();
        LayoutAssert.Separate(row, fields);
        Assert.That(row.height, Is.GreaterThanOrEqualTo(40f));
        Assert.That(player.Name.width, Is.GreaterThanOrEqualTo(100f));
    }
}
