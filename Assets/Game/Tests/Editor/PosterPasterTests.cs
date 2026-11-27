using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/**
 * The poster paster on the ladder at the campaign billboard (#3538): a Bystander that holds
 * the paste brush and works on the sheet in a loop of pasting, smoothing and pausing.
 */
public class PosterPasterTests
{
    [Test]
    public void PhaseAt_LoopsPasteSmoothPause()
    {
        var seconds = new Vector3(6f, 4f, 2.5f);
        Assert.AreEqual(PosterPaster.Phase.Paste, PosterPaster.PhaseAt(0f, seconds));
        Assert.AreEqual(PosterPaster.Phase.Paste, PosterPaster.PhaseAt(5.9f, seconds));
        Assert.AreEqual(PosterPaster.Phase.Smooth, PosterPaster.PhaseAt(6.1f, seconds));
        Assert.AreEqual(PosterPaster.Phase.Pause, PosterPaster.PhaseAt(10.5f, seconds));
        Assert.AreEqual(PosterPaster.Phase.Paste, PosterPaster.PhaseAt(12.6f, seconds), "starts over after 12.5 s");
    }

    [Test]
    public void StrokeOffset_StaysWithinTheStroke_AndRestsInThePause()
    {
        var stroke = new Vector2(0.16f, 0.12f);
        for (float t = 0f; t < 20f; t += 0.05f)
        {
            Vector2 paste = PosterPaster.StrokeOffset(PosterPaster.Phase.Paste, t, stroke, 0.9f);
            Vector2 smooth = PosterPaster.StrokeOffset(PosterPaster.Phase.Smooth, t, stroke, 0.9f);
            Assert.LessOrEqual(Mathf.Abs(paste.x), stroke.x + 1e-4f);
            Assert.LessOrEqual(Mathf.Abs(smooth.y), stroke.y + 1e-4f);
        }

        Assert.AreEqual(Vector2.zero, PosterPaster.StrokeOffset(PosterPaster.Phase.Pause, 3.3f, stroke, 0.9f));
    }

    [Test]
    public void Paster_OnTheLadder_HoldsTheMovableBrush()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/World/Exterior.prefab");
        Transform east = exterior.transform.Find("East");
        Transform paster = east.Find("Paster");
        Assert.IsNotNull(paster);
        Assert.AreEqual("Assets/Game/Prefabs/Characters/Paster.prefab", PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(paster.gameObject));
        Assert.IsNotNull(paster.GetComponent<Bystander>());

        var brush = new SerializedObject(paster.GetComponent<PosterPaster>()).FindProperty("m_Brush").objectReferenceValue as Transform;
        Assert.IsNotNull(brush, "the paster has no brush");
        Assert.AreEqual("PasteBrush", brush.name);
        Assert.AreEqual((StaticEditorFlags)0, GameObjectUtility.GetStaticEditorFlags(brush.gameObject), "a static brush would be frozen by batching");
        Assert.IsNotNull(east.Find("PasteBucket"), "the paste bucket on the ladder");
        Assert.IsNull(east.Find("PasteBucket").GetComponentInChildren<Collider>(), "the bucket has no collider");
    }
}
