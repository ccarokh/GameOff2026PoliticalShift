using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A voter in a costume with arms of its own (#3536: the T-rex, Hands = Hidden) holds nothing
/// that would float beside it: no hammer (it fights with its fists) and no blaster. Its balloon
/// it keeps (#3605), tied to the tip of its little arm and floating out in front of it, the
/// string never through the costume (#3643). Every other voter holds it in its hand.
/// </summary>
public class CostumeHandItemsTests
{
    private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
    private const string TRex = "Head_Prop_Costume_TRex";

    private CharacterPartCatalog m_Catalog;
    private GameObject m_Made;

    [SetUp]
    public void SetUp()
    {
        m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
        Assert.IsNotNull(m_Catalog);
    }

    [TearDown]
    public void TearDown()
    {
        if (m_Made != null)
        {
            Object.DestroyImmediate(m_Made);
        }
    }

    [Test]
    public void TheTRex_ShowsNoHands_TheBananaAndTheRestDo()
    {
        int rex = Enumerable.Range(0, 20000).First(s => Hat(s) == TRex);
        int banana = Enumerable.Range(0, 20000).First(s => Hat(s) == "Head_Prop_Costume_Banana");
        int plain = Enumerable.Range(0, 20000).First(s => Hat(s) == null);

        Assert.IsFalse(VoterNpc.HandsShow(m_Catalog, CharacterGenome.Generate(m_Catalog, rex)));
        Assert.IsTrue(VoterNpc.HandsShow(m_Catalog, CharacterGenome.Generate(m_Catalog, banana)), "the banana's gloves show");
        Assert.IsTrue(VoterNpc.HandsShow(m_Catalog, CharacterGenome.Generate(m_Catalog, plain)));
    }

    [Test]
    public void TheString_IsTiedToTheHand_OrWithoutHandsToTheShoulder()
    {
        Assert.AreEqual(HumanRig.RightHand, VoterPartyMarkers.BalloonTie(true), "with hands as before");
        Assert.AreEqual(HumanRig.RightUpperArm, VoterPartyMarkers.BalloonTie(false));
    }

    [Test]
    public void TheCatalog_KnowsWhereTheTRexTiesItsString()
    {
        // Read from the meshes (#3643) and saved with the catalog: the build can't read them.
        CharacterPart rex = m_Catalog.Headwear.Parts.First(p => p.Prefab != null && p.Prefab.name == TRex);
        Assert.AreEqual(CharacterPart.FrontmostAtShoulders(rex.Prefab), rex.StringTie, "the catalog is up to date");
        Assert.Greater(rex.StringTie.x, 0.1f, "on its right");
        Assert.Greater(rex.StringTie.z, 0.5f, "out in front: the tip of its little arm");
        Assert.That(rex.StringTie.y, Is.InRange(HumanRig.ShoulderHeights.x - 0.05f, HumanRig.ShoulderHeights.y + 0.05f));

        CharacterPart banana = m_Catalog.Headwear.Parts.First(p => p.Prefab != null && p.Prefab.name == "Head_Prop_Costume_Banana");
        Assert.AreEqual(Vector3.zero, banana.StringTie, "the banana holds it in its glove");
    }

    [Test]
    public void TheTRex_CarriesItsBalloon_TiedToItsLittleArm_FloatingOutInFront()
    {
        CharacterAppearance appearance = Build(RexWithBalloon(), out VoterPartyLook look);
        Assert.IsNotNull(look.Balloon, "the balloon as rolled, no sash instead");

        Transform tie = TieOf(appearance);
        Assert.IsNotNull(tie, "a tie on the costume");
        Assert.That(Vector3.Distance(StringEnd(look), tie.position), Is.LessThan(1e-3f), "the string ends at the tie");

        Transform visual = look.Balloon.parent;
        Vector3 at = visual.InverseTransformPoint(tie.position);
        Vector3 balloon = look.Balloon.localPosition;
        Assert.Greater(balloon.x, at.x + 0.3f, "out to the side of the tie");
        Assert.Greater(balloon.z, at.z, "in front, not behind its back");
        Assert.Greater(balloon.y, at.y + 1f, "above");
    }

    [Test]
    public void TheTRexsString_NeverCutsTheCostume()
    {
        CharacterAppearance appearance = Build(RexWithBalloon(), out VoterPartyLook look);
        Transform tie = TieOf(appearance);
        Transform costume = tie.parent;

        // The costume as solid as it looks: a mesh collider on each of its meshes, hit from either side.
        var colliders = costume.GetComponentsInChildren<MeshFilter>().Select(filter => filter.gameObject.AddComponent<MeshCollider>()).ToList();
        foreach (MeshCollider collider in colliders)
        {
            collider.sharedMesh = collider.GetComponent<MeshFilter>().sharedMesh;
        }

        Physics.SyncTransforms();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            // The tie itself is outside: a ray out from it crosses the costume an even number of times.
            int crossings = Physics.RaycastAll(tie.position, Vector3.right, 20f).Count(hit => colliders.Contains(hit.collider));
            Assert.AreEqual(0, crossings % 2, "the tie is outside the costume");

            // The string, wherever the balloon bobs: no piece of it goes through the costume.
            FieldInfo phase = typeof(VoterPartyLook).GetField("m_Phase", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo lateUpdate = typeof(VoterPartyLook).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            var line = look.Balloon.GetComponent<LineRenderer>();
            float balloonRadius = 0.36f * look.Balloon.lossyScale.y;
            for (float bob = 0f; bob < 7f; bob += 0.35f)
            {
                phase.SetValue(look, bob);
                lateUpdate.Invoke(look, null);
                Physics.SyncTransforms();
                for (int i = 0; i + 1 < line.positionCount; i++)
                {
                    Vector3 from = line.GetPosition(i);
                    Vector3 to = line.GetPosition(i + 1);
                    if (i + 2 == line.positionCount)
                    {
                        // The last piece stops short of the tie, which lies on the surface.
                        to -= (to - from).normalized * 0.005f;
                    }

                    bool cuts = Physics.Linecast(from, to, out RaycastHit hit) && colliders.Contains(hit.collider);
                    Assert.IsFalse(cuts, $"bob {bob:0.00}: piece {i} of the string cuts the costume at {hit.point}");
                }

                Assert.IsFalse(Physics.OverlapSphere(look.Balloon.position, balloonRadius).Any(c => colliders.Contains(c)), $"bob {bob:0.00}: the balloon clear of the costume");
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
        }
    }

    private int RexWithBalloon()
    {
        return Enumerable.Range(0, 20000).First(s => Hat(s) == TRex && VoterPartyMarkers.Roll(s).Far == VoterPartyMarkers.FarMarker.Balloon);
    }

    private static Transform TieOf(CharacterAppearance appearance)
    {
        return appearance.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Balloon Tie");
    }

    [Test]
    public void EveryOtherVoter_HoldsItsBalloonInItsHand()
    {
        foreach (string hat in new[] { null, "Head_Prop_Costume_Banana" })
        {
            int seed = Enumerable.Range(0, 20000).First(s => Hat(s) == hat && VoterPartyMarkers.Roll(s).Far == VoterPartyMarkers.FarMarker.Balloon);
            CharacterAppearance appearance = Build(seed, out VoterPartyLook look);

            Assert.IsNotNull(look.Balloon, hat ?? "no hat");
            Assert.That(Vector3.Distance(StringEnd(look), appearance.Bones[HumanRig.RightHand].position), Is.LessThan(1e-3f), hat ?? "no hat");
            Object.DestroyImmediate(m_Made);
        }
    }

    [Test]
    public void WithoutHands_ItFightsWithItsFists()
    {
        Assert.IsTrue(VoterNpc.HitsBackWithFists(false, false), "hit with the hammer: no hammer of its own to draw");
        Assert.IsTrue(VoterNpc.HitsBackWithFists(true, false));
        Assert.IsFalse(VoterNpc.HitsBackWithFists(false, true), "everybody else draws the hammer as before");
        Assert.IsTrue(VoterNpc.HitsBackWithFists(true, true), "and fights back with its fists after a punch");
    }

    [Test]
    public void WithoutHands_ItIsNeverTheVoterWithTheBlaster()
    {
        m_Made = new GameObject("Flashmob test");
        var flashmob = m_Made.AddComponent<Flashmob>();
        var rex = new GameObject("T-rex").AddComponent<VoterNpc>();
        rex.transform.SetParent(m_Made.transform);
        typeof(VoterNpc).GetProperty(nameof(VoterNpc.ShowsHands)).SetValue(rex, false);

        flashmob.Adopt(rex);

        Assert.IsNull(flashmob.BlasterVoterNow);
        Assert.IsFalse(rex.TryGetComponent(out VoterBlaster _), "no blaster to float beside it");

        var voter = new GameObject("Voter").AddComponent<VoterNpc>();
        voter.transform.SetParent(m_Made.transform);
        flashmob.Adopt(voter);
        Assert.AreEqual(voter, flashmob.BlasterVoterNow, "with hands as before");
    }

    /// <summary>Builds the voter with <paramref name="seed"/> as VoterNpc does, in red.</summary>
    private CharacterAppearance Build(int seed, out VoterPartyLook look)
    {
        m_Made = new GameObject("Voter");
        var appearance = m_Made.AddComponent<CharacterAppearance>();
        appearance.Initialize(m_Catalog, seed);
        CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
        VoterPartyMarkers.Choice choice = VoterPartyMarkers.Roll(seed);
        VoterPartyMarkers.PrepareGenome(genome, choice);
        appearance.Apply(genome);
        appearance.BuildAvatar();
        look = VoterPartyMarkers.Dress(appearance, Party.Red, choice);
        Assert.IsNotNull(look);
        return appearance;
    }

    private static Vector3 StringEnd(VoterPartyLook look)
    {
        var line = look.Balloon.GetComponent<LineRenderer>();
        return line.GetPosition(line.positionCount - 1);
    }

    private string Hat(int seed)
    {
        CharacterGenome genome = CharacterGenome.Generate(m_Catalog, seed);
        if (!genome.Human.Enabled)
        {
            return "-";
        }

        SlotChoice hat = genome[CharacterSlot.Headwear];
        return hat.IsEmpty ? null : CharacterGenome.PartName(m_Catalog, genome, CharacterSlot.Headwear);
    }
}
