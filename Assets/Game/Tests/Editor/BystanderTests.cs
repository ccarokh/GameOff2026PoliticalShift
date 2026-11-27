using System.Linq;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Seating;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/**
 * The figures standing about outside the polling station (#3554): one prefab each (variants
 * of Bystander.prefab) inside Exterior/Figures, sized like voters and with a routine of
 * gestures that loops.
 */
public class BystanderTests
{
    private static readonly string[] Figures = { "Reporter", "CameraOperator", "Campaigner_TheDon", "Campaigner_TiredJoey", "BusStopWaiting", "BenchSitter" };

    [Test]
    public void StepAt_LoopsThroughTheRoutine()
    {
        float[] seconds = { 2f, 1f, 3f };
        Assert.AreEqual(0, Bystander.StepAt(0f, seconds));
        Assert.AreEqual(0, Bystander.StepAt(1.9f, seconds));
        Assert.AreEqual(1, Bystander.StepAt(2.5f, seconds));
        Assert.AreEqual(2, Bystander.StepAt(3.1f, seconds));
        Assert.AreEqual(0, Bystander.StepAt(6.2f, seconds), "starts over after 6 s");
        Assert.AreEqual(2, Bystander.StepAt(-0.5f, seconds), "a start offset before 0 wraps round");
        Assert.AreEqual(-1, Bystander.StepAt(1f, new float[0]));
    }

    [Test]
    public void OutdoorFigures_AreBystanderPrefabs_WithAGestureRoutine()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Exterior.prefab");
        Transform figures = exterior.transform.Find("Figures");
        Assert.IsNotNull(figures, "Exterior keeps its Figures");
        CollectionAssert.AreEquivalent(Figures, figures.Cast<Transform>().Select(t => t.name).ToArray());

