using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Hud;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * #3649: every sign the game writes in its HUD and menu fonts is in the font - or in its
 * fallback (PoliticalShiftSymbols-Bold, the arrows, the eraser key, the star and the tick that
 * Barlow Condensed does not have). In the browser there are no system fonts to fall back on: a
 * missing sign is an empty box. Checked against the font files themselves (their character
 * maps), not Unity's glyph lookup, which in the editor falls back on the system's fonts.
 */
public class FontCoverageTests
{
    private const string HudSettingsPath = "Assets/Config/Hud/HudSettings.asset";
    private const string FallbackPath = "Assets/Game/Art/Fonts/PoliticalShiftSymbols-Bold.ttf";
    private const string FallbackFamily = "Political Shift Symbols";
    private static readonly string[] Tables = { "Hud", "Menu", "Interaction", "BallotMiniGame" };
    // The overlay of the NPC review scene writes in Barlow too (#3654).
    private static readonly string[] CodeFolders = { "Assets/MainMenu/Scripts", "Assets/Game/Scripts", "Assets/Components/Hud/Scripts", "Assets/PauseMenu/Scripts", "Assets/Components/Settings/Scripts", "Assets/Components/CharacterGenerator/Scripts/Review" };

    /// <summary>The HUD's and the menu's fonts (MenuLook takes the same from the HudSettings).</summary>
    private static IEnumerable<Font> HudFonts()
    {
        var settings = AssetDatabase.LoadAssetAtPath<HudSettings>(HudSettingsPath);
        return new[] { settings.Font, settings.BoldFont, settings.HeavyFont }.Where(font => font != null).Distinct();
    }

