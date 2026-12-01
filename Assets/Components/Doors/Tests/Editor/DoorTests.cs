using Doors;
using NUnit.Framework;
using UnityEngine;

public class DoorTests
{
    [Test]
    public void Inside_IsThePlusZSide()
    {
        Assert.IsTrue(Door.IsInsideAt(new Vector3(0f, 0f, 0.5f)));
        Assert.IsFalse(Door.IsInsideAt(new Vector3(0f, 0f, -0.5f)));
    }

    [Test]
    public void UnlockedDoor_StandsOpen()
    {
        Assert.IsTrue(Door.ShouldOpen(false, false, false, false, false));
    }

    [Test]
    public void LockedDoor_IsABarrier_ForThePlayerOutside()
    {
        // The player outside in the doorway: nothing opens a closed door for him.
        Assert.IsFalse(Door.ShouldOpen(true, false, false, true, false));
    }

    [Test]
    public void LockedDoor_LetsThePlayerOutFromInside()
    {
        Assert.IsTrue(Door.ShouldOpen(true, true, false, true, false));
    }

    [Test]
    public void LockedDoor_OpensForAgents()
    {
        Assert.IsTrue(Door.ShouldOpen(true, false, true, true, false));
    }

    [Test]
    public void LockedDoor_DoesNotCloseOnSomeoneInTheDoorway()
    {
        Assert.IsTrue(Door.ShouldOpen(true, false, false, true, true));
        Assert.IsFalse(Door.ShouldOpen(true, false, false, false, true));
    }

    [Test]
    public void Leaves_SwingAwayFromTheOpener()
    {
        Assert.AreEqual(1f, Door.SwingSignFor(false));
        Assert.AreEqual(-1f, Door.SwingSignFor(true));
    }

    [Test]
    public void SetLocked_ChangesTheLock_AndReportsIt()
    {
        var go = new GameObject("DoorTest");
        try
        {
            var door = go.AddComponent<Door>();
            int changes = 0;
            door.LockChanged += _ => changes++;

            door.SetLocked(true);
            door.SetLocked(true);
            door.SetLocked(false);

            Assert.AreEqual(2, changes);
            Assert.IsFalse(door.IsLocked);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    // #3593: the handle as it starts to open, the latch once it has fallen shut - nothing in between.
    [Test]
    public void SwingSound_AtTheStartOfOpening_AndOnceShut()
    {
        Assert.AreEqual(true, Door.SwingSound(0f, 0.05f), "starts to open");
        Assert.AreEqual(false, Door.SwingSound(0.03f, 0f), "has fallen shut");
        Assert.IsNull(Door.SwingSound(0.3f, 0.4f), "opening on");
        Assert.IsNull(Door.SwingSound(0.6f, 0.5f), "closing on");
        Assert.IsNull(Door.SwingSound(0f, 0f), "stays shut");
        Assert.IsNull(Door.SwingSound(1f, 1f), "stays open");
    }
}
