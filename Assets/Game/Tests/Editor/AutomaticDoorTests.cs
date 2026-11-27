using NUnit.Framework;
using PoliticalShift.Voters;

public class AutomaticDoorTests
{
    private const float HalfWidth = 1.5f;
    private const float HalfDepth = 3f;
    private const float Clearance = 0.35f;

    private static DoorSides Sides(float lateral, float depth)
    {
        return AutomaticDoor.SidesFor(lateral, depth, HalfWidth, HalfDepth, Clearance);
    }

    [Test]
    public void LeftSide_OpensLeftLeafOnly()
    {
        Assert.AreEqual(DoorSides.Left, Sides(-0.6f, 1f));
    }

    [Test]
    public void RightSide_OpensRightLeafOnly()
    {
        Assert.AreEqual(DoorSides.Right, Sides(0.6f, -1f));
    }

    [TestCase(0f)]
    [TestCase(-0.3f)]
    [TestCase(0.3f)]
    public void NearTheMiddle_OpensBoth(float lateral)
    {
        Assert.AreEqual(DoorSides.Both, Sides(lateral, 0.5f));
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void SameRule_InFrontOfAndBehindTheDoor(float depth)
    {
        Assert.AreEqual(DoorSides.Left, Sides(-0.8f, depth));
        Assert.AreEqual(DoorSides.Right, Sides(0.8f, depth));
    }

    [TestCase(0f, 3.1f)]
    [TestCase(0f, -3.1f)]
    [TestCase(1.6f, 0f)]
    [TestCase(-1.6f, 0f)]
    public void OutsideTheTriggerArea_OpensNothing(float lateral, float depth)
    {
        Assert.AreEqual(DoorSides.None, Sides(lateral, depth));
    }

    [Test]
    public void OnTheEdgeOfTheTriggerArea_StillCounts()
    {
        Assert.AreEqual(DoorSides.Right, Sides(HalfWidth, HalfDepth));
    }

    [Test]
    public void VotersOnBothSides_OpenBoth()
    {
        DoorSides sides = Sides(-0.8f, 2f) | Sides(0.8f, -2f);

        Assert.AreEqual(DoorSides.Both, sides);
    }

    [Test]
    public void ZeroClearance_SplitsAtTheMiddle()
    {
        Assert.AreEqual(DoorSides.Both, AutomaticDoor.SidesFor(0f, 0f, HalfWidth, HalfDepth, 0f));
        Assert.AreEqual(DoorSides.Left, AutomaticDoor.SidesFor(-0.01f, 0f, HalfWidth, HalfDepth, 0f));
        Assert.AreEqual(DoorSides.Right, AutomaticDoor.SidesFor(0.01f, 0f, HalfWidth, HalfDepth, 0f));
    }
}
