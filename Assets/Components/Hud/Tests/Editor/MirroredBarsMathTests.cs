using Hud;
using NUnit.Framework;

public class MirroredBarsMathTests
{
    [Test]
    public void Scale_IsTheLargestValueOfBothSides()
    {
        var bars = new[]
        {
            new UiMirroredBars.Bar { Up = 4, Down = 2 },
            new UiMirroredBars.Bar { Up = 1, Down = 9 },
        };

        Assert.AreEqual(9, MirroredBarsMath.Scale(bars));
    }

    [Test]
    public void Scale_IsAtLeastOne()
    {
        Assert.AreEqual(1, MirroredBarsMath.Scale(new UiMirroredBars.Bar[0]));
        Assert.AreEqual(1, MirroredBarsMath.Scale(null));
    }

    [TestCase(0, 10, 100f, 0f)]
    [TestCase(10, 10, 100f, 100f)]
    [TestCase(5, 10, 100f, 50f)]
    [TestCase(1, 1000, 100f, 2f)]
    public void Height_ScalesAndKeepsSmallValuesVisible(int value, int scale, float half, float expected)
    {
        Assert.AreEqual(expected, MirroredBarsMath.Height(value, scale, half), 1e-4f);
    }

    [TestCase(1, 1)]
    [TestCase(3, 1)]
    [TestCase(50, 20)]
    [TestCase(9, 5)]
    [TestCase(20, 10)]
    [TestCase(37, 20)]
    [TestCase(180, 100)]
    public void GridStep_IsRoundAndFitsOneToThreeLines(int scale, int expected)
    {
        Assert.AreEqual(expected, MirroredBarsMath.GridStep(scale));
    }

    [Test]
    public void Grow_GoesFromLeftToRight()
    {
        Assert.AreEqual(0f, MirroredBarsMath.Grow(0, 10, 0f), 1e-5f);
        Assert.AreEqual(1f, MirroredBarsMath.Grow(9, 10, 1f), 1e-5f);
        Assert.Greater(MirroredBarsMath.Grow(0, 10, 0.5f), MirroredBarsMath.Grow(9, 10, 0.5f));
        Assert.AreEqual(0f, MirroredBarsMath.Grow(9, 10, 0.5f), 1e-5f, "the last bar starts at 70 %");
    }
}
