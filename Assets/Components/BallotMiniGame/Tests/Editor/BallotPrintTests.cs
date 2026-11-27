using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using UnityEngine;

/**
 * The print on the ballot (BallotLayout): the candidates' names stand in their rows, the
 * circles stay free for the cross, a changed print reaches ballots that already lie there,
 * and the rows can be printed in another order and as a black-and-white copy.
 */
public class BallotPrintTests
{
    private static readonly string[] Names = { "The Don", "Tired Joey" };
    private static readonly Color32[] Colors = { new Color32(200, 60, 55, 255), new Color32(50, 95, 180, 255) };

    [SetUp]
    public void SetUp()
    {
        BallotLayout.Configure("Ballot", "Mark one candidate only", Names, Colors, null);
    }

    [TearDown]
    public void TearDown()
    {
        BallotLayout.ResetPrint();
    }

    /// <summary>Dark pixels (print) in a rectangle given in uv.</summary>
    private static int Dark(Color32[] px, float u0, float v0, float u1, float v1)
    {
        int count = 0;
        for (int y = Mathf.RoundToInt(v0 * BallotLayout.TexHeight); y < Mathf.RoundToInt(v1 * BallotLayout.TexHeight); y++)
        {
            for (int x = Mathf.RoundToInt(u0 * BallotLayout.TexWidth); x < Mathf.RoundToInt(u1 * BallotLayout.TexWidth); x++)
            {
                Color32 c = px[x + y * BallotLayout.TexWidth];
                if (c.r < 110 && c.g < 110 && c.b < 110) count++;
            }
        }

        return count;
    }

    private static float RowV(int row) => BallotLayout.CircleCenterPx(row).y / BallotLayout.TexHeight;

    [Test]
    public void Names_ArePrintedInTheirRows()
    {
        Color32[] px = BallotLayout.GetBasePixels();

        for (int row = 0; row < BallotLayout.OptionCount; row++)
        {
            float v = RowV(row);
            Assert.Greater(Dark(px, 0.225f, v - 0.03f, 0.648f, v + 0.06f), 400, "a name stands in row " + row);
        }

        Assert.AreEqual("The Don", BallotLayout.NameOf(0));
        Assert.AreEqual("Tired Joey", BallotLayout.NameOf(1));
    }

    [Test]
    public void Circles_StayFreeForTheCross()
    {
        Color32[] px = BallotLayout.GetBasePixels();

        for (int option = 0; option < BallotLayout.OptionCount; option++)
        {
            Vector2 c = BallotLayout.CircleCenterPx(option);
            float r = BallotLayout.CircleRadiusPx - 4f;
            for (int y = Mathf.RoundToInt(c.y - r); y < c.y + r; y++)
            {
                for (int x = Mathf.RoundToInt(c.x - r); x < c.x + r; x++)
                {
                    if ((new Vector2(x + 0.5f, y + 0.5f) - c).magnitude > r) continue;
                    Color32 p = px[x + y * BallotLayout.TexWidth];
                    Assert.Greater(p.r, 200, "nothing printed inside the circle of option " + option);
                }
            }
        }
    }

    [Test]
    public void DifferentNames_PrintDifferently()
    {
        var before = (Color32[])BallotLayout.GetBasePixels().Clone();
        int changes = 0;
        BallotLayout.Changed += Count;
        try
        {
            BallotLayout.Configure("Ballot", "Mark one candidate only", new[] { "Someone Else", "Tired Joey" }, Colors, null);
        }
        finally
        {
            BallotLayout.Changed -= Count;
        }

        Color32[] after = BallotLayout.GetBasePixels();
        int different = 0;
        for (int i = 0; i < before.Length; i++)
        {
            if (!before[i].Equals(after[i])) different++;
        }

        Assert.AreEqual(1, changes, "one change, announced once");
        Assert.Greater(different, 200);

        void Count() => changes++;
    }

    [Test]
    public void SamePrint_AnnouncesNothing()
    {
        int changes = 0;
        void Count() => changes++;
        BallotLayout.Changed += Count;
        BallotLayout.Configure("Ballot", "Mark one candidate only", Names, Colors, null);
        BallotLayout.Changed -= Count;

        Assert.AreEqual(0, changes);
    }

