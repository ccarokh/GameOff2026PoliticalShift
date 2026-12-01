using System.IO;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Menus;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/**
 * What the credits page of the main menu says (#3615): the music word for word as its licence
 * asks (#3599), everyone CREDITS.md names from outside the team, the team as a placeholder and
 * the team's own work reserved for this project - in English and in German.
 */
public class CreditsTests
{
    private static readonly string[] s_Languages = { "en", "de" };

    /// <summary>Every "Credits…" text of the "Menu" table in one language, one after the other.</summary>
    private static string Credits(string code)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(MenuText.Table);
        Assert.That(collection, Is.Not.Null);
        var table = (StringTable)collection.GetTable(new LocaleIdentifier(code));
        Assert.That(table, Is.Not.Null, code);
        return string.Join("\n", collection.SharedData.Entries
            .Where(e => e.Key.StartsWith("Credits"))
            .Select(e => table.GetEntry(e.Id)?.Value ?? string.Empty));
    }

    private static string Text(string code, string key)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(MenuText.Table);
        var table = (StringTable)collection.GetTable(new LocaleIdentifier(code));
        return table.GetEntry(key)?.Value;
    }

    [Test]
    public void TheMusic_IsNamed_WordForWord_AsInCredits()
    {
        string file = File.ReadAllText(Path.Combine(Application.dataPath, "..", "CREDITS.md"));
        string[] lines =
        {
            "\"Local Forecast - Elevator\" Kevin MacLeod (incompetech.com)",
            "Licensed under Creative Commons: By Attribution 4.0",
            "https://creativecommons.org/licenses/by/4.0/",
        };

        foreach (string line in lines)
        {
            StringAssert.Contains(line, file, "CREDITS.md");
            foreach (string code in s_Languages)
            {
                StringAssert.Contains(line, Text(code, "CreditsMusic01"), code);
            }
        }
    }

    [TestCase("Kevin MacLeod")]
    [TestCase("AssetHunts!")]
    [TestCase("A.R.S|T.")]
    [TestCase("Quaternius")]
    [TestCase("mocap.cs.cmu.edu")]
    [TestCase("Ward Dewaele")]
    [TestCase("Bruce Hahne")]
    [TestCase("NSF EIA-0196217")]
    [TestCase("Barlow")]
    [TestCase("Red Hat")]
    [TestCase("Unity Companion License")]
    public void EveryoneFromOutside_IsNamed(string name)
    {
        foreach (string code in s_Languages)
        {
            StringAssert.Contains(name, Credits(code), code);
        }
    }

    [Test]
    public void TheTeam_IsNamed()
    {
        // The names replace the placeholder (#3645).
        foreach (string locale in new[] { "de", "en" })
        {
            StringAssert.Contains("Benjamin \"Arokh\" Hempel", Text(locale, "CreditsTeam01"), locale);
            StringAssert.Contains("Justin Schmidt", Text(locale, "CreditsTeam01"), locale);
        }
    }

    [Test]
    public void TheTeamsOwnWork_IsReserved_ViewingAndBuildingAllowed()
    {
        // Our own licence in short (#3645): all rights reserved; looking, learning, building and running allowed.
        StringAssert.Contains("Alle Rechte vorbehalten", Text("de", "CreditsTeam02"));
        StringAssert.Contains("sonst nichts", Text("de", "CreditsTeam02"));
        StringAssert.Contains("All rights reserved", Text("en", "CreditsTeam02"));
        StringAssert.Contains("build and run this project", Text("en", "CreditsTeam02"));
    }
}
