using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * #3587: what keeps a walking body out of walls and door frames and gets a stuck agent going
 * again (AgentWallGuard and its rules). Walls are made on the fly - nothing on the disk.
 */
public class AgentWallGuardTests
{
    private readonly List<GameObject> m_Made = new();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in m_Made)
        {
            Object.DestroyImmediate(go);
        }

        m_Made.Clear();
        Physics.SyncTransforms();
    }

    [Test]
    public void PushStep_IsFlat_AndNeverAJump()
    {
        Assert.AreEqual(new Vector3(0.01f, 0f, 0f), AgentWallGuardRules.PushStep(new Vector3(0.01f, 0.5f, 0f), 0.02f, 1.4f));
        Vector3 step = AgentWallGuardRules.PushStep(new Vector3(0.3f, 0f, 0f), 0.02f, 0.5f);
        Assert.AreEqual(AgentWallGuardRules.MaxPushSpeed * 0.02f, step.magnitude, 1e-5f, "deep in the wall: out over a few frames");
        Vector3 fleeing = AgentWallGuardRules.PushStep(new Vector3(0.3f, 0f, 0f), 0.02f, 3.5f);
        Assert.Greater(fleeing.magnitude, 3.5f * 0.02f, "faster than a fleeing voter runs into it");
        Assert.AreEqual(Vector3.zero, AgentWallGuardRules.PushStep(new Vector3(0.3f, 0f, 0f), 0f, 1.4f), "nothing in the pause");
    }

    [Test]
    public void NoPush_WhereTheAgentWalksIn_OnPurpose()
    {
        Assert.IsTrue(AgentWallGuardRules.MayPush(true, 3f));
        Assert.IsFalse(AgentWallGuardRules.MayPush(true, AgentWallGuardRules.ArriveZone - 0.1f), "into the booth at the end");
        Assert.IsFalse(AgentWallGuardRules.MayPush(false, 3f), "standing at its place");
    }

    [Test]
    public void WantsToMove_OnlyOnTheWay()
    {
        Assert.IsTrue(AgentWallGuardRules.WantsToMove(true, false, false, 5f, 0.1f, 1.4f));
        Assert.IsFalse(AgentWallGuardRules.WantsToMove(true, false, false, 0.2f, 0.1f, 1.4f), "there");
        Assert.IsFalse(AgentWallGuardRules.WantsToMove(true, true, false, 5f, 0.1f, 1.4f), "still planning");
        Assert.IsFalse(AgentWallGuardRules.WantsToMove(false, false, false, 5f, 0.1f, 1.4f), "no path");
        Assert.IsFalse(AgentWallGuardRules.WantsToMove(true, false, true, 5f, 0.1f, 1.4f), "stopped");
        Assert.IsFalse(AgentWallGuardRules.WantsToMove(true, false, false, 5f, 0.1f, 0f), "held still");
    }

    [Test]
    public void Detour_GoesAwayFromTheWall_ElseTakesTurns()
    {
        // Heading +z, the wall pushed it to -x (the wall is on its right): the detour goes left.
        Assert.AreEqual(Vector3.left, AgentWallGuardRules.DetourDirection(Vector3.forward, new Vector3(-0.1f, 0f, 0f), 2));
        Assert.AreEqual(Vector3.right, AgentWallGuardRules.DetourDirection(Vector3.forward, new Vector3(0.1f, 0f, 0f), 2));
        Assert.AreEqual(Vector3.right, AgentWallGuardRules.DetourDirection(Vector3.forward, Vector3.zero, 1));
        Assert.AreEqual(Vector3.left, AgentWallGuardRules.DetourDirection(Vector3.forward, Vector3.zero, 2));
    }

    [Test]
    public void StuckWatch_NoticesAnAgentThatDoesNotGetOn()
    {
        var watch = new StuckWatch();
        Assert.IsFalse(watch.Tick(Vector3.zero, 0f, true));
        Assert.IsFalse(watch.Tick(new Vector3(0.05f, 0f, 0f), 1f, true), "not long enough");
        Assert.IsTrue(watch.Tick(new Vector3(0.05f, 0f, 0f), AgentWallGuardRules.StuckSeconds + 0.01f, true));
        Assert.AreEqual(1, watch.Attempts);
        Assert.IsFalse(watch.Tick(new Vector3(0.05f, 0f, 0f), AgentWallGuardRules.StuckSeconds + 0.5f, true), "once per StuckSeconds");
        Assert.IsTrue(watch.Tick(new Vector3(0.05f, 0f, 0f), 2f * AgentWallGuardRules.StuckSeconds + 0.02f, true));
        Assert.AreEqual(2, watch.Attempts, "still stuck: the next try");

        Assert.IsFalse(watch.Tick(new Vector3(1f, 0f, 0f), 4f, true), "it got on");
        Assert.AreEqual(0, watch.Attempts);
    }

    [Test]
    public void StuckWatch_LeavesAWaitingAgentAlone()
    {
        var watch = new StuckWatch();
        for (int i = 0; i < 10; i++)
        {
            Assert.IsFalse(watch.Tick(Vector3.zero, i, false));
        }
    }

    [Test]
    public void Penetration_PushesTheBodyOutOfAWall_Sideways()
    {
        // A wall whose face is 0.2 m to the right of the feet: a body of 0.35 sticks 0.15 m in.
        Wall(new Vector3(0.7f, 1f, 0f), new Vector3(1f, 2f, 4f));
        Vector3 push = AgentWallGuard.Penetration(Vector3.zero, 0.35f, null);

        Assert.AreEqual(0f, push.y);
        Assert.Less(push.x, 0f, "away from the wall");
        Assert.AreEqual(0.15f, -push.x, 0.01f);
        Assert.AreEqual(0f, push.z, 0.01f);
    }

    [Test]
    public void Penetration_OnlyCountsTheBody_FromKneeToShoulder()
    {
        // A low step and a lintel overhead are no walls for the body.
        Wall(new Vector3(0.3f, 0.1f, 0f), new Vector3(0.4f, 0.2f, 2f));
        Wall(new Vector3(0f, 2.2f, 0f), new Vector3(2f, 0.4f, 2f));
        Assert.AreEqual(Vector3.zero, AgentWallGuard.Penetration(Vector3.zero, 0.35f, null));
    }

    [Test]
    public void IsWall_LeavesOutTriggers_ItsOwnBody_LoosePropsAndAutomaticDoors()
    {
        BoxCollider wall = Wall(new Vector3(5f, 1f, 0f), Vector3.one);
        Assert.IsTrue(AgentWallGuard.IsWall(wall, null));

        BoxCollider trigger = Wall(new Vector3(5f, 1f, 3f), Vector3.one);
        trigger.isTrigger = true;
        Assert.IsFalse(AgentWallGuard.IsWall(trigger, null));

        Assert.IsFalse(AgentWallGuard.IsWall(wall, wall.transform), "its own body");

        BoxCollider prop = Wall(new Vector3(5f, 1f, 6f), Vector3.one);
        prop.gameObject.AddComponent<Rigidbody>();
        Assert.IsFalse(AgentWallGuard.IsWall(prop, null), "a loose physics object gets pushed, it is no wall");

        var door = new GameObject("Door");
        m_Made.Add(door);
        door.AddComponent<AutomaticDoor>();
        BoxCollider glass = Wall(new Vector3(5f, 1f, 9f), Vector3.one);
        glass.transform.SetParent(door.transform, true);
        Assert.IsFalse(AgentWallGuard.IsWall(glass, null), "an automatic door slides out of the way");
    }

    private BoxCollider Wall(Vector3 center, Vector3 size)
    {
        var go = new GameObject("Wall");
        m_Made.Add(go);
        go.transform.position = center;
        var box = go.AddComponent<BoxCollider>();
        box.size = size;
        Physics.SyncTransforms();
        return box;
    }
}
