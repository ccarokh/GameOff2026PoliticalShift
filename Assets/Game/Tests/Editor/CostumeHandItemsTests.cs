using System.Linq;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A voter in a costume with arms of its own (#3536: the T-rex, Hands = Hidden) holds nothing
/// that would float beside it: no hammer (it fights with its fists) and no blaster. Its balloon
/// it keeps, tied to the side of the costume (#3605). Every other voter holds it in its hand.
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
    public void TheTRex_CarriesItsBalloon_TiedToTheSideOfTheCostume()
    {
        int rex = Enumerable.Range(0, 20000).First(s => Hat(s) == TRex && VoterPartyMarkers.Roll(s).Far == VoterPartyMarkers.FarMarker.Balloon);
        CharacterAppearance appearance = Build(rex, out VoterPartyLook look);

        Assert.IsNotNull(look.Balloon, "the balloon as rolled, no sash instead");
        Vector3 end = StringEnd(look);
        Transform shoulder = appearance.Bones[HumanRig.RightUpperArm];
        Assert.That(Vector3.Distance(end, shoulder.position), Is.LessThan(1e-3f), "the string ends at the costume's side");

        CharacterPart costume = m_Catalog.Headwear.Parts[appearance.Genome[CharacterSlot.Headwear].Part];
        Assert.AreEqual(costume.ArmsOut, appearance.TPose[HumanRig.RightUpperArm].x, 1e-4f, "the shoulder sits on the side of the costume");
        Assert.Greater(costume.ArmsOut, HumanRig.Shoulder(appearance.Genome.Human).x, "out of the body, where it is seen");
        Assert.Greater(look.Balloon.localPosition.x, appearance.TPose[HumanRig.RightUpperArm].x, "it floats out beyond the costume, the string hangs free");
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
