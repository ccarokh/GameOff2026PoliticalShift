using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Duels;
using PoliticalShift.EndScreen;
using PoliticalShift.Hud;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

/**
 * #3618: every duel comments on the result on the end screen - one line for the red candidate
 * winning, one for the blue one, one for a tie, in English and German - seen from the duel,
 * whichever side the player rigged it for. The longest lines fit the line's width.
 */
public class DuelEndLineTests
{
    private const string SettingsPath = "Assets/Config/Game/GameSettings.asset";
    private const string HudSettingsPath = "Assets/Config/Hud/HudSettings.asset";
    private static readonly string[] Locales = { "en", "de" };

    private readonly List<Object> m_Owned = new();

    [TearDown]
    public void TearDown()
    {
        foreach (Object owned in m_Owned)
        {
            Object.DestroyImmediate(owned);
        }

        m_Owned.Clear();
    }

    private static IReadOnlyList<Duel> Duels => AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath).Duels;

    private static StringTable Table(string code)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        return collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
    }

    private static IEnumerable<(string Where, string Line)> EndLines()
    {
        foreach (string code in Locales)
        {
            StringTable table = Table(code);
            foreach (Duel duel in Duels)
            {
                foreach (Party? winner in new Party?[] { Party.Red, Party.Blue, null })
                {
                    string key = duel.EndKey(winner);
                    yield return ($"{code} {duel.Id} {(winner?.ToString() ?? "tie")} ({key})", table.GetEntry(key)?.Value);
                }
            }
        }
    }

    [Test]
    public void EveryDuel_HasALineForEachOutcome_InBothLanguages()
    {
        Assert.AreEqual(8, Duels.Count);
        var problems = new List<string>();
        foreach (Duel duel in Duels)
        {
            string[] keys = { duel.EndRedWinsKey, duel.EndBlueWinsKey, duel.EndTieKey };
            if (keys.Any(string.IsNullOrEmpty) || keys.Distinct().Count() != 3)
            {
                problems.Add($"{duel.Id}: three different keys, got {string.Join(", ", keys)}");
            }
        }

        foreach (var (where, line) in EndLines())
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                problems.Add($"{where}: no text");
            }
        }

        // German is German: no line the same as its English one.
        foreach (Duel duel in Duels)
        {
            foreach (string key in new[] { duel.EndRedWinsKey, duel.EndBlueWinsKey, duel.EndTieKey })
            {
                if (Table("en").GetEntry(key)?.Value == Table("de").GetEntry(key)?.Value)
                {
                    problems.Add($"{key}: not translated");
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void TheLines_NameTheirDuelsCandidates_NeverTheWrongOnes()
    {
        var problems = new List<string>();
        string[] everyone = Duels.SelectMany(d => new[] { d.Red.Name, d.Blue.Name }).Distinct().ToArray();
        foreach (string code in Locales)
        {
            StringTable table = Table(code);
            foreach (Duel duel in Duels)
            {
                foreach (string key in new[] { duel.EndRedWinsKey, duel.EndBlueWinsKey, duel.EndTieKey })
                {
                    string line = table.GetEntry(key)?.Value ?? string.Empty;
                    foreach (string name in everyone.Where(n => n != duel.Red.Name && n != duel.Blue.Name))
                    {
                        if (line.Contains(name))
                        {
                            problems.Add($"{code} {key}: names {name}, who is not in {duel.Id}");
                        }
                    }
                }

                // The winner's line names the winner.
                StringAssert.Contains(duel.Red.Name, table.GetEntry(duel.EndRedWinsKey).Value, $"{code} {duel.Id}");
                StringAssert.Contains(duel.Blue.Name, table.GetEntry(duel.EndBlueWinsKey).Value, $"{code} {duel.Id}");
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void EveryLine_FitsTheEndScreen_InOneLine()
    {
        var hud = AssetDatabase.LoadAssetAtPath<HudSettings>(HudSettingsPath);
        var host = new GameObject("Measure (#3618 test)", typeof(RectTransform));
        m_Owned.Add(host);
        host.AddComponent<Canvas>();
        var text = new GameObject("Line", typeof(RectTransform)).AddComponent<Text>();
        text.transform.SetParent(host.transform, false);
        text.font = hud.BoldFont;
        text.fontSize = ElectionEndScreen.DuelLineSize;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        var problems = new List<string>();
        float longest = 0f;
        foreach (var (where, line) in EndLines())
        {
            text.text = line;
            float width = text.preferredWidth;
            longest = Mathf.Max(longest, width);
            if (width > ElectionEndScreen.DuelLineWidth)
            {
                problems.Add($"{where}: \"{line}\" is {width:0} wide, the line has {ElectionEndScreen.DuelLineWidth:0}");
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
        Assert.Greater(longest, 300f, "measured with the real font");
    }

    [Test]
    public void TheWinner_IsSeenFromTheDuel_NotFromThePlayer()
    {
        // The player rigged it for blue and won: blue's candidate won.
        Assert.AreEqual(Party.Blue, ElectionEndScreen.WinnerOf(new ElectionResult(Party.Blue, 10, 4, 0)));
        // The player rigged it for blue and lost: red's candidate won.
        Assert.AreEqual(Party.Red, ElectionEndScreen.WinnerOf(new ElectionResult(Party.Blue, 4, 10, 0)));
        Assert.AreEqual(Party.Red, ElectionEndScreen.WinnerOf(new ElectionResult(Party.Red, 10, 4, 0)));
        Assert.IsNull(ElectionEndScreen.WinnerOf(new ElectionResult(Party.Red, 7, 7, 0)), "a tie");
        // Arrested: the opponent wins, whatever the count says.
        Assert.AreEqual(Party.Blue, ElectionEndScreen.WinnerOf(new ElectionResult(Party.Red, 10, 4, 0, true)));

        var duel = new Duel { EndRedWinsKey = "red", EndBlueWinsKey = "blue", EndTieKey = "tie" };
        Assert.AreEqual("red", duel.EndKey(Party.Red));
        Assert.AreEqual("blue", duel.EndKey(Party.Blue));
        Assert.AreEqual("tie", duel.EndKey(null));
        Assert.AreEqual(string.Empty, new Duel().EndKey(Party.Red), "a duel without lines has none");
    }

    [Test]
    public void TheEndScreen_MakesRoomOnlyForADuel()
    {
        string screen = System.IO.File.ReadAllText("Assets/Game/Scripts/EndScreen/ElectionEndScreen.cs");
        StringAssert.Contains("m_DuelRoom = string.IsNullOrEmpty(m_DuelKey) ? 0f : DuelLineRoom;", screen);
        StringAssert.Contains("-366f - m_DuelRoom", screen);
        StringAssert.Contains("-556f - m_DuelRoom", screen);
        Assert.Greater(ElectionEndScreen.DuelLineRoom, ElectionEndScreen.DuelLineSize, "the line has its room");
    }
}
