using NUnit.Framework;
using PoliticalShift.Voters;

/**
 * #3566: the swings of the playground swing while the kid is there and swing out to rest once it
 * has gone home - at once if nobody sees them.
 */
public class PlaygroundSwingsTests
{
    [Test]
    public void NextScale_WithoutTheKid_SwingsOutToRest()
    {
        float scale = 1f;
        float previous = scale;
        for (float t = 0f; t < 6f; t += 0.1f)
        {
            scale = PlaygroundRules.NextScale(scale, false, true, 0.1f, 3f, 12f);
            Assert.LessOrEqual(scale, previous, "only ever less");
            previous = scale;
        }

        Assert.Greater(scale, 0f, "still swinging out halfway");
        for (float t = 0f; t < 7f; t += 0.1f)
        {
            scale = PlaygroundRules.NextScale(scale, false, true, 0.1f, 3f, 12f);
        }

        Assert.AreEqual(0f, scale, "at rest after its settle time");
    }

    [Test]
    public void NextScale_OutOfSight_AtRestAtOnce()
    {
        Assert.AreEqual(0f, PlaygroundRules.NextScale(1f, false, false, 0.02f, 3f, 12f));
    }

    [Test]
    public void NextScale_TheKidIsBack_SwingsUpAgain()
    {
        float scale = 0f;
        for (float t = 0f; t < 3.05f; t += 0.1f)
        {
            scale = PlaygroundRules.NextScale(scale, true, true, 0.1f, 3f, 12f);
        }

        Assert.AreEqual(1f, scale, 1e-4f);
        Assert.AreEqual(1f, PlaygroundRules.NextScale(1f, true, false, 0.1f, 3f, 12f), "with the kid it swings, seen or not");
    }
}
