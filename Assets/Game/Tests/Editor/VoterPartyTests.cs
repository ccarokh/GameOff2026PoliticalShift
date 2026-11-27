using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Voters show their party - and some are undecided (#3506): 55 : 45 : 20 for opponent,
/// player's party and undecided, drawn from a shuffle bag (#3522), so a day really ends up
/// with 45 % of the votes for the player; undecided voters wear no marker and vote opponent
/// or own party 55 : 45 in the booth; everybody else wears a far and a near marker with the
/// party's symbol (star red, wave blue).
/// </summary>
public class VoterPartyTests
{
    private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";

    [Test]
    public void Bag_FiftyFiveFortyFiveTwenty_HoldsOverADay()
    {
        var random = new System.Random(3522);
        var bag = new VoterLeaningBag(55f, 45f, 20f);
        int opponent = 0, own = 0, undecided = 0, ownVotes = 0;

        // A busy day: the shares have to be right after it, not only after a million voters.
        const int Voters = 240;
        for (int i = 0; i < Voters; i++)
        {
            Party? leaning = bag.Draw((float)random.NextDouble(), (float)random.NextDouble(), Party.Red, Party.Blue, out Party vote);
            if (leaning == null)
            {
                undecided++;
            }
            else if (leaning == Party.Blue)
            {
                opponent++;
            }
            else
            {
                own++;
            }

            if (vote == Party.Red)
            {
                ownVotes++;
            }
        }

        Assert.AreEqual(Voters * 55 / 120, opponent, 2, "opponent 55 of 120");
        Assert.AreEqual(Voters * 45 / 120, own, 2, "own party 45 of 120");
        Assert.AreEqual(Voters * 20 / 120, undecided, 2, "undecided 20 of 120");
        Assert.AreEqual(0.45, ownVotes / (double)Voters, 0.03, "45 % of the votes go to the player's party");
    }

    [Test]
    public void Bag_EveryTwentyFourVoters_AreTheWholeBag()
    {
        var bag = new VoterLeaningBag(55f, 45f, 20f);

        Assert.AreEqual(24, bag.Leaning.Size);
        Assert.AreEqual(11, bag.Leaning.TicketsFor(0), "opponent");
        Assert.AreEqual(9, bag.Leaning.TicketsFor(1), "player's party");
        Assert.AreEqual(4, bag.Leaning.TicketsFor(2), "undecided");

        // One bag, drawn empty: exactly those tickets, in whatever order.
        var random = new System.Random(7);
        int own = 0;
        for (int i = 0; i < 24; i++)
        {
            Assert.AreEqual(24 - i, bag.Leaning.Remaining);
            if (bag.Leaning.Draw((float)random.NextDouble()) == 1)
            {
                own++;
            }
        }

        Assert.AreEqual(9, own);
        Assert.AreEqual(0, bag.Leaning.Remaining);
    }

    [Test]
    public void Bag_DrawsInARandomOrder()
    {
        var a = new VoterLeaningBag(55f, 45f, 20f);
        var b = new VoterLeaningBag(55f, 45f, 20f);
        var randomA = new System.Random(1);
        var randomB = new System.Random(2);
        int different = 0;
        for (int i = 0; i < 24; i++)
        {
            if (a.Leaning.Draw((float)randomA.NextDouble()) != b.Leaning.Draw((float)randomB.NextDouble()))
            {
                different++;
            }
        }

        Assert.Greater(different, 3, "two bags come out in different orders");
    }

    [Test]
    public void Bag_FollowsThePlayer_NotTheColour()
    {
        var bag = new VoterLeaningBag(1f, 0f, 0f);
        Assert.AreEqual(Party.Red, bag.Draw(0.5f, 0.5f, Party.Blue, Party.Red, out Party vote), "opponent of a blue player");
        Assert.AreEqual(Party.Red, vote);

        var own = new VoterLeaningBag(0f, 1f, 0f);
        Assert.AreEqual(Party.Blue, own.Draw(0.5f, 0.5f, Party.Blue, Party.Red, out Party ownVote), "a blue player's own party");
        Assert.AreEqual(Party.Blue, ownVote);
    }

    [Test]
    public void Bag_OddWeights()
    {
        var none = new VoterLeaningBag(0f, 0f, 0f);
        Assert.AreEqual(Party.Blue, none.Draw(0.5f, 0.5f, Party.Red, Party.Blue, out _), "no weights: opponent");

        var undecided = new VoterLeaningBag(0f, 0f, 5f);
        Assert.IsNull(undecided.Draw(0.5f, 0.5f, Party.Red, Party.Blue, out _), "only undecided");

        var negative = new VoterLeaningBag(-3f, 1f, 0f);
        Assert.AreEqual(Party.Red, negative.Draw(0.5f, 0.5f, Party.Red, Party.Blue, out _), "negative counts as 0");
    }

    [Test]
    public void Bag_SmallWeight_KeepsATicket()
    {
        int[] tickets = ShuffleBag.Distribute(new[] { 100f, 100f, 1f }, 24);

        Assert.AreEqual(24, tickets[0] + tickets[1] + tickets[2], "the bag holds exactly its size");
        Assert.AreEqual(1, tickets[2], "a weight above zero never falls out of the bag");
    }

    [Test]
    public void Undecided_VoteWithTheSameWeights_InTheBooth()
    {
        var random = new System.Random(77);
        var bag = new VoterLeaningBag(55f, 45f, 20f);
        int opponent = 0;
        const int Votes = 240;
        for (int i = 0; i < Votes; i++)
        {
            if (bag.UndecidedVote.Draw((float)random.NextDouble()) == 0)
            {
                opponent++;
            }
        }

        Assert.AreEqual(0.55, opponent / (double)Votes, 0.02);
    }

    [Test]
    public void Markers_RolledFromTheSeed_AllKindsOccur()
    {
        var far = new Dictionary<VoterPartyMarkers.FarMarker, int>();
        var near = new Dictionary<VoterPartyMarkers.NearMarker, int>();
        for (int seed = 1; seed <= 3000; seed++)
        {
            VoterPartyMarkers.Choice choice = VoterPartyMarkers.Roll(seed);
            Assert.AreEqual(choice.Far, VoterPartyMarkers.Roll(seed).Far, "same seed, same markers");
            far[choice.Far] = far.TryGetValue(choice.Far, out int f) ? f + 1 : 1;
            near[choice.Near] = near.TryGetValue(choice.Near, out int n) ? n + 1 : 1;
        }

        Assert.AreEqual(4, far.Count, "cap, scarf, sash and balloon");
        Assert.AreEqual(2, near.Count, "pin and rosette");
        Assert.Greater(far[VoterPartyMarkers.FarMarker.Cap], far[VoterPartyMarkers.FarMarker.Balloon], "the cap is the most common far marker");
    }

    [Test]
    public void Cap_ReplacesTheHat_LeavesOutTheGlasses_AndFlattensTheHair()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
        var cap = new VoterPartyMarkers.Choice { Far = VoterPartyMarkers.FarMarker.Cap };
        var scarf = new VoterPartyMarkers.Choice { Far = VoterPartyMarkers.FarMarker.Scarf };
        for (int seed = 1; seed < 200; seed++)
        {
            CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
            bool hadHat = !genome[CharacterSlot.Headwear].IsEmpty;
            bool hadGlasses = !genome[CharacterSlot.Eyewear].IsEmpty;
            VoterPartyMarkers.PrepareGenome(genome, scarf);
            Assert.AreEqual(hadHat, !genome[CharacterSlot.Headwear].IsEmpty, "a scarf leaves the hat");
            Assert.AreEqual(hadGlasses, !genome[CharacterSlot.Eyewear].IsEmpty, "and the glasses (#3535)");

            VoterPartyMarkers.PrepareGenome(genome, cap);
            Assert.IsTrue(genome[CharacterSlot.Headwear].IsEmpty);
            Assert.IsTrue(genome[CharacterSlot.Eyewear].IsEmpty, "the brim of the party cap would cut through any glasses (#3535)");
            Assert.IsTrue(genome.Human.Capped);
        }
    }

    [TestCase(Party.Red)]
    [TestCase(Party.Blue)]
    public void EveryMarker_IsPutOnTheBuiltVoter(Party party)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
        foreach (VoterPartyMarkers.FarMarker far in System.Enum.GetValues(typeof(VoterPartyMarkers.FarMarker)))
        {
            foreach (VoterPartyMarkers.NearMarker near in System.Enum.GetValues(typeof(VoterPartyMarkers.NearMarker)))
            {
                var choice = new VoterPartyMarkers.Choice { Far = far, Near = near };
                var go = new GameObject("Marker Probe");
                try
                {
                    var appearance = go.AddComponent<CharacterAppearance>();
                    appearance.Initialize(catalog, 12);
                    CharacterGenome genome = CharacterGenome.Generate(catalog, 12);
                    VoterPartyMarkers.PrepareGenome(genome, choice);
                    appearance.Apply(genome);
                    appearance.BuildAvatar();

                    VoterPartyLook look = VoterPartyMarkers.Dress(appearance, party, choice);
                    Assert.IsNotNull(look, $"{far}/{near}");
                    Assert.AreEqual(party, look.Party);
                    MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>();
                    var named = new List<string>();
                    foreach (MeshRenderer renderer in renderers)
                    {
                        if (renderer.name.StartsWith("Party "))
                        {
                            named.Add(renderer.name);
                            Assert.Greater(renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount, 0, renderer.name);
                        }
                    }

                    Assert.AreEqual(2, named.Count, $"one far and one near marker: {string.Join(", ", named)}");
                    Assert.AreEqual(far == VoterPartyMarkers.FarMarker.Balloon, look.Balloon != null);
                    foreach (Collider collider in go.GetComponentsInChildren<Collider>())
                    {
                        Assert.IsFalse(collider.name.StartsWith("Party "), "markers never block a hit");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }
    }

    [Test]
    public void Symbols_StarForRed_WaveForBlue_DifferInShape()
    {
        Assert.IsTrue(PartySymbols.OnSymbol(Party.Red, 0f, 0f), "middle of the star");
        Assert.IsTrue(PartySymbols.OnSymbol(Party.Red, 0f, 0.9f), "top point");
        Assert.IsFalse(PartySymbols.OnSymbol(Party.Red, 0.7f, 0.7f), "between two points");

        int differ = 0;
        for (int y = -10; y <= 10; y++)
        {
            for (int x = -10; x <= 10; x++)
            {
                if (PartySymbols.OnSymbol(Party.Red, x / 10f, y / 10f) != PartySymbols.OnSymbol(Party.Blue, x / 10f, y / 10f))
                {
                    differ++;
                }
            }
        }

        Assert.Greater(differ, 441 / 4, "readable without colour: the shapes differ in a large part");
    }

    [Test]
    public void MarkerMesh_FacesOutwards()
    {
        var mesh = new MarkerMesh(1);
        mesh.AddSphere(0, Vector3.one, new Vector3(0.3f, 0.4f, 0.3f), 12, 8);
        mesh.AddTorus(0, Vector3.zero, 0.5f, 0.06f, 16, 6, 4f);
        mesh.AddTiltedBand(0, Vector3.zero, 0.5f, 0.5f, 0.1f, 16);
        Mesh built = mesh.Build("Probe");
        try
        {
            int[] triangles = built.GetTriangles(0);
            Vector3[] vertices = built.vertices;
            Vector3[] normals = built.normals;
            Assert.Greater(triangles.Length, 0);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                Vector3 face = Vector3.Cross(b - a, c - a);
                Assert.GreaterOrEqual(Vector3.Dot(face, normals[triangles[i]] + normals[triangles[i + 1]] + normals[triangles[i + 2]]), 0f);
            }
        }
        finally
        {
            Object.DestroyImmediate(built);
        }
    }
}