    [Test]
    public void LyingBallot_ReprintsAndKeepsItsInk()
    {
        var paint = new BallotPaintSurface();
        BallotMarks.PaintCross(paint, 0, 2.6f);
        int ink = paint.InkPixels;

        BallotLayout.Configure("Stimmzettel", "Nur einen Kandidaten ankreuzen", Names, Colors, null);
        paint.ApplyIfDirty();
        BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());
        Color32 printed = paint.Texture.GetPixel(10, 10);
        paint.Dispose();

        Assert.AreEqual(ink, paint.InkPixels);
        Assert.IsTrue(result.IsValid);
        Assert.AreEqual(0, result.option);
        Assert.Greater(printed.r, 200, "still paper where nothing is printed");
    }

    [Test]
    public void OtherOrder_SwapsTheRows()
    {
        Color32[] normal = BallotLayout.Render(null, false);
        Color32[] swapped = BallotLayout.Render(new[] { 1, 0 }, false);

        // The colour field of the top row shows who stands there.
        int x = Mathf.RoundToInt(0.14f * BallotLayout.TexWidth);
        int top = Mathf.RoundToInt(RowV(0) * BallotLayout.TexHeight), bottom = Mathf.RoundToInt(RowV(1) * BallotLayout.TexHeight);
        Assert.AreEqual(Colors[0], normal[x + top * BallotLayout.TexWidth]);
        Assert.AreEqual(Colors[1], swapped[x + top * BallotLayout.TexWidth]);
        Assert.AreEqual(Colors[0], swapped[x + bottom * BallotLayout.TexWidth]);
    }

    [Test]
    public void Grayscale_HasNoColourLeft()
    {
        Color32[] copy = BallotLayout.Render(null, true);

        foreach (Color32 c in copy)
        {
            Assert.IsTrue(c.r == c.g && c.g == c.b);
        }
    }

    [Test]
    public void Print_RowsAndOptions_AreTheSameSeenFromBothSides()
    {
        var print = new BallotPrint(new[] { 1, 0 }, false);

        Assert.AreEqual(1, print.RowOf(0));
        Assert.AreEqual(0, print.RowOf(1));
        Assert.AreEqual(1, print.OptionInRow(0));
        Assert.AreEqual(0, print.OptionInRow(1));
        Assert.IsFalse(print.IsInOrder);
        Assert.IsTrue(default(BallotPrint).IsNormal);
    }

    [Test]
    public void Print_NoPermutation_IsTheNormalOrder()
    {
        Assert.IsTrue(new BallotPrint(new[] { 0, 0 }, false).IsInOrder);
        Assert.IsTrue(new BallotPrint(new[] { 5 }, false).IsInOrder);
    }

    [Test]
    public void For_Normal_NeverShuffles_Shuffled_UsesBothOrders()
    {
        var random = new System.Random(4);
        Assert.IsTrue(BallotPrint.For(BallotDifficulty.Normal, random).IsNormal);

        int swapped = 0;
        for (int i = 0; i < 200; i++)
        {
            BallotPrint print = BallotPrint.For(BallotDifficulty.Shuffled, random);
            Assert.IsFalse(print.Grayscale);
            if (!print.IsInOrder) swapped++;
        }

        Assert.That(swapped, Is.InRange(60, 140), "about every second ballot the other way round");
        Assert.IsTrue(BallotPrint.For(BallotDifficulty.ShuffledCopy, random).Grayscale);
    }

    [Test]
    public void Shuffled_CrossCountsForTheCandidate_NotForTheRow()
    {
        // Option 0 stands in the lower row: its cross goes there and counts for option 0.
        var paint = new BallotPaintSurface(new BallotPrint(new[] { 1, 0 }, true));
        BallotMarks.PaintCross(paint, 0, 2.6f);
        BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());
        int lowerRow = paint.InkAround(BallotLayout.CircleCenterPx(1), BallotLayout.CircleRadiusPx);
        int upperRow = paint.InkAround(BallotLayout.CircleCenterPx(0), BallotLayout.CircleRadiusPx);
        paint.Dispose();

        Assert.IsTrue(result.IsValid);
        Assert.AreEqual(0, result.option);
        Assert.Greater(lowerRow, 40);
        Assert.AreEqual(0, upperRow);
    }

    [Test]
    public void Shuffled_StampLandsOnTheCandidateOfTheClickedRow()
    {
        var paint = new BallotPaintSurface(new BallotPrint(new[] { 1, 0 }, false));
        float upperRowV = BallotLayout.CircleCenterPx(0).y / BallotLayout.TexHeight;
        int option = paint.OptionNearest(upperRowV);
        paint.Dispose();

        Assert.AreEqual(1, option, "the upper row holds option 1 on this ballot");
    }

    [Test]
    public void Misprint_PrintsAThirdRow_WithItsOwnName()
    {
        Color32[] normal = BallotLayout.GetPixels(default);
        Color32[] misprinted = BallotLayout.GetPixels(new BallotPrint(null, false, true));

        float v = RowV(BallotLayout.MisprintOption);
        Assert.Greater(Dark(misprinted, 0.225f, v - 0.03f, 0.648f, v + 0.06f), 400, "the third name is printed");
        Assert.AreEqual(0, Dark(normal, 0.225f, v - 0.03f, 0.648f, v + 0.06f), "without the misprint the row stays empty");
        Assert.AreEqual(BallotLayout.DefaultMisprintName, BallotLayout.NameOf(BallotLayout.MisprintOption),
            "the two candidates do not overwrite his name");
        Assert.AreEqual(2, BallotLayout.OptionCount, "only two options can be voted for");
        Assert.AreEqual(3, BallotLayout.RowCount(true));
    }

    [Test]
    public void Misprint_ACrossForHim_MakesTheBallotInvalid()
    {
        var paint = new BallotPaintSurface(new BallotPrint(null, false, true));
        BallotMarks.PaintCross(paint, BallotLayout.MisprintOption, 2.6f);
        BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());
        paint.Dispose();

        Assert.AreEqual(BallotVerdict.Misprint, result.verdict);
        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(-1, result.option);
    }

    [Test]
    public void Misprint_HisCrossSpoilsEvenAGoodVote()
    {
        var paint = new BallotPaintSurface(new BallotPrint(null, false, true));
        BallotMarks.PaintCross(paint, 0, 2.6f);
        Assert.IsTrue(BallotValidator.Evaluate(paint, new BallotValidationSettings()).IsValid, "a proper vote first");

        BallotMarks.PaintCross(paint, BallotLayout.MisprintOption, 2.6f);
        BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());
        paint.Dispose();

        Assert.AreEqual(BallotVerdict.Misprint, result.verdict);
    }

    [Test]
    public void Misprint_OnANormalBallot_HasNoThirdCircle()
    {
        var paint = new BallotPaintSurface();
        BallotMarks.PaintCross(paint, BallotLayout.MisprintOption, 2.6f);
        int ink = paint.InkPixels;
        BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());
        paint.Dispose();

        Assert.AreEqual(0, ink, "nothing to cross without the misprint");
        Assert.AreEqual(BallotVerdict.NoMark, result.verdict);
    }

    [Test]
    public void Misprint_Shuffled_MovesWithTheRows_AndHasItsOwnPrint()
    {
        // The misprint stands in the top row, option 0 below it.
        var print = new BallotPrint(new[] { 2, 0, 1 }, false, true);

        Assert.AreEqual(0, print.RowOf(BallotLayout.MisprintOption));
        Assert.AreEqual(BallotLayout.MisprintOption, print.OptionInRow(0));
        Assert.AreEqual("201m", print.Key);
        Assert.AreEqual("012m", new BallotPrint(null, false, true).Key, "in order, with the misprint");
        Assert.IsFalse(new BallotPrint(null, false, true).IsNormal);

        var paint = new BallotPaintSurface(print);
        BallotMarks.PaintCross(paint, BallotLayout.MisprintOption, 2.6f);
        int top = paint.InkAround(BallotLayout.CircleCenterPx(0), BallotLayout.CircleRadiusPx);
        BallotResult result = BallotValidator.Evaluate(paint, new BallotValidationSettings());
        int option = paint.OptionNearest(BallotLayout.CircleCenterPx(0).y / BallotLayout.TexHeight);
        paint.Dispose();

        Assert.Greater(top, 40, "his cross goes into the top row of this ballot");
        Assert.AreEqual(BallotVerdict.Misprint, result.verdict);
        Assert.AreEqual(BallotLayout.MisprintOption, option, "a stamp on the top row hits the misprint here");
    }

    [Test]
    public void Shuffled_PrintShowsTheOtherCandidateOnTop()
    {
        Color32[] normal = BallotLayout.GetPixels(default);
        Color32[] swapped = BallotLayout.GetPixels(new BallotPrint(new[] { 1, 0 }, false));
        int x = Mathf.RoundToInt(0.14f * BallotLayout.TexWidth);
        int top = Mathf.RoundToInt(RowV(0) * BallotLayout.TexHeight);

        Assert.AreEqual(Colors[0], normal[x + top * BallotLayout.TexWidth]);
        Assert.AreEqual(Colors[1], swapped[x + top * BallotLayout.TexWidth]);
        Assert.AreSame(swapped, BallotLayout.GetPixels(new BallotPrint(new[] { 1, 0 }, false)), "printed once, then kept");
    }

    /// <summary>
    /// The top of the stack (TextureFor) shows exactly the ballot that is handed out next -
    /// otherwise the sheet on the left would change its print the moment it is laid out.
    /// </summary>
    [Test]
    public void TextureFor_ShowsTheSameAsABallotWithThatPrint()
    {
        var print = new BallotPrint(new[] { 1, 0 }, false);
        Texture2D texture = BallotLayout.TextureFor(print);
        var paint = new BallotPaintSurface(print);
        Color32[] onTheStack = texture.GetPixels32();
        Color32[] onTheBallot = paint.Texture.GetPixels32();
        paint.Dispose();

        Assert.AreEqual(BallotLayout.TexWidth, texture.width);
        Assert.AreEqual(BallotLayout.TexHeight, texture.height);
        for (int i = 0; i < onTheStack.Length; i++)
        {
            Assert.AreEqual(onTheBallot[i], onTheStack[i], "pixel " + i);
        }
    }

    [Test]
    public void TextureFor_EveryPrintItsOwn_AndTheSameOneAgain()
    {
        Texture2D inOrder = BallotLayout.TextureFor(default);
        Texture2D swapped = BallotLayout.TextureFor(new BallotPrint(new[] { 1, 0 }, false));
        Texture2D copy = BallotLayout.TextureFor(new BallotPrint(new[] { 1, 0 }, true));

        Assert.AreNotSame(inOrder, swapped, "another order, another texture");
        Assert.AreNotSame(swapped, copy, "the black-and-white copy is its own print");
        Assert.AreSame(swapped, BallotLayout.TextureFor(new BallotPrint(new[] { 1, 0 }, false)), "printed once, then kept");
    }

    [Test]
    public void TextureFor_ChangedPrint_ReachesTheStackToo()
    {
        var print = new BallotPrint(new[] { 1, 0 }, false);
        Texture2D texture = BallotLayout.TextureFor(print);
        int index = Mathf.RoundToInt(0.14f * BallotLayout.TexWidth)
                    + Mathf.RoundToInt(RowV(0) * BallotLayout.TexHeight) * BallotLayout.TexWidth;
        Assert.AreEqual(Colors[1], texture.GetPixels32()[index], "the other candidate stands in the top row");

        var other = new[] { new Color32(10, 200, 30, 255), new Color32(90, 20, 150, 255) };
        BallotLayout.Configure("Ballot", "Mark one candidate only", Names, other, null);

        Assert.AreSame(texture, BallotLayout.TextureFor(print), "the same texture, printed anew");
        Assert.AreEqual(other[1], texture.GetPixels32()[index]);
    }
}
