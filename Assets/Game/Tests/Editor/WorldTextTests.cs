using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/**
 * Sharp world texts (#3553): signs, posters, the vending machine and the monitor labels in the
 * room and world prefabs are TextMeshPro with the static WorldText SDF font (Liberation Sans,
 * real bold typeface). The few UI.Texts that code still writes to (results board, mirror counter,
 * shop screen) keep UI.Text but get a CanvasScaler that renders their glyphs finer.
 */
public class WorldTextTests
{
    private const string FontPath = "Assets/Game/Art/Fonts/WorldText SDF.asset";

    /// <summary>The condensed face the two storeroom boards are lettered in (#3600).</summary>
    private const string BoardFontPath = "Assets/Game/Art/Fonts/BoardText SDF.asset";

    /// <summary>The campaign posters' own face, Archivo Black (#3512): name, slogan and claim on the poster.</summary>
    private const string PosterFontPath = "Assets/Game/Art/Fonts/PosterText SDF.asset";

    private static readonly string[] WorldFonts = { FontPath, BoardFontPath, PosterFontPath };

    [Test]
    public void PosterFont_IsStatic_AndHasUmlautsAndPunctuation()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PosterFontPath);
        Assert.IsNotNull(font);
        Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode);
        Assert.IsTrue(font.HasCharacters("ÄÖÜäöüß·€–„“…$%’", out var missing), "missing: " + string.Join("", missing ?? new System.Collections.Generic.List<char>()));
    }

    private static readonly string[] Prefabs =
    {
        "Assets/Game/Prefabs/Rooms/Room_Corridor.prefab", "Assets/Game/Prefabs/Rooms/Room_Voting.prefab",
        "Assets/Game/Prefabs/Rooms/Room_Management.prefab", "Assets/Game/Prefabs/Rooms/Room_Counting.prefab",
        "Assets/Game/Prefabs/Rooms/Room_GuardRoom.prefab", "Assets/Game/Prefabs/Rooms/Shell.prefab",
        "Assets/Game/Prefabs/World/Exterior.prefab", "Assets/Game/Prefabs/World/Environment.prefab",
    };

    [Test]
    public void WorldFont_IsStatic_AndHasUmlautsAndPunctuation()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        Assert.IsNotNull(font);
        // Static: a dynamic font asset would write new glyphs back into the asset while playing in the editor.
        Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode);
        Assert.IsTrue(font.HasCharacters("ÄÖÜäöüß·€–„“…$%", out var missing), "missing: " + string.Join("", missing ?? new System.Collections.Generic.List<char>()));

        TMP_FontAsset bold = font.fontWeightTable[7].regularTypeface;
        Assert.IsNotNull(bold, "bold text must use the real bold typeface");
        Assert.AreEqual(AtlasPopulationMode.Static, bold.atlasPopulationMode);
        Assert.IsTrue(bold.HasCharacters("ÄÖÜäöüß·€", out _));
    }

    [Test]
    public void WorldSpaceTexts_AreTextMeshPro_OrRenderedFiner()
    {
        int tmpCount = 0;
        foreach (string path in Prefabs)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (!IsWorldSpace(tmp)) continue;
                tmpCount++;
                Assert.Contains(AssetDatabase.GetAssetPath(tmp.font), WorldFonts, $"{path}: {tmp.name}");
            }

            foreach (var text in root.GetComponentsInChildren<Text>(true))
            {
                if (!IsWorldSpace(text)) continue;
                var scaler = text.GetComponentsInParent<Canvas>(true).Last().GetComponent<CanvasScaler>();
                Assert.IsNotNull(scaler, $"{path}: {text.transform.parent.name}/{text.name} is a UI.Text on a world canvas without CanvasScaler");
                Assert.GreaterOrEqual(scaler.dynamicPixelsPerUnit, 2f, $"{path}: {text.name}");
            }
        }

        Assert.GreaterOrEqual(tmpCount, 56);
    }

    [Test]
    public void BoardFont_IsStatic_AndHasUmlautsAndPunctuation()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoardFontPath);
        Assert.IsNotNull(font, BoardFontPath);
        Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode);
        Assert.IsTrue(font.HasCharacters("ÄÖÜäöüß·—’$0123456789", out var missing),
            "missing: " + string.Join("", missing ?? new System.Collections.Generic.List<char>()));
    }

    private static bool IsWorldSpace(Graphic graphic)
    {
        Canvas canvas = graphic.GetComponentInParent<Canvas>(true);
        return canvas != null && canvas.renderMode == RenderMode.WorldSpace;
    }
}