        foreach (Transform figure in figures)
        {
            string asset = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(figure.gameObject);
            Assert.AreEqual($"Assets/Game/Prefabs/Characters/{figure.name}.prefab", asset, figure.name);

            var bystander = figure.GetComponent<Bystander>();
            Assert.IsNotNull(bystander, figure.name);
            // The one on the bench (#3556) sits quietly and chats by turns instead of a routine.
            Assert.IsTrue(bystander.Sits || bystander.Routine.Length > 0, $"{figure.name} only idles");
            Assert.AreEqual(VoterBodySize.Default.Height, bystander.BodySize.Height, $"{figure.name} is not voter sized");
            Assert.IsNotNull(figure.GetComponent<CharacterAppearance>().Catalog, figure.name);
        }
    }

    [Test]
    public void Campaigners_Wave()
    {
        foreach (string name in new[] { "Campaigner_TheDon", "Campaigner_TiredJoey" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Prefabs/Characters/{name}.prefab");
            Assert.IsTrue(prefab.GetComponent<Bystander>().Routine.Any(g => g.Hands == HandPose.Wave), name);
        }
    }

    [Test]
    public void SitRules_TakeTurns_AndWaitAWhile()
    {
        // #3556: the figure on the bench sits quietly and chats by turns.
        Assert.AreEqual(HumanActions.SitTalkState, BystanderSitRules.Next(HumanActions.SitIdleState));
        Assert.AreEqual(HumanActions.SitIdleState, BystanderSitRules.Next(HumanActions.SitTalkState));
        Assert.AreEqual(HumanActions.SitIdleState, BystanderSitRules.Next(null));
        Assert.AreEqual(BystanderSitRules.ChangeSeconds.x, BystanderSitRules.NextChange(0f), 1e-4f);
        Assert.AreEqual(BystanderSitRules.ChangeSeconds.y, BystanderSitRules.NextChange(1f), 1e-4f);
        Assert.Greater(BystanderSitRules.ChangeSeconds.x, 2f);
    }

    [Test]
    public void Courtyard_HasAFigureOnTheBench_AndRoomBesideIt()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Exterior.prefab");
        Bystander[] sitters = exterior.GetComponentsInChildren<Bystander>(true).Where(b => b.Sits).ToArray();
        Assert.AreEqual(1, sitters.Length, "one figure sits");
        Transform sitter = sitters[0].transform;

        Seat bench = exterior.GetComponentsInChildren<Seat>(true)
            .OrderBy(s => Vector3.Distance(s.transform.position, sitter.position)).FirstOrDefault();
        Assert.IsNotNull(bench);
        Assert.Less(Vector3.Distance(bench.transform.position, sitter.position), 2f, "it sits on a bench");

        bench.Block(sitter, sitters[0].SitHalfWidth);
        try
        {
            Assert.IsTrue(bench.IsBlocked);
            Assert.IsTrue(bench.HasFreeSpot, "the player can still sit down beside it");
        }
        finally
        {
            bench.Unblock(sitter);
        }

        Assert.IsFalse(bench.IsBlocked);
    }

    [Test]
    public void BusStop_LooksAtTheWatch_NowAndThen()
    {
        // #3556: waiting for the bus, a glance at the wristwatch every few seconds (CMU mocap).
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Characters/BusStopWaiting.prefab");
        Assert.IsTrue(prefab.GetComponent<Bystander>().ChecksWatch);
        Assert.AreEqual(Bystander.WatchEverySeconds.x, Bystander.NextWatch(0f), 1e-4f);
        Assert.AreEqual(Bystander.WatchEverySeconds.y, Bystander.NextWatch(1f), 1e-4f);
        Assert.Greater(Bystander.WatchEverySeconds.x, HumanActions.LookAtWatchSeconds * 2f, "more waiting than glancing");
    }

    // #3611: sitting, it moves now and then - at random moments, rarely up for a few steps.
    [Test]
    public void SitFidgets_MostlyPosture_StrollOnlyAfterAWhile()
    {
        Assert.AreEqual(SitFidget.Posture, BystanderSitRules.PickFidget(0f, true, true));
        Assert.AreEqual(SitFidget.Stretch, BystanderSitRules.PickFidget(0.45f, true, true));
        Assert.AreEqual(SitFidget.Posture, BystanderSitRules.PickFidget(0.45f, true, false), "no stretch while the upper body is busy");
        Assert.AreEqual(SitFidget.Watch, BystanderSitRules.PickFidget(0.6f, true, true));
        Assert.AreEqual(SitFidget.Stroll, BystanderSitRules.PickFidget(0.9f, true, true));
        Assert.AreEqual(SitFidget.Watch, BystanderSitRules.PickFidget(0.9f, false, true), "not up again so soon");

        Assert.AreEqual(BystanderSitRules.FidgetSeconds.x, BystanderSitRules.NextFidget(0f), 1e-4f);
        Assert.AreEqual(BystanderSitRules.FidgetSeconds.y, BystanderSitRules.NextFidget(1f), 1e-4f);
        Assert.Greater(BystanderSitRules.StrollEverySeconds.x, BystanderSitRules.FidgetSeconds.y * 2f, "walks are rare");
        Assert.AreEqual(BystanderSitRules.StrollEverySeconds.y, BystanderSitRules.NextStroll(1f), 1e-4f);
        Assert.Greater(BystanderSitRules.StrollDistance.x, 1f, "a few steps, not a shuffle");
        Assert.Less(BystanderSitRules.StrollDistance.y, 3f, "not off across the yard");
    }

    [Test]
    public void SitDownAndUp_GlideOverMoveSeconds()
    {
        Assert.AreEqual(0f, BystanderSitRules.MoveShare(0f), 1e-4f);
        Assert.AreEqual(0.5f, BystanderSitRules.MoveShare(BystanderSitRules.MoveSeconds * 0.5f), 1e-4f);
        Assert.AreEqual(1f, BystanderSitRules.MoveShare(BystanderSitRules.MoveSeconds), 1e-4f);
        Assert.AreEqual(1f, BystanderSitRules.MoveShare(10f), 1e-4f);
        Assert.AreEqual(0f, BystanderSitRules.MoveShare(-1f), 1e-4f);
    }

    // #3611: placed where it stands, in front of the bench - it sits on the surface, facing the way it stands.
    [Test]
    public void Courtyard_TheSitterSitsOnTheBench_NotInIt()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Exterior.prefab");
        Transform sitter = exterior.transform.Find("Figures/BenchSitter");
        Seat bench = exterior.GetComponentsInChildren<Seat>(true)
            .OrderBy(s => Vector3.Distance(s.transform.position, sitter.position)).First();

        Assert.IsTrue(bench.SitterSpot(sitter.position, 0.32f, out Vector3 hips, out Quaternion facing));
        Assert.AreEqual(bench.transform.position.y + bench.SeatHeight, hips.y, 1e-4f, "on the surface");
        Assert.Less(Quaternion.Angle(facing, sitter.rotation), 1f, "it stands facing the way it sits");
        Assert.Less(Mathf.Abs(Vector3.Dot(hips - sitter.position, sitter.right)), 0.05f, "it sits down where it stands, not beside it");
        float behind = Vector3.Dot(sitter.position - hips, facing * Vector3.forward);
        Assert.Greater(behind, 0.3f, "it stands clear of the bench");
        Assert.Less(behind, 0.8f, "right in front of it");
    }
}
