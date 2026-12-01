using System.Linq;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * Voters shoving the player out of their way (#3499): when the player counts as "in the
 * way too often" (PlayerBlockTracker), when it blocks at all, where the shove goes and
 * when there is no shove, and stepping round the player standing on the path.
 * Start values: 2 blocks within 5 s or 1 s in one go; touching counts as a block. A player
 * staying in the way is shoved after 0.35 s (#3642); one walking across is not.
 */
public class VoterShoveRulesTests
{
    private const float Frame = 0.05f;

    private VoterShoveSettings m_Settings;
    private PlayerBlockTracker m_Tracker;
    private float m_Now;

    [SetUp]
    public void SetUp()
    {
        m_Settings = new VoterShoveSettings();
        m_Tracker = new PlayerBlockTracker();
        m_Now = 0f;
    }

    [Test]
    public void TwoBlocksWithinTheWindow_Shove()
    {
        Assert.IsFalse(Block(0.5f));
        Assert.IsFalse(Free(1f));
        Assert.IsTrue(Block(0.5f), "the second block within 5 s");
    }

    [Test]
    public void TwoBlocksSpreadOverMoreThanTheWindow_NoShove()
    {
        Assert.IsFalse(Block(0.5f));
        Assert.IsFalse(Free(5f));
        Assert.IsFalse(Block(0.5f), "the first block is older than 5 s by now");
        Assert.AreEqual(1, m_Tracker.Blocks);
    }

    [Test]
    public void BlockedOneSecondInOneGo_Shove()
    {
        Assert.IsFalse(Block(0.9f));
        Assert.IsTrue(Block(0.2f), "about a second of contact");
    }

    [Test]
    public void BrushingPast_IsNoBlock()
    {
        for (int i = 0; i < 5; i++)
        {
            Assert.IsFalse(Block(0.2f));
            Assert.IsFalse(Free(1f));
        }

        Assert.AreEqual(0, m_Tracker.Blocks);
    }

    [Test]
    public void ShortGaps_DoNotEndTheBlock()
    {
        // The avoidance jitters: blocked, a free blink, blocked again - one block, not two.
        m_Settings.BlockedSecondsToShove = 0f;
        Assert.IsFalse(Block(0.4f));
        Assert.IsFalse(Free(0.2f));
        Assert.IsFalse(Block(0.4f));
        Assert.AreEqual(1, m_Tracker.Blocks);
    }

    [Test]
    public void ShortGaps_KeepTheTimeRunning()
    {
        Assert.IsFalse(Block(0.5f));
        Assert.IsFalse(Free(0.2f));
        Assert.IsTrue(Block(0.4f), "0.5 + 0.2 + 0.4 s: still the same block, now over a second");
    }

    [Test]
    public void Reset_ForgetsTheBlocks()
    {
        Block(0.5f);
        Free(1f);

        m_Tracker.Reset();

        Assert.AreEqual(0, m_Tracker.Blocks);
        Assert.IsFalse(Block(0.5f));
    }

    [Test]
    public void CountRuleOff_OnlyTheTimeCounts()
    {
        m_Settings.BlocksToShove = 0;
        for (int i = 0; i < 4; i++)
        {
            Assert.IsFalse(Block(0.5f));
            Assert.IsFalse(Free(1f));
        }

        Assert.IsTrue(Block(1.1f));
    }

    [Test]
    public void IsBlocking_OnlyClose_InFront_AndWhileStuck()
    {
        Vector3 walk = Vector3.forward;
        Assert.IsTrue(VoterShoveRules.IsBlocking(true, 0.1f, 1.4f, walk, new Vector3(0.2f, 0f, 1f), 0.2f, 0.45f, 0.08f));
        Assert.IsFalse(VoterShoveRules.IsBlocking(true, 0.1f, 1.4f, walk, Vector3.back, 0.2f, 0.45f, 0.08f), "behind");
        Assert.IsFalse(VoterShoveRules.IsBlocking(true, 0.1f, 1.4f, walk, Vector3.forward, 1f, 0.45f, 0.08f), "too far");
        Assert.IsFalse(VoterShoveRules.IsBlocking(true, 1.2f, 1.4f, walk, Vector3.forward, 0.2f, 0.45f, 0.08f), "still walking, not touching");
        Assert.IsFalse(VoterShoveRules.IsBlocking(false, 0f, 1.4f, walk, Vector3.forward, 0.2f, 0.45f, 0.08f), "standing in the queue");
    }

    [Test]
    public void IsBlocking_Contact_CountsWithoutSlowingDown()
    {
        // Pressing on into the player at full speed is a block as well.
        Vector3 walk = Vector3.forward;
        Assert.IsTrue(VoterShoveRules.IsBlocking(true, 1.4f, 1.4f, walk, Vector3.forward, 0.05f, 0.45f, 0.08f), "touching");
        Assert.IsTrue(VoterShoveRules.IsBlocking(true, 1.4f, 1.4f, walk, Vector3.forward, -0.1f, 0.45f, 0.08f), "overlapping");
        Assert.IsFalse(VoterShoveRules.IsBlocking(true, 1.4f, 1.4f, walk, Vector3.back, -0.1f, 0.45f, 0.08f), "touching behind: no");
    }

    [Test]
    public void Sidestep_OnlyForThePlayerOnThePathAhead()
    {
        Vector3 walk = Vector3.forward;
        Assert.AreNotEqual(Vector3.zero, VoterShoveRules.Sidestep(walk, new Vector3(0.1f, 0f, 1.5f), 2.2f, 0.85f, 1f), "on the path");
        Assert.AreEqual(Vector3.zero, VoterShoveRules.Sidestep(walk, new Vector3(0f, 0f, -1f), 2.2f, 0.85f, 1f), "behind");
        Assert.AreEqual(Vector3.zero, VoterShoveRules.Sidestep(walk, new Vector3(0f, 0f, 3f), 2.2f, 0.85f, 1f), "still far");
        Assert.AreEqual(Vector3.zero, VoterShoveRules.Sidestep(walk, new Vector3(1f, 0f, 1f), 2.2f, 0.85f, 1f), "beside the path: passes anyway");
    }

    [Test]
    public void Sidestep_GoesAwayFromThePlayer_AcrossTheWay()
    {
        Vector3 walk = Vector3.forward;
        Vector3 playerRight = VoterShoveRules.Sidestep(walk, new Vector3(0.3f, 0f, 1f), 2.2f, 0.85f, 1f);
        Vector3 playerLeft = VoterShoveRules.Sidestep(walk, new Vector3(-0.3f, 0f, 1f), 2.2f, 0.85f, 1f);

        Assert.Less(playerRight.x, 0f, "player a little to the right: step left");
        Assert.Greater(playerLeft.x, 0f, "player a little to the left: step right");
        Assert.AreEqual(0f, playerRight.z, 1e-5f, "across, not back or forth");
        Assert.LessOrEqual(playerRight.magnitude, 1f + 1e-5f);
    }

    [Test]
    public void Sidestep_DeadAhead_TakesThePreferredSide()
    {
        Vector3 walk = Vector3.forward;
        Assert.Greater(VoterShoveRules.Sidestep(walk, new Vector3(0f, 0f, 1f), 2.2f, 0.85f, 1f).x, 0f);
        Assert.Less(VoterShoveRules.Sidestep(walk, new Vector3(0f, 0f, 1f), 2.2f, 0.85f, -1f).x, 0f);
    }

    [Test]
    public void Sidestep_StrongerTheCloser()
    {
        Vector3 walk = Vector3.forward;
        float near = VoterShoveRules.Sidestep(walk, new Vector3(0.1f, 0f, 0.8f), 2.2f, 0.85f, 1f).magnitude;
        float far = VoterShoveRules.Sidestep(walk, new Vector3(0.1f, 0f, 2f), 2.2f, 0.85f, 1f).magnitude;
        Assert.Greater(near, far);
    }

    [Test]
    public void Overlap_IsHowFarToMoveBack()
    {
        Assert.AreEqual(0.1f, VoterShoveRules.Overlap(-0.1f), 1e-5f);
        Assert.AreEqual(0f, VoterShoveRules.Overlap(0.2f));
    }

    [Test]
    public void ShoveDirection_GoesAcross_ToThePlayersSide()
    {
        Vector3 walk = Vector3.forward;
        Assert.AreEqual(Vector3.right, VoterShoveRules.ShoveDirection(walk, new Vector3(0.3f, 0f, 1f)));
        Assert.AreEqual(Vector3.left, VoterShoveRules.ShoveDirection(walk, new Vector3(-0.3f, 0f, 1f)));
        Assert.AreEqual(Vector3.right, VoterShoveRules.ShoveDirection(walk, Vector3.forward), "right in front: to the right");
        Assert.AreEqual(0f, Vector3.Dot(VoterShoveRules.ShoveDirection(walk, new Vector3(0.3f, 0f, 1f)), walk), 1e-5f);
    }

    [Test]
    public void NoShove_KnockedOut_InFocus_Paused_OrWithoutControl()
    {
        Assert.IsTrue(VoterShoveRules.CanShove(false, false, false, true));
        Assert.IsFalse(VoterShoveRules.CanShove(true, false, false, true), "knocked out");
        Assert.IsFalse(VoterShoveRules.CanShove(false, true, false, true), "booth, shop, counting table");
        Assert.IsFalse(VoterShoveRules.CanShove(false, false, true, true), "pause");
        Assert.IsFalse(VoterShoveRules.CanShove(false, false, false, false), "no control (end screen, fade)");
    }

    [Test]
    public void Gap_IsTheFreeSpaceBetweenTheBodies()
    {
        Assert.AreEqual(0.4f, VoterShoveRules.Gap(Vector3.zero, 0.3f, new Vector3(1f, 5f, 0f), 0.3f), 1e-5f);
    }

    // #3642: a player staying in the way is shoved in a third of a second.
    [Test]
    public void StayingInTheWay_ShovedAfterAThirdOfASecond()
    {
        Assert.IsFalse(Stand(0.3f), "not yet");
        Assert.IsTrue(Stand(0.15f), "0.35 s in the way");
        Assert.Less(m_Settings.InWaySecondsToShove, m_Settings.BlockedSecondsToShove * 0.5f, "much sooner than walking about in the way");
    }

    [Test]
    public void WalkingAcrossTheWay_IsNotShovedQuickly()
    {
        // Blocked for half a second while walking across (not standing): only the old rules apply.
        Assert.IsFalse(Block(0.5f));
        Assert.IsFalse(Free(1f));
        Assert.AreEqual(1, m_Tracker.Blocks, "one block, no shove");
    }

    [Test]
    public void CrossingAndStoppingBriefly_IsNoShove()
    {
        // Across the way, a short stop in front of the voter, and on.
        Assert.IsFalse(Block(0.2f));
        Assert.IsFalse(Stand(0.2f));
        Assert.IsFalse(Block(0.2f));
        Assert.IsFalse(Free(3f));
        Assert.AreEqual(1, m_Tracker.Blocks, "it counts as one block, not as a shove");
    }

    [Test]
    public void InTheWayWithShortGaps_StillShovedSoon()
    {
        // The avoidance blinks the block off for a frame or two: the clock runs on.
        Assert.IsFalse(Stand(0.2f));
        Assert.IsFalse(Free(0.1f));
        Assert.IsTrue(Stand(0.15f), "0.2 + 0.1 + 0.15 s since the player stood in the way");
    }

    [Test]
    public void InWayRuleOff_BackToTheSecond()
    {
        m_Settings.InWaySecondsToShove = 0f;
        Assert.IsFalse(Stand(0.9f));
        Assert.IsTrue(Stand(0.2f), "the old second");
    }

    [Test]
    public void StaysInTheWay_UnlessCrossingIt()
    {
        Vector3 walk = Vector3.forward;
        Assert.IsTrue(VoterShoveRules.StaysInTheWay(Vector3.zero, walk, 0.8f), "standing");
        Assert.IsTrue(VoterShoveRules.StaysInTheWay(new Vector3(0f, 0f, -3f), walk, 0.8f), "walking into the voter");
        Assert.IsTrue(VoterShoveRules.StaysInTheWay(new Vector3(0.3f, -5f, 1f), walk, 0.8f), "dawdling ahead of it, falling doesn't count");
        Assert.IsFalse(VoterShoveRules.StaysInTheWay(new Vector3(1.5f, 0f, 0f), walk, 0.8f), "walking across");
        Assert.IsFalse(VoterShoveRules.StaysInTheWay(new Vector3(-2f, 0f, 1f), walk, 0.8f), "across at a slant");
    }

    [Test]
    public void PickShove_TheOtherSide_WhenTheFloorEndsOnThePlayers()
    {
        Vector3 own = Vector3.right, other = Vector3.left;
        Assert.AreEqual(own, VoterShoveRules.PickShove(own, other, 1f), "room on the player's side");
        Assert.AreEqual(other, VoterShoveRules.PickShove(own * 0.1f, other, 1f), "wall beside the player: the other way");
        Assert.AreEqual(own * 0.1f, VoterShoveRules.PickShove(own * 0.1f, other * 0.05f, 1f), "no room either way: the little there is");
        Assert.AreEqual(own * 0.6f, VoterShoveRules.PickShove(own * 0.6f, other, 1f), "more than half: stays on the player's side");
    }

    [Test]
    public void TheShove_IsQuick()
    {
        Assert.LessOrEqual(m_Settings.ShoveSeconds, 0.2f, "a jolt, not a slide");
        Assert.GreaterOrEqual(m_Settings.ShoveDistance, 0.8f, "out of the way");
    }

    [Test]
    public void GameScene_TheSpawnerUsesTheQuickShove()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/GameScene.unity", OpenSceneMode.Additive);
        try
        {
            VoterSpawner spawner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VoterSpawner>(true)).Single();
            var shove = new SerializedObject(spawner).FindProperty("m_Shove");
            float standing = shove.FindPropertyRelative("InWaySecondsToShove").floatValue;
            Assert.GreaterOrEqual(standing, 0.3f, "no shove for brushing past");
            Assert.LessOrEqual(standing, 0.4f, "soon for one standing in the way");
            Assert.Greater(shove.FindPropertyRelative("CrossingSpeed").floatValue, 0.2f);
            Assert.LessOrEqual(shove.FindPropertyRelative("ShoveSeconds").floatValue, 0.2f);
            Assert.Greater(shove.FindPropertyRelative("SidestepShare").floatValue, 0f, "stepping round stays, where there is room");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    /// <summary>Feeds the tracker <paramref name="seconds"/> of blocked frames, the player walking; true if any frame said shove.</summary>
    private bool Block(float seconds) => Run(true, false, seconds);

    /// <summary>Blocked frames with the player staying in the way (standing, not crossing).</summary>
    private bool Stand(float seconds) => Run(true, true, seconds);

    private bool Free(float seconds) => Run(false, false, seconds);

    private bool Run(bool blocked, bool standing, float seconds)
    {
        bool shove = false;
        for (float t = 0f; t < seconds - 1e-4f; t += Frame)
        {
            m_Now += Frame;
            shove |= m_Tracker.Update(blocked, standing, m_Now, m_Settings);
        }

        return shove;
    }
}
