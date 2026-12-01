using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Menus;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/**
 * The credits page (#3645): everything CREDITS.md lists that we did not make ourselves is on it,
 * the team and our own licence, and at the end the licence texts the fonts (SIL OFL 1.1, with the
 * copyright lines of every font, the fallback font Political Shift Symbols too (#3653)) and the
 * soundfont of some sounds (MIT) ask to go along - complete, since the text files next to the fonts
 * are not in the build.
 */
public class CreditsPageTests
{
    private static string PageText(string locale)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(MenuText.Table);
        var table = (StringTable)collection.GetTable(new LocaleIdentifier(locale));
        var sections = (System.Array)typeof(MenuCreditsPage).GetField("s_Sections", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        var keys = new List<string> { "CreditsIntro" };
        foreach (object section in sections)
        {
            var fields = section.GetType().GetFields();
            keys.Add((string)fields[0].GetValue(section));
            keys.AddRange((string[])fields[1].GetValue(section));
        }

        return string.Join("\n", keys.Select(k =>
        {
            string value = table.GetEntry(k)?.Value;
            Assert.That(value, Is.Not.Null.And.Not.Empty, $"{locale}: {k}");
            return value;
        }));
    }

    private static string Flat(string text) => Regex.Replace(text.Replace("\r", ""), @"[\s\-]+", " ").Trim();

    [Test]
    public void EveryLine_HasEnglishAndGerman()
    {
        PageText("en");
        PageText("de");
    }

    [Test]
    public void EverythingCreditsMdLists_IsOnThePage()
    {
        // The repository keeps LF, a Windows checkout (core.autocrlf) gives CRLF - the patterns below match \n.
        string credits = File.ReadAllText("CREDITS.md").Replace("\r\n", "\n");
        string[] sections = { "3D models", "Animations", "Fonts", "Music" };
        var names = new List<string>();
        foreach (string section in sections)
        {
            Match block = Regex.Match(credits, $@"## {Regex.Escape(section)}\n(.*?)(\n## |\z)", RegexOptions.Singleline);
            foreach (Match row in Regex.Matches(block.Groups[1].Value, @"^\| ([^|]+?) \|", RegexOptions.Multiline))
            {
                string name = row.Groups[1].Value;
                if (name is "Asset" or "Font" or "Track" || name.StartsWith("-"))
                    continue;
                names.Add(Regex.Split(name, @" \(| –")[0].Trim());
            }
        }

        Assert.GreaterOrEqual(names.Count, 9, "models, animations, fonts and the music of CREDITS.md");
        foreach (string locale in new[] { "en", "de" })
        {
            string page = PageText(locale);
            foreach (string name in names)
                StringAssert.Contains(name.Split(' ')[0], page, $"{locale}: {name}");
            StringAssert.Contains("FluidR3_GM", page, $"{locale}: the soundfont of some sounds");
            StringAssert.Contains("Unity Companion License", page, locale);
            StringAssert.Contains("Benjamin \"Arokh\" Hempel", page, $"{locale}: the team");
            StringAssert.Contains("Justin Schmidt", page, $"{locale}: the team");
            StringAssert.Contains("https://ccarokh.itch.io/political-shift", page, locale);
            StringAssert.Contains("All rights reserved", page.Replace("Alle Rechte vorbehalten", "All rights reserved"), $"{locale}: our own licence");
            StringAssert.DoesNotContain("names to come", page, locale);
        }
    }

    [Test]
    public void TheOpenFontLicense_IsComplete_WithTheCopyrightOfEveryFont()
    {
        const string fonts = "Assets/Game/Art/Fonts/";
        foreach (string locale in new[] { "en", "de" })
        {
            string page = Flat(PageText(locale));
            foreach (string file in new[] { "OFL.txt", "LiberationSans-OFL.txt", "ArchivoBlack-OFL.txt", "PoliticalShiftSymbols-OFL.txt" })
            {
                string text = File.ReadAllText(fonts + file);
                StringAssert.Contains(Flat(text.Substring(0, text.IndexOf("This Font Software"))), page, $"{locale}: the copyright of {file}");
                StringAssert.Contains("SIL Open Font License", text, file);

                // The licence itself, once: the copy of Liberation Sans has two characters garbled on its way, the others are word for word.
                if (file != "LiberationSans-OFL.txt")
                {
                    int start = text.IndexOf("SIL OPEN FONT LICENSE Version 1.1");
                    StringAssert.Contains(Flat(text.Substring(start)), page, $"{locale}: the licence text of {file}");
                }
            }
        }
    }

    [Test]
    public void TheAiNote_StandsWithOurRights()
    {
        // The textures and models made with AI tools are named where we claim our rights, as in CREDITS.md (#3655).
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(MenuText.Table);
        string Rights(string locale) => ((StringTable)collection.GetTable(new LocaleIdentifier(locale))).GetEntry("CreditsTeam02")?.Value ?? string.Empty;
        StringAssert.Contains("made with AI tools", Rights("en"));
        StringAssert.Contains("mit KI-Werkzeugen erstellt", Rights("de"));
        StringAssert.Contains("All rights reserved", Rights("en"), "the note goes with the rights, it doesn't replace them");

        string credits = File.ReadAllText("CREDITS.md");
        StringAssert.Contains("## AI-generated content", credits);
        StringAssert.Contains("made with AI tools", credits);

        // Code and tools written with AI assistance are named too (#3600).
        StringAssert.Contains("with the help of AI assistants", Rights("en"));
        StringAssert.Contains("mit Hilfe von KI-Assistenten", Rights("de"));
        StringAssert.Contains("with the help of AI assistants", credits);
    }

    [Test]
    public void TheMitNotice_OfTheSoundfont_IsComplete()
    {
        string notice = File.ReadAllText("Assets/Game/Audio/SFX/FluidR3_GM-MIT.txt");
        StringAssert.StartsWith("Copyright", notice);
        StringAssert.Contains("Frank Wen", notice);
        foreach (string locale in new[] { "en", "de" })
            StringAssert.Contains(Flat(notice), Flat(PageText(locale)), locale);
    }
}
