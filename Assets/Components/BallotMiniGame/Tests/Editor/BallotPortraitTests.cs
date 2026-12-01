using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using UnityEngine;

/**
 * #3619: with a picture of each candidate the ballot prints a portrait in a frame of the
 * party colour in front of every name - and nothing else moves: the circles, the rows and
 * where a cross counts stay as they are. Without pictures (or with only one) it is the
 * ballot as before.
 */
public class BallotPortraitTests
{
    private static readonly string[] Names = { "Comrade Vlad", "Comrade Vlad" };
    private static readonly Color32[] Colors = { new Color32(200, 60, 55, 255), new Color32(50, 95, 180, 255) };
    private static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);

    private Texture2D m_Green;
    private Texture2D m_Yellow;

    [SetUp]
    public void SetUp()
    {
        // Not readable, like the posters: the ballot must read them through the GPU.
        m_Green = Solid(new Color32(40, 170, 60, 255));
        m_Yellow = Solid(new Color32(240, 200, 30, 255));
    }

    [TearDown]
    public void TearDown()
    {
        BallotLayout.ResetPrint();
        Object.DestroyImmediate(m_Green);
        Object.DestroyImmediate(m_Yellow);
    }

    private static Texture2D Solid(Color32 colour)
    {
        var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        var px = new Color32[32 * 32];
        for (int i = 0; i < px.Length; i++) px[i] = colour;
        texture.SetPixels32(px);
        texture.Apply(false, true);
        return texture;
    }

    private static Color32 At(Color32[] px, float u, float v)
    {
        return px[Mathf.RoundToInt(u * BallotLayout.TexWidth) + Mathf.RoundToInt(v * BallotLayout.TexHeight) * BallotLayout.TexWidth];
    }

    private static float RowV(int row) => BallotLayout.CircleCenterPx(row).y / BallotLayout.TexHeight;

    private static float PortraitMiddleU => (BallotLayout.PortraitLeftU + BallotLayout.PortraitRightU) * 0.5f;

    private static void AssertNear(Color32 expected, Color32 actual, int tolerance, string what)
    {
        Assert.LessOrEqual(Mathf.Abs(expected.r - actual.r), tolerance, $"{what}: {actual} instead of {expected}");
        Assert.LessOrEqual(Mathf.Abs(expected.g - actual.g), tolerance, $"{what}: {actual} instead of {expected}");
        Assert.LessOrEqual(Mathf.Abs(expected.b - actual.b), tolerance, $"{what}: {actual} instead of {expected}");
    }

    [Test]
    public void Portraits_StandInFrontOfTheNames_InTheirPartyColour()
    {
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
        Assert.IsTrue(BallotLayout.HasPortraits);
        Color32[] px = BallotLayout.GetBasePixels();

        AssertNear(new Color32(40, 170, 60, 255), At(px, PortraitMiddleU, RowV(0)), 3, "the first candidate's picture");
        AssertNear(new Color32(240, 200, 30, 255), At(px, PortraitMiddleU, RowV(1)), 3, "the second candidate's picture");

        // The frame round it: the party colour, just outside the picture.
        float frameU = BallotLayout.PortraitLeftU - 1f / BallotLayout.TexWidth;
        Assert.AreEqual(Colors[0], At(px, frameU, RowV(0)));
        Assert.AreEqual(Colors[1], At(px, frameU, RowV(1)));
    }

    [Test]
    public void Portraits_LeaveCirclesAndRowsWhereTheyWere()
    {
        Vector2[] before = { BallotLayout.CircleCenterPx(0), BallotLayout.CircleCenterPx(1) };
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
        Color32[] px = BallotLayout.GetBasePixels();
        for (int option = 0; option < BallotLayout.OptionCount; option++)
        {
            Assert.AreEqual(before[option], BallotLayout.CircleCenterPx(option));
            Vector2 c = BallotLayout.CircleCenterPx(option);
            float r = BallotLayout.CircleRadiusPx - 4f;
            for (int y = Mathf.RoundToInt(c.y - r); y <= Mathf.RoundToInt(c.y + r); y++)
            {
                for (int x = Mathf.RoundToInt(c.x - r); x <= Mathf.RoundToInt(c.x + r); x++)
                {
                    if ((x - c.x) * (x - c.x) + (y - c.y) * (y - c.y) > r * r) continue;
                    Color32 p = px[x + y * BallotLayout.TexWidth];
                    Assert.Greater(p.r + p.g + p.b, 600, $"circle {option} stays free for the cross");
                }
            }

            // The portrait stays inside its row.
            float v = c.y / BallotLayout.TexHeight;
            Assert.Less(v + BallotLayout.PortraitHalfV, v + 0.095f);
        }

        Assert.Less(BallotLayout.PortraitRightU, 0.665f, "left of the divider before the circles");
    }

    [Test]
    public void OtherOrder_TakesThePortraitWithTheCandidate()
    {
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
        Color32[] swapped = BallotLayout.Render(new[] { 1, 0 }, false);
        AssertNear(new Color32(240, 200, 30, 255), At(swapped, PortraitMiddleU, RowV(0)), 3, "the second candidate on top");
        AssertNear(new Color32(40, 170, 60, 255), At(swapped, PortraitMiddleU, RowV(1)), 3, "the first candidate below");
    }

    [Test]
    public void Misprint_HasNoPortrait_OnlyItsGrey()
    {
        // The misprint's washed-out grey, as the plain ballot prints it in its small field.
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null);
        Color32 grey = At(BallotLayout.Render(null, false, true), 0.14f, RowV(BallotLayout.MisprintOption));

        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
        Color32[] misprint = BallotLayout.Render(null, false, true);
        Assert.AreEqual(grey, At(misprint, PortraitMiddleU, RowV(BallotLayout.MisprintOption)), "a grey field, no face");
    }

    [Test]
    public void OnePictureOrNone_IsTheBallotAsBefore()
    {
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null);
        Color32[] plain = (Color32[])BallotLayout.GetBasePixels().Clone();
        Assert.IsFalse(BallotLayout.HasPortraits);

        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, null }, Whole);
        Assert.IsFalse(BallotLayout.HasPortraits, "both or none");
        CollectionAssert.AreEqual(plain, BallotLayout.GetBasePixels());

        // The plain ballot keeps its small colour field.
        Assert.AreEqual(Colors[0], At(plain, 0.14f, RowV(0)));
    }

    [Test]
    public void NewPortraits_Reprint_SamePortraits_DoNot()
    {
        int changes = 0;
        void Count() => changes++;
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
        BallotLayout.Changed += Count;
        try
        {
            BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
            Assert.AreEqual(0, changes);
            BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Yellow, m_Green }, Whole);
            Assert.AreEqual(1, changes);
        }
        finally
        {
            BallotLayout.Changed -= Count;
        }
    }

    [Test]
    public void Grayscale_TurnsThePortraitsGrey_TooButKeepsThemApart()
    {
        BallotLayout.Configure("Ballot", "One cross", Names, Colors, null, new Texture[] { m_Green, m_Yellow }, Whole);
        Color32[] copy = BallotLayout.Render(null, true);
        Color32 top = At(copy, PortraitMiddleU, RowV(0)), bottom = At(copy, PortraitMiddleU, RowV(1));
        Assert.AreEqual(top.r, top.b);
        Assert.Greater(Mathf.Abs(top.r - bottom.r), 30, "still two different pictures");
    }
}
