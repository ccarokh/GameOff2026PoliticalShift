using System.Collections.Generic;
using NUnit.Framework;
using Settings;
using UnityEngine;

public class DisplayResolutionsTests
{
    private static readonly List<Vector2Int> Monitor = DisplayResolutions.Distinct(new[]
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1920, 1080),
        new Vector2Int(1920, 1080), // same size, other refresh rate
        new Vector2Int(2560, 1440),
        new Vector2Int(1600, 900),
        new Vector2Int(1280, 720),
    });

    [Test]
    public void Distinct_RemovesDuplicates_LargestFirst()
    {
        CollectionAssert.AreEqual(new[]
        {
            new Vector2Int(2560, 1440),
            new Vector2Int(1920, 1080),
            new Vector2Int(1600, 900),
            new Vector2Int(1280, 720),
        }, Monitor);
    }

    [Test]
    public void Distinct_SameWidth_TallerFirst_AndSkipsEmptySizes()
    {
        List<Vector2Int> sizes = DisplayResolutions.Distinct(new[]
        {
            new Vector2Int(1920, 1080),
            new Vector2Int(0, 0),
            new Vector2Int(1920, 1200),
        });

        CollectionAssert.AreEqual(new[] { new Vector2Int(1920, 1200), new Vector2Int(1920, 1080) }, sizes);
    }

    [Test]
    public void Pick_AvailableSize_IsKept()
    {
        Assert.AreEqual(new Vector2Int(1600, 900), DisplayResolutions.Pick(new Vector2Int(1600, 900), Monitor));
    }

    [Test]
    public void Pick_MissingSize_TakesTheNextSmaller()
    {
        // Saved on a bigger monitor.
        Assert.AreEqual(new Vector2Int(2560, 1440), DisplayResolutions.Pick(new Vector2Int(3840, 2160), Monitor));
        // Between two sizes.
        Assert.AreEqual(new Vector2Int(1600, 900), DisplayResolutions.Pick(new Vector2Int(1700, 1000), Monitor));
        // Wider but not taller than 1920 x 1080: the next one that fits both ways.
        Assert.AreEqual(new Vector2Int(1600, 900), DisplayResolutions.Pick(new Vector2Int(2000, 1000), Monitor));
    }

    [Test]
    public void Pick_SmallerThanEverything_TakesTheSmallest()
    {
        Assert.AreEqual(new Vector2Int(1280, 720), DisplayResolutions.Pick(new Vector2Int(800, 600), Monitor));
    }

    [Test]
    public void Pick_NothingAvailable_KeepsTheSaved()
    {
        Assert.AreEqual(new Vector2Int(1024, 768), DisplayResolutions.Pick(new Vector2Int(1024, 768), new List<Vector2Int>()));
    }

    [Test]
    public void Label_ShowsWidthTimesHeight()
    {
        Assert.AreEqual("1920 × 1080", DisplayResolutions.Label(new Vector2Int(1920, 1080)));
    }
}
