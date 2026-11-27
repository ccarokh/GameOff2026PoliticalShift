using NUnit.Framework;
using PoliticalShift.Tools;

public class ToolSlotsTests
{
    private static readonly object Bat = new(), Spray = new();

    private static ToolSlots<object> BatInSlotOne()
    {
        var slots = new ToolSlots<object>(4);
        slots.Put(0, Bat);
        return slots;
    }

    [Test]
    public void StartsWithEmptyHands()
    {
        var slots = BatInSlotOne();

        Assert.AreEqual(ToolSlots<object>.NoSlot, slots.Active);
        Assert.IsNull(slots.ActiveTool);
        Assert.AreEqual(4, slots.Count);
    }

    [Test]
    public void KeyOne_TakesTheBat_AgainPutsItAway()
    {
        var slots = BatInSlotOne();

        Assert.IsTrue(slots.Press(0));
        Assert.AreSame(Bat, slots.ActiveTool);

        Assert.IsTrue(slots.Press(0));
        Assert.IsNull(slots.ActiveTool);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void EmptySlot_EmptiesTheHands(int slot)
    {
        var slots = BatInSlotOne();
        slots.Press(0);

        Assert.IsTrue(slots.Press(slot));
        Assert.AreEqual(ToolSlots<object>.NoSlot, slots.Active);

        Assert.IsFalse(slots.Press(slot), "already empty: no change");
    }

    [Test]
    public void OtherSlot_SwitchesTools()
    {
        var slots = BatInSlotOne();
        slots.Put(2, Spray);
        slots.Press(0);

        Assert.IsTrue(slots.Press(2));
        Assert.AreSame(Spray, slots.ActiveTool);
    }

    [Test]
    public void Locked_ChangesNothing()
    {
        var slots = BatInSlotOne();
        slots.Locked = true;

        Assert.IsFalse(slots.Press(0));
        Assert.IsFalse(slots.Next());
        Assert.IsFalse(slots.QuickToggle());
        Assert.IsNull(slots.ActiveTool);

        slots.Locked = false;
        slots.Press(0);
        slots.Locked = true;

        Assert.IsFalse(slots.Press(0));
        Assert.IsFalse(slots.PutAway());
        Assert.AreSame(Bat, slots.ActiveTool, "still in hand");
    }

    [Test]
    public void QuickToggle_NothingUsedYet_DoesNothing()
    {
        var slots = BatInSlotOne();

        Assert.IsFalse(slots.QuickToggle());
        Assert.IsNull(slots.ActiveTool);
    }

    [Test]
    public void QuickToggle_PutsAway_AndTakesTheLastOneAgain()
    {
        var slots = BatInSlotOne();
        slots.Put(1, Spray);
        slots.Press(1);

        Assert.IsTrue(slots.QuickToggle());
        Assert.IsNull(slots.ActiveTool);

        Assert.IsTrue(slots.QuickToggle());
        Assert.AreSame(Spray, slots.ActiveTool, "the last one, not slot 1");
    }

    [Test]
    public void QuickToggle_AfterAnEmptySlotKey_TakesTheLastToolAgain()
    {
        var slots = BatInSlotOne();
        slots.Press(0);
        slots.Press(3); // empty slot: empty hands

        Assert.IsTrue(slots.QuickToggle());
        Assert.AreSame(Bat, slots.ActiveTool);
    }

    [Test]
    public void NextAndPrevious_OnlyVisitSlotsWithATool()
    {
        var slots = BatInSlotOne();
        slots.Put(2, Spray);

        Assert.IsTrue(slots.Next());
        Assert.AreEqual(0, slots.Active, "from empty hands: the first one");
        Assert.IsTrue(slots.Next());
        Assert.AreEqual(2, slots.Active);
        Assert.IsTrue(slots.Next());
        Assert.AreEqual(0, slots.Active, "wraps around");
        Assert.IsTrue(slots.Previous());
        Assert.AreEqual(2, slots.Active);
    }

    [Test]
    public void Next_WithOneTool_StaysOnIt()
    {
        var slots = BatInSlotOne();
        slots.Next();

        Assert.IsFalse(slots.Next(), "no other tool");
        Assert.AreEqual(0, slots.Active);
    }

    [Test]
    public void Next_WithoutTools_DoesNothing()
    {
        Assert.IsFalse(new ToolSlots<object>(4).Next());
    }

    [Test]
    public void Changed_ReportsPreviousAndCurrent()
    {
        var slots = BatInSlotOne();
        int previous = 99, current = 99;
        slots.Changed += (p, c) =>
        {
            previous = p;
            current = c;
        };

        slots.Press(0);
        Assert.AreEqual(ToolSlots<object>.NoSlot, previous);
        Assert.AreEqual(0, current);

        slots.PutAway();
        Assert.AreEqual(0, previous);
        Assert.AreEqual(ToolSlots<object>.NoSlot, current);
    }

    [Test]
    public void Shop_PutsAToolIntoAFreeSlot()
    {
        var slots = BatInSlotOne();

        Assert.IsTrue(slots.Put(3, Spray));
        Assert.IsTrue(slots.Press(3));
        Assert.AreSame(Spray, slots.ActiveTool);
        Assert.IsFalse(slots.Put(4, Spray), "only slots 0-3");
    }

    [Test]
    public void ClearingTheToolInHand_EmptiesTheHands_AndQuickToggleForgetsIt()
    {
        var slots = BatInSlotOne();
        slots.Press(0);

        Assert.IsTrue(slots.Clear(0));
        Assert.IsNull(slots.ActiveTool);
        Assert.IsFalse(slots.QuickToggle(), "nothing left to take");
    }

    [Test]
    public void CanSwitch_NotInBoothFadeOrPause()
    {
        Assert.IsTrue(ToolSlots<object>.CanSwitch(true, false, false, false));
        Assert.IsFalse(ToolSlots<object>.CanSwitch(false, false, false, false), "input off");
        Assert.IsFalse(ToolSlots<object>.CanSwitch(true, true, false, false), "in a booth");
        Assert.IsFalse(ToolSlots<object>.CanSwitch(true, false, true, false), "fading");
        Assert.IsFalse(ToolSlots<object>.CanSwitch(true, false, false, true), "paused");
    }
}
