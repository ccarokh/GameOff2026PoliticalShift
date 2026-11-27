using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

public class VoterBodySizeTests
{
    private static readonly Vector2 CatalogWidth = new(0.9f, 1.1f);
    private static readonly Vector2 CatalogHeight = new(0.85f, 1.15f);

    [Test]
    public void SmallestAndBiggestBody_MapOntoTheRangeEnds()
    {
        VoterBodySize size = VoterBodySize.Default;

        Vector2 small = size.SizeFor(new Vector2(0.9f, 0.85f), CatalogWidth, CatalogHeight);
        Vector2 big = size.SizeFor(new Vector2(1.1f, 1.15f), CatalogWidth, CatalogHeight);

        Assert.AreEqual(0.6f, small.x, 1e-4f);
        Assert.AreEqual(1.65f, small.y, 1e-4f);
        Assert.AreEqual(0.7f, big.x, 1e-4f);
        Assert.AreEqual(1.85f, big.y, 1e-4f);
    }

    [Test]
    public void DefaultVoter_IsNarrowerThanOneDoorLeafAndAboutPlayerSized()
    {
        VoterBodySize size = VoterBodySize.Default;

        Assert.Less(size.Width.y, 0.92f, "one leaf of the entrance door is 0.92 m wide");
        Assert.Less(size.Height.y, size.MaxHeight);
        Assert.Less(size.MaxHeight, 2f);
    }

    [Test]
    public void OutsideTheCatalogRange_IsClamped()
    {
        Vector2 body = VoterBodySize.Default.SizeFor(new Vector2(2f, 0.1f), CatalogWidth, CatalogHeight);

        Assert.AreEqual(0.7f, body.x, 1e-4f);
        Assert.AreEqual(1.65f, body.y, 1e-4f);
    }

    [Test]
    public void CatalogWithoutRange_GivesTheMiddle()
    {
        Vector2 body = VoterBodySize.Default.SizeFor(Vector2.one, Vector2.one, Vector2.one);

        Assert.AreEqual(0.65f, body.x, 1e-4f);
        Assert.AreEqual(1.75f, body.y, 1e-4f);
    }

    [Test]
    public void FitFactor_ShrinksOnlyWhatIsTooTall()
    {
        VoterBodySize size = VoterBodySize.Default;

        Assert.AreEqual(1f, size.FitFactor(1.9f));
        Assert.AreEqual(1f, size.FitFactor(1.98f));
        Assert.AreEqual(0.9f, size.FitFactor(2.2f), 1e-4f);
        Assert.AreEqual(1.98f, 2.2f * size.FitFactor(2.2f), 1e-4f);
    }

    [Test]
    public void ChildrenDontVote_NoBodyBelowTheMinimum()
    {
        // A scene saved before MinHeight existed: Height still from 1.6, MinHeight 0.
        var old = new VoterBodySize { Width = new Vector2(0.6f, 0.7f), Height = new Vector2(1.6f, 1.85f), MaxHeight = 1.98f };
        Assert.AreEqual(VoterBodySize.DefaultMinHeight, old.MinBodyHeight);

        var random = new System.Random(1);
        for (int i = 0; i < 1000; i++)
        {
            var scale = new Vector2(Mathf.Lerp(0.9f, 1.1f, (float)random.NextDouble()), Mathf.Lerp(0.85f, 1.15f, (float)random.NextDouble()));
            Vector2 body = old.SizeFor(scale, CatalogWidth, CatalogHeight);
            // Headwear sticking out up to 0.5 m on top must not shrink it below the minimum either.
            float top = body.y + (float)random.NextDouble() * 0.5f;
            float height = body.y * old.FitFactor(top, body.y);
            Assert.GreaterOrEqual(height, VoterBodySize.DefaultMinHeight - 1e-4f, $"case {i}");
        }
    }

    [Test]
    public void FitFactor_WithTheBody_StopsAtTheMinimum()
    {
        VoterBodySize size = VoterBodySize.Default;

        Assert.AreEqual(0.9f, size.FitFactor(2.2f, 1.85f), 1e-4f);
        Assert.AreEqual(1.65f, 1.7f * size.FitFactor(2.4f, 1.7f), 1e-4f, "a tall hat may stick out instead");
        Assert.AreEqual(1f, size.FitFactor(1.9f, 1.65f));
    }
}
