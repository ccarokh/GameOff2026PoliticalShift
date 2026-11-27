using NUnit.Framework;
using PoliticalShift.Guard;

/**
 * The guards walk formally (#3556): the asset in Resources has Quaternius' Walk_Formal_Loop.
 */
public class GuardWalkTests
{
    [Test]
    public void Resources_HaveTheFormalWalk()
    {
        GuardWalk walk = GuardWalk.Instance;

        Assert.IsNotNull(walk);
        Assert.IsNotNull(walk.Walk);
        Assert.AreEqual("UAL_WalkFormal", walk.Walk.name);
        Assert.IsTrue(walk.Walk.isLooping);
    }
}
