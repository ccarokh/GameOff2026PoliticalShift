using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * The signs in the corridor (#3600): banner, check-in, the two campaign posters, the
 * notice board, the vending machine and the door signs. They are painted into the room
 * prefab, so without a key every one of them would stay English for a German player.
 *
 * The candidates' own names are the exception - they are names, the same in every
 * language, and they come from the GameSettings.
 */
public class RoomSignTests
{
    private const string Corridor = "Assets/Game/Prefabs/Rooms/Room_Corridor.prefab";
    private const string TableName = "Hud";

    /// <summary>Names, not words: these stay as they are in every language.</summary>
    private static readonly string[] ProperNames = { "THE DON", "TIRED JOEY" };

    [Test]
    public void EverySignInTheCorridor_HasAKeyInBothLanguages()
    {
        var room = AssetDatabase.LoadAssetAtPath<GameObject>(Corridor);
        Assert.IsNotNull(room, Corridor);

        var labels = room.GetComponent<LocalizedLabels>();
        Assert.IsNotNull(labels, "the corridor needs LocalizedLabels to say its signs in the player's language");

        var collection = LocalizationEditorSettings.GetStringTableCollection(TableName);
        Assert.IsNotNull(collection, TableName);
        var english = collection.GetTable(new UnityEngine.Localization.LocaleIdentifier("en")) as StringTable;
        var german = collection.GetTable(new UnityEngine.Localization.LocaleIdentifier("de")) as StringTable;

        var bound = new Dictionary<TMP_Text, string>();
        foreach (LocalizedLabels.Label label in labels.Labels)
        {
            Assert.IsNotNull(label.Text, "a sign of the corridor has no text");
            Assert.IsNotEmpty(label.Key, $"{label.Text.name} has no key");
            bound[label.Text] = label.Key;

            foreach (var table in new[] { english, german })
            {
                StringTableEntry entry = table.GetEntry(label.Key);
                Assert.IsNotNull(entry, $"{label.Key} is missing in {table.LocaleIdentifier.Code}");
                Assert.IsNotEmpty(entry.LocalizedValue, $"{label.Key} is empty in {table.LocaleIdentifier.Code}");
            }
        }

        // The duels (#3512) letter the two campaign posters and the shelves of the vending
        // machine themselves: the poster's name is a name, its lines and the shelf labels are
        // keys of the running duel (DuelTests checks each of them in both languages). Without
        // a duel the shelves say the machine's own lines, which must be here too.
        foreach (PoliticalShift.Duels.DuelPoster poster in room.GetComponentsInChildren<PoliticalShift.Duels.DuelPoster>(true))
        {
            Assert.IsNotNull(poster.NameText, $"{poster.name} has no name text");
            Assert.IsNotNull(poster.SloganText, $"{poster.name} has no slogan text");
            Assert.IsNotNull(poster.ClaimText, $"{poster.name} has no claim text");
            bound[poster.NameText] = "the candidate's name";
            bound[poster.SloganText] = "the duel's slogan";
            bound[poster.ClaimText] = "the duel's claim";
        }

        foreach (PoliticalShift.Cola.ColaShelfLabels shelves in room.GetComponentsInChildren<PoliticalShift.Cola.ColaShelfLabels>(true))
        {
            string[][] keys =
            {
                new[] { PoliticalShift.Cola.ColaShelfLabels.RedKey1, PoliticalShift.Cola.ColaShelfLabels.RedKey2 },
                new[] { PoliticalShift.Cola.ColaShelfLabels.BlueKey1, PoliticalShift.Cola.ColaShelfLabels.BlueKey2 },
            };
            TMP_Text[][] rows = { shelves.RedLabels, shelves.BlueLabels };
            for (int side = 0; side < 2; side++)
            {
                for (int row = 0; row < rows[side].Length; row++)
                {
                    Assert.IsNotNull(rows[side][row], "a shelf label of the vending machine has no text");
                    bound[rows[side][row]] = keys[side][row];
                    foreach (var table in new[] { english, german })
                    {
                        Assert.IsNotEmpty(table.GetEntry(keys[side][row])?.LocalizedValue, $"{keys[side][row]} is missing in {table.LocaleIdentifier.Code}");
                    }
                }
            }
        }

        foreach (TMP_Text text in room.GetComponentsInChildren<TMP_Text>(true))
        {
            if (bound.ContainsKey(text) || ProperNames.Contains(text.text))
            {
                continue;
            }

            Assert.Fail($"the sign \"{text.text}\" hangs in the corridor without a key - it would stay English");
        }
    }

    [Test]
    public void TheVendingMachine_KeepsTheAgencyInEveryLanguage()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(TableName);
        foreach (var code in new[] { "en", "de" })
        {
            var table = collection.GetTable(new UnityEngine.Localization.LocaleIdentifier(code)) as StringTable;
            StringTableEntry entry = table.GetEntry("cola_red_1");
            Assert.IsNotNull(entry, code);
            // "ICE" is the agency the joke points at, not the ice in the drink
            StringAssert.Contains("ICE", entry.LocalizedValue, $"cola_red_1 in {code}");
        }
    }

    [Test]
    public void TheSignsShrinkTheirWords_SoLongerLanguagesStillFit()
    {
        var room = AssetDatabase.LoadAssetAtPath<GameObject>(Corridor);
        var labels = room.GetComponent<LocalizedLabels>();
        foreach (LocalizedLabels.Label label in labels.Labels)
        {
            Assert.IsTrue(label.Text.enableAutoSizing, $"{label.Key} cannot shrink and would spill off its sign");
        }
    }
}
