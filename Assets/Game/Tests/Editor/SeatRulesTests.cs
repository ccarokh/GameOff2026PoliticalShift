using NUnit.Framework;
using PoliticalShift.Seating;
using UnityEngine;

/**
 * #3537: sitting down on a bench - the spot along it is where the player looks (or, looking
 * along it or away, the nearest one), never right at its ends; a bench without a backrest is
 * sat on facing the side the player stands on. In the sit point's space: x along the bench,
 * the second coordinate (z) its front.
 */
public class SeatRulesTests
{
    private const float Half = 1f;
    private const float Margin = 0.35f;

    [Test]
    public void BenchSpot_IsWhereThePlayerLooks()
    {
        // Standing 1 m in front at x = -0.2, looking down at the bench a bit to the right.
        float spot = SeatRules.BenchSpot(new Vector2(-0.2f, 1f), new Vector2(0.4f, -1f), Half, Margin);

        Assert.AreEqual(0.2f, spot, 1e-4f);
    }

    [Test]
    public void BenchSpot_FromBehind_IsWhereThePlayerLooksToo()
    {
        float spot = SeatRules.BenchSpot(new Vector2(0.3f, -1f), new Vector2(0f, 1f), Half, Margin);

        Assert.AreEqual(0.3f, spot, 1e-4f);
    }

    [Test]
    public void BenchSpot_NeverAtTheVeryEnd()
    {
        Assert.AreEqual(Half - Margin, SeatRules.BenchSpot(new Vector2(0f, 1f), new Vector2(3f, -1f), Half, Margin), 1e-4f);
        Assert.AreEqual(-(Half - Margin), SeatRules.BenchSpot(new Vector2(-2f, 1f), new Vector2(0f, -1f), Half, Margin), 1e-4f);
    }

    [Test]
    public void BenchSpot_LookingAlongOrAway_IsTheNearestSpot()
    {
        Assert.AreEqual(0.4f, SeatRules.BenchSpot(new Vector2(0.4f, 1f), new Vector2(1f, 0f), Half, Margin), 1e-4f, "along the bench");
        Assert.AreEqual(-0.1f, SeatRules.BenchSpot(new Vector2(-0.1f, 1f), new Vector2(0f, 1f), Half, Margin), 1e-4f, "away from it");
    }

    [Test]
    public void BenchSpot_ShorterThanTwoMargins_IsTheMiddle()
    {
        Assert.AreEqual(0f, SeatRules.BenchSpot(new Vector2(0.2f, 1f), new Vector2(0f, -1f), 0.3f, Margin), 1e-4f);
    }

    [Test]
    public void FacesBack_OnlyWithoutABackrest_FromBehind()
    {
        Assert.IsFalse(SeatRules.FacesBack(true, 0.8f), "in front: facing forward");
        Assert.IsTrue(SeatRules.FacesBack(true, -0.8f), "behind: turned round");
        Assert.IsFalse(SeatRules.FacesBack(false, -0.8f), "a backrest: always forward");
    }

    // #3556: a figure sitting on the bench takes a stretch of it (middle, half width).
    private const float Limit = 0.55f;

    [Test]
    public void FreeSpot_NothingBlocked_IsTheWantedSpot()
    {
        Assert.IsTrue(SeatRules.FreeSpot(0.2f, Limit, null, out float spot));
        Assert.AreEqual(0.2f, spot, 1e-4f);
        Assert.IsTrue(SeatRules.FreeSpot(0.9f, Limit, new Vector2[0], out spot));
        Assert.AreEqual(Limit, spot, 1e-4f, "kept on the bench");
    }

    [Test]
    public void FreeSpot_OutsideTheFigure_IsTheWantedSpot()
    {
        Assert.IsTrue(SeatRules.FreeSpot(-0.3f, Limit, new[] { new Vector2(0.5f, 0.55f) }, out float spot));
        Assert.AreEqual(-0.3f, spot, 1e-4f);
    }