    /// <summary>Every sign the string tables and the UI code write, with where it comes from.</summary>
    private static Dictionary<int, string> WrittenSigns()
    {
        var signs = new Dictionary<int, string>();
        void Add(string text, string where)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                int code = char.ConvertToUtf32(text, i);
                if (char.IsSurrogatePair(text, i)) i++;
                if (code < 0x20 || code == 0x7F) continue;
                signs.TryAdd(code, where);
            }
        }

        foreach (string name in Tables)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(name);
            Assert.IsNotNull(collection, name);
            foreach (StringTable table in collection.StringTables)
            {
                foreach (StringTableEntry entry in table.Values)
                {
                    Add(entry.Value, $"{name}/{table.LocaleIdentifier.Code}/{entry.Key}");
                }
            }
        }

        // String literals of the UI code beyond ASCII ("↑" on a key cap, "★" on a pile).
        var literal = new Regex("\"((?:[^\"\\\\\\n]|\\\\.)*)\"");
        foreach (string folder in CodeFolders)
        {
            foreach (string file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                string text = Regex.Replace(File.ReadAllText(file), @"//[^\n]*", string.Empty);
                foreach (Match match in literal.Matches(text))
                {
                    string value = Regex.Replace(match.Groups[1].Value, @"\\u([0-9a-fA-F]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
                    if (value.Any(c => c > 126)) Add(new string(value.Where(c => c > 126).ToArray()), Path.GetFileName(file));
                }
            }
        }

        return signs;
    }

    [Test]
    public void EverySign_IsInTheHudFonts_OrTheirFallback()
    {
        Dictionary<int, string> signs = WrittenSigns();
        Assert.Greater(signs.Count, 80, "the tables were read");
        var problems = new List<string>();
        foreach (Font font in HudFonts())
        {
            string path = AssetDatabase.GetAssetPath(font);
            HashSet<int> covered = CharacterMap(path);
            foreach (string fallback in FallbackPaths(path))
            {
                covered.UnionWith(CharacterMap(fallback));
            }

            foreach (var (code, where) in signs)
            {
                if (!covered.Contains(code))
                {
                    problems.Add($"{Path.GetFileName(path)}: U+{code:X4} '{char.ConvertFromUtf32(code)}' ({where}) is in neither the font nor its fallback");
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void TheBarlowFonts_FallBackOnTheSymbols()
    {
        foreach (Font font in HudFonts())
        {
            string path = AssetDatabase.GetAssetPath(font);
            CollectionAssert.Contains(FallbackPaths(path), FallbackPath, path);

            // The browser looks the fallback up by its name among the fonts of the build - the
            // reference alone only puts it into the build (seen in the WebGL build, #3649).
            CollectionAssert.Contains(font.fontNames, FallbackFamily, $"{path}: the fallback's name among its font names");
        }

        HashSet<int> symbols = CharacterMap(FallbackPath);
        foreach (int code in new[] { 0x2190, 0x2191, 0x2192, 0x2193, 0x232B, 0x2605, 0x2713 })
        {
            Assert.IsTrue(symbols.Contains(code), $"U+{code:X4} in the symbols");
        }

        Assert.Less(new FileInfo(FallbackPath).Length, 16 * 1024, "only the few signs, not a whole font");
    }

    [Test]
    public void TheSymbols_AreCredited_WithTheirLicence()
    {
        Assert.IsTrue(File.Exists("Assets/Game/Art/Fonts/PoliticalShiftSymbols-OFL.txt"));
        StringAssert.Contains("SIL OPEN FONT LICENSE Version 1.1", File.ReadAllText("Assets/Game/Art/Fonts/PoliticalShiftSymbols-OFL.txt"));
        string credits = File.ReadAllText("CREDITS.md");
        StringAssert.Contains("PoliticalShiftSymbols-Bold.ttf", credits);
        StringAssert.Contains("Adwaita Sans", credits);

        var menu = LocalizationEditorSettings.GetStringTableCollection("Menu");
        foreach (StringTable table in menu.StringTables)
        {
            StringAssert.Contains("Adwaita Sans", table.GetEntry("CreditsFonts05")?.Value ?? string.Empty, table.LocaleIdentifier.Code);
        }

        StringAssert.Contains("\"CreditsFonts05\"", File.ReadAllText("Assets/MainMenu/Scripts/MenuPages.cs"), "on the credits page");
    }

    [Test]
    public void TheCharacterMap_IsReadRight()
    {
        // Barlow has the German letters and the euro, but no arrows - the reason for #3649.
        HashSet<int> barlow = CharacterMap("Assets/Game/Art/Fonts/BarlowCondensed-ExtraBold.ttf");
        foreach (char c in "AZaz09äöüßÄÖÜ€–„“")
        {
            Assert.IsTrue(barlow.Contains(c), $"'{c}'");
        }

        Assert.IsFalse(barlow.Contains(0x2191), "no arrow up in Barlow");
    }

    /// <summary>The fonts a font importer falls back on (fallbackFontReferences in its .meta).</summary>
    private static List<string> FallbackPaths(string fontPath)
    {
        string meta = File.ReadAllText(fontPath + ".meta");
        Match block = Regex.Match(meta, @"fallbackFontReferences:\s*\n((?:\s*- \{[^\n]*\}\n)*)");
        return Regex.Matches(block.Groups[1].Value, @"guid: ([0-9a-f]{32})")
            .Select(m => AssetDatabase.GUIDToAssetPath(m.Groups[1].Value))
            .Where(path => !string.IsNullOrEmpty(path))
            .ToList();
    }

    /// <summary>The code points a TrueType/OpenType font maps (its cmap: format 4 and 12).</summary>
    private static HashSet<int> CharacterMap(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        int U16(int at) => (data[at] << 8) | data[at + 1];
        long U32(int at) => ((long)data[at] << 24) | ((long)data[at + 1] << 16) | ((long)data[at + 2] << 8) | data[at + 3];

        int tables = U16(4);
        int cmap = -1;
        for (int i = 0; i < tables; i++)
        {
            int record = 12 + 16 * i;
            if (data[record] == 'c' && data[record + 1] == 'm' && data[record + 2] == 'a' && data[record + 3] == 'p')
            {
                cmap = (int)U32(record + 8);
            }
        }

        Assert.GreaterOrEqual(cmap, 0, $"{path} has a cmap");
        var codes = new HashSet<int>();
        int subtables = U16(cmap + 2);
        for (int i = 0; i < subtables; i++)
        {
            int platform = U16(cmap + 4 + 8 * i), encoding = U16(cmap + 6 + 8 * i);
            if (platform != 3 && platform != 0) continue;
            int sub = cmap + (int)U32(cmap + 8 + 8 * i);
            int format = U16(sub);
            if (format == 4)
            {
                int segments = U16(sub + 6) / 2;
                int ends = sub + 14, starts = ends + 2 * segments + 2, deltas = starts + 2 * segments, offsets = deltas + 2 * segments;
                for (int s = 0; s < segments; s++)
                {
                    int end = U16(ends + 2 * s), start = U16(starts + 2 * s), delta = U16(deltas + 2 * s), offset = U16(offsets + 2 * s);
                    for (int c = start; c <= end && c != 0xFFFF; c++)
                    {
                        int glyph = offset == 0 ? (c + delta) & 0xFFFF : U16(offsets + 2 * s + offset + 2 * (c - start));
                        if (offset != 0 && glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                        if (glyph != 0) codes.Add(c);
                    }
                }
            }
            else if (format == 12)
            {
                long groups = U32(sub + 12);
                for (int g = 0; g < groups; g++)
                {
                    int group = sub + 16 + 12 * g;
                    long start = U32(group), end = U32(group + 4), glyph = U32(group + 8);
                    for (long c = start; c <= end; c++)
                    {
                        if (glyph + (c - start) != 0) codes.Add((int)c);
                    }
                }
            }
        }

        return codes;
    }
}
