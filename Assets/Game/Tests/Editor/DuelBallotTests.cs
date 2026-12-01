using System.IO;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Duels;
using UnityEditor;
using UnityEngine;

/**
 * The ballots of the duels. Since #3664 the game prints no faces on them: the two candidates of
 * every duel have different names instead (the mirror duel: Tsar Vlad against Comrade Vlad).
 * The portrait printing of #3619 stays in BallotLayout and is tested here with the posters.
 */
public class DuelBallotTests
{
    private const string SettingsPath = "Assets/Config/Game/GameSettings.asset";

    [TearDown]
    public void TearDown()
    {
        BallotLayout.ResetPrint();
    }

    private static Duel DuelById(string id)
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        Duel duel = settings.Duels.FirstOrDefault(d => d.Id == id);
        Assert.IsNotNull(duel, id);
        return duel;
    }

    private static void Print(Duel duel)
    {
        BallotLayout.Configure("Ballot", "One cross only", new[] { duel.Red.Name, duel.Blue.Name },
            new Color32[] { duel.Red.PartyColor, duel.Blue.PartyColor }, null,
            new Texture[] { duel.Red.Poster, duel.Blue.Poster }, DuelCandidate.PortraitArea);
    }

    /// <summary>The portrait of a row, as printed.</summary>
    private static Color32[] Portrait(Color32[] px, int row)
    {
        int w = BallotLayout.PortraitWidthPx, h = BallotLayout.PortraitHeightPx;
        int x0 = Mathf.RoundToInt(BallotLayout.PortraitLeftU * BallotLayout.TexWidth);
        float v = BallotLayout.CircleCenterPx(row).y / BallotLayout.TexHeight;
        int y0 = Mathf.RoundToInt((v - BallotLayout.PortraitHalfV) * BallotLayout.TexHeight);
        var face = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++) face[x + y * w] = px[x0 + x + (y0 + y) * BallotLayout.TexWidth];
        }

        return face;
    }

    private static float Difference(Color32[] a, Color32[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++) sum += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
        return (float)(sum / (a.Length * 3));
    }

    private static float Spread(Color32[] px)
    {
        float mean = (float)px.Average(c => (c.r + c.g + c.b) / 3f);
        return Mathf.Sqrt((float)px.Average(c => Mathf.Pow((c.r + c.g + c.b) / 3f - mean, 2)));
    }

    [Test]
    public void EveryDuel_HasTwoDifferentNames()
    {
        // The ballot shows only the names (#3664): two equal names could not be told apart.
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        foreach (Duel duel in settings.Duels)
        {
            Assert.AreNotEqual(duel.Red.Name, duel.Blue.Name, $"{duel.Id}: both candidates are called {duel.Red.Name}");
        }

        Assert.AreEqual("Tsar Vlad", DuelById("vlad").Red.Name, "the uniform Vlad of the mirror duel");
        Assert.AreEqual("Comrade Vlad", DuelById("vlad").Blue.Name, "the bare-chested Vlad, same name as against The Don");
    }

    [Test]
    public void EveryDuel_HasAPosterForBothCandidates()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        Assert.Greater(settings.DuelCount, 0);
        foreach (Duel duel in settings.Duels)
        {
            Assert.IsNotNull(duel.Red.Poster, $"{duel.Id}: red poster - every duel gets the same portraits");
            Assert.IsNotNull(duel.Blue.Poster, $"{duel.Id}: blue poster");
        }
    }

    [Test]
    public void MirrorDuel_TwoPosters_StillPrintApart()
    {
        // The game prints no faces since #3664, but BallotLayout still can - with the mirror duel's two posters.
        Duel vlad = DuelById("vlad");
        Assert.AreNotEqual(vlad.Red.Poster, vlad.Blue.Poster);

        Print(vlad);
        Assert.IsTrue(BallotLayout.HasPortraits);
        Color32[] px = BallotLayout.GetBasePixels();
        Color32[] uniform = Portrait(px, 0), bare = Portrait(px, 1);
        Assert.Greater(Spread(uniform), 20f, "a face, not a flat field");
        Assert.Greater(Spread(bare), 20f, "a face, not a flat field");
        Assert.Greater(Difference(uniform, bare), 12f, "uniform and bare chest look different on the ballot");

        // Even the black-and-white copy keeps them apart.
        Color32[] copy = BallotLayout.Render(null, true);
        Assert.Greater(Difference(Portrait(copy, 0), Portrait(copy, 1)), 8f);
    }

    [Test]
    public void PortraitArea_IsInsideThePoster()
    {
        Rect area = DuelCandidate.PortraitArea;
        Assert.GreaterOrEqual(area.xMin, 0f);
        Assert.LessOrEqual(area.xMax, 1f);
        Assert.GreaterOrEqual(area.yMin, 0f);
        Assert.LessOrEqual(area.yMax, 1f);

        // Head and shoulders in the shape of the ballot's portrait: no squashed faces.
        float posterAspect = 5f / 7f;
        float cropAspect = area.width / area.height * posterAspect;
        float boxAspect = BallotLayout.PortraitWidthPx / (float)BallotLayout.PortraitHeightPx;
        Assert.AreEqual(boxAspect, cropAspect, 0.05f);
    }

    [Test]
    public void ElectionHud_PrintsNoFaces()
    {
        // #3664: the ballots of the game carry names only, no portraits of the posters.
        string hud = File.ReadAllText("Assets/Game/Scripts/Hud/ElectionHud.cs");
        StringAssert.DoesNotContain("DuelCandidate.PortraitArea", hud);
        StringAssert.DoesNotContain("?.Poster", hud);
    }

    /// <summary>Renders of the ballots for the hand-over: only with DUEL_BALLOT_RENDERS set to a folder.</summary>
    [Test]
    public void Renders_ForTheHandOver()
    {
        string folder = System.Environment.GetEnvironmentVariable("DUEL_BALLOT_RENDERS");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Pass("no renders asked for");
        }

        Directory.CreateDirectory(folder);
        var hud = AssetDatabase.LoadAssetAtPath<PoliticalShift.Hud.HudSettings>("Assets/Config/Hud/HudSettings.asset");
        Font font = hud != null ? hud.HeavyFont : null;
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        foreach (Duel duel in settings.Duels)
        {
            BallotLayout.Configure("Stimmzettel", "Nur ein Kreuz", new[] { duel.Red.Name, duel.Blue.Name },
                new Color32[] { duel.Red.PartyColor, duel.Blue.PartyColor }, font,
                new Texture[] { duel.Red.Poster, duel.Blue.Poster }, DuelCandidate.PortraitArea);
            Save(BallotLayout.GetBasePixels(), Path.Combine(folder, $"ballot_{duel.Id}.png"));
            if (duel.Id == "vlad")
            {
                Save(BallotLayout.Render(new[] { 1, 0 }, true, true), Path.Combine(folder, "ballot_vlad_shuffled_grey_misprint.png"));
            }
        }

        BallotLayout.Configure("Ballot", "One cross only", null, null, font);
        Save(BallotLayout.GetBasePixels(), Path.Combine(folder, "ballot_no_duel.png"));
    }

    private static void Save(Color32[] px, string path)
    {
        var texture = new Texture2D(BallotLayout.TexWidth, BallotLayout.TexHeight, TextureFormat.RGBA32, false);
        texture.SetPixels32(px);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }
}