    [Test]
    public void FreeSpot_OnTheFigure_IsBesideIt()
    {
        // The courtyard bench: the figure at 0.5 takes -0.05..1.05; the outer edge is off the bench.
        Vector2[] figure = { new(0.5f, 0.55f) };
        Assert.IsTrue(SeatRules.FreeSpot(0.3f, Limit, figure, out float spot));
        Assert.AreEqual(-0.05f, spot, 1e-4f);
        Assert.IsTrue(SeatRules.FreeSpot(0.9f, Limit, figure, out spot));
        Assert.AreEqual(-0.05f, spot, 1e-4f, "from the far end too");
    }

    [Test]
    public void FreeSpot_SkipsEdgesInsideAnotherFigure()
    {
        // Two figures side by side: the gap between them is taken, the nearest free edge is outside both.
        Vector2[] figures = { new(-0.1f, 0.3f), new(0.4f, 0.3f) };
        Assert.IsTrue(SeatRules.FreeSpot(0.15f, 1f, figures, out float spot));
        Assert.AreEqual(-0.4f, spot, 1e-4f);
    }

    [Test]
    public void FreeSpot_WholeBenchTaken_IsFalse()
    {
        Assert.IsFalse(SeatRules.FreeSpot(0f, Limit, new[] { new Vector2(0f, 0.8f) }, out _));
    }

    // #3611: a figure sits with the bottom of its body on the seat and its back against the backrest.
    [Test]
    public void SitterInset_BackAgainstTheBackrest_ElseLikeThePlayer()
    {
        Assert.AreEqual(0.05f, SeatRules.SitterInset(0.27f, 0.32f, 0f), 1e-4f, "a broad body: hips a little in front of the sit point");
        Assert.AreEqual(-0.07f, SeatRules.SitterInset(0.27f, 0.2f, 0f), 1e-4f, "a slim one: further back, still touching the backrest");
        Assert.AreEqual(0.15f, SeatRules.SitterInset(0f, 0.32f, 0.15f), 1e-4f, "no backrest: forward like the player");
        Assert.AreEqual(0f, SeatRules.SitterInset(0f, 0.32f, -1f), 1e-4f);
    }

    /// <summary>
    /// A figure sits no further out than leaves the end of the seat free (#3611): at the very
    /// end its body covered the seat, and from the end of the bench one saw it sitting over the
    /// dark side panel with no bench to be seen.
    /// </summary>
    [Test]
    public void SitterReach_LeavesTheEndOfTheSeatFree()
    {
        const float half = 0.9f, margin = 0.35f;
        float broad = SeatRules.SitterReach(half, margin, 0.32f);
        Assert.AreEqual(half - 0.32f - SeatRules.SitterEndClearance, broad, 1e-4f);
        Assert.GreaterOrEqual(half - (broad + 0.32f), SeatRules.SitterEndClearance - 1e-4f, "seat free at the end");
        Assert.Greater(SeatRules.SitterReach(half, margin, 0.2f), broad, "a slim one may sit further out");
        Assert.AreEqual(half - margin, SeatRules.SitterReach(half, margin, 0f), 1e-4f, "never further out than the bench's own margin");
        Assert.AreEqual(0f, SeatRules.SitterReach(0.4f, margin, 0.32f), "a short bench: the middle");
        Assert.AreEqual(0f, SeatRules.SitterReach(0f, margin, 0.32f), "a chair: its one place");
    }

    [Test]
    public void SitterRootHeight_PutsTheBottomOfTheBodyOnTheSurface()
    {
        // Hips 0.45 above the root in the sitting pose, the bottom 0.29 below the hips: the root 0.16 under the surface.
        float root = SeatRules.SitterRootHeight(0.475f, 0.45f, 0.29f);
        Assert.AreEqual(0.315f, root, 1e-4f);
        Assert.AreEqual(0.475f, root + 0.45f - 0.29f, 1e-4f, "the bottom of the body on the surface");
        Assert.AreEqual(1.315f, SeatRules.SitterRootHeight(1.475f, 0.45f, 0.29f), 1e-4f, "on a raised floor too");
    }

    [Test]
    public void TakesSitters_OnlyWithAKnownSurface()
    {
        Assert.IsTrue(SeatRules.TakesSitters(0.48f));
        Assert.IsFalse(SeatRules.TakesSitters(0f), "not measured: no figure sits there");
    }
}
