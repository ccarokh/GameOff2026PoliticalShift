using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/// <summary>Where the ballot boxes stand on a delivery platform (PlatformLayout).</summary>
public class PlatformLayoutTests
{
    [Test]
    public void Rows_StayAtTheBase_WhileThreeLayersAreEnough()
    {
        Assert.AreEqual(3, PlatformLayout.Rows(0, 2, 3, 3));
        Assert.AreEqual(3, PlatformLayout.Rows(18, 2, 3, 3));
    }

    [Test]
    public void Rows_Grow_WhenTheBoxesWouldStackHigher()
    {
        Assert.AreEqual(4, PlatformLayout.Rows(19, 2, 3, 3));
        Assert.AreEqual(5, PlatformLayout.Rows(30, 2, 3, 3));
    }

    [Test]
    public void EveryBoxHasItsOwnPlace()
    {
        var seen = new System.Collections.Generic.HashSet<Vector3>();
        for (int i = 0; i < 30; i++)
        {
            Assert.IsTrue(seen.Add(PlatformLayout.Position(i, 2, 5, 0.5f, 0.42f, 0.36f)), "box " + i);
        }
    }

    [Test]
    public void TheFirstLayerIsCentred_AndTheNextOneStandsOnTop()
    {
        Assert.AreEqual(new Vector3(-0.25f, 0f, -0.42f), PlatformLayout.Position(0, 2, 3, 0.5f, 0.42f, 0.36f));
        Assert.AreEqual(new Vector3(0.25f, 0f, 0.42f), PlatformLayout.Position(5, 2, 3, 0.5f, 0.42f, 0.36f));
        Assert.AreEqual(0.36f, PlatformLayout.Position(6, 2, 3, 0.5f, 0.42f, 0.36f).y, 0.0001f);
    }
}
