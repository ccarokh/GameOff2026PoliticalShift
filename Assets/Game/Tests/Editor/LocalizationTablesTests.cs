using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

/// <summary>
/// Every string table of the game is whole (#3567): each key of its shared data has a text in
/// German and in English, each text of a table belongs to a key, and no entry of a shared data
/// file has slipped out of its list behind m_KeyGenerator - Unity can't parse such a file, and
/// the keys in it are lost to the game.
/// </summary>
public class LocalizationTablesTests
{
    private const string Folder = "Assets/Localization/Tables";
    private static readonly string[] Locales = { "de", "en" };

    [Test]
    public void EveryKey_HasATextInGermanAndEnglish_EveryTextAKey()
    {
        var problems = new List<string>();
        int keys = 0;
        foreach (StringTableCollection collection in LocalizationEditorSettings.GetStringTableCollections())
        {
            SharedTableData shared = collection.SharedData;
            Assert.IsNotNull(shared, collection.TableCollectionName);
            foreach (string code in Locales)
            {
                StringTable table = collection.StringTables.FirstOrDefault(t => t.LocaleIdentifier.Code == code);
                if (table == null)
                {
                    problems.Add($"{collection.TableCollectionName}: no {code} table");
                    continue;
                }

                foreach (SharedTableData.SharedTableEntry entry in shared.Entries)
                {
                    StringTableEntry text = table.GetEntry(entry.Id);
                    if (text == null || string.IsNullOrWhiteSpace(text.Value))
                    {
                        problems.Add($"{collection.TableCollectionName}/{code}: \"{entry.Key}\" has no text");
                    }
                }

                foreach (StringTableEntry text in table.Values)
                {
                    if (!shared.Contains(text.KeyId))
                    {
                        problems.Add($"{collection.TableCollectionName}/{code}: a text (id {text.KeyId}) without a key in the shared data");
                    }
                }
            }

            keys += shared.Entries.Count;
        }

        Assert.Greater(keys, 0, "the tables were found");
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void TheSharedDataFiles_HaveAllTheirEntriesInTheList()
    {
        string[] files = Directory.GetFiles(Folder, "* Shared Data.asset");
        Assert.Greater(files.Length, 0);
        foreach (string file in files)
        {
            string[] lines = File.ReadAllLines(file);
            int generator = System.Array.IndexOf(lines, "  m_KeyGenerator:");
            Assert.GreaterOrEqual(generator, 0, file);

            // The generator's own line, then the next field - never another list entry.
            Assert.IsFalse(lines.Skip(generator + 2).TakeWhile(l => !l.StartsWith("  references:")).Any(l => l.StartsWith("  - ")),
                $"{file}: entries behind m_KeyGenerator, outside m_Entries - Unity can't parse that");
        }
    }

    [TestCase("Menu", "ShopTabDistractions")]
    [TestCase("Menu", "ShopItemEggsName")]
    [TestCase("Menu", "ShopItemEggsDescription")]
    [TestCase("Hud", "microwave_put")]
    [TestCase("Hud", "microwave_busy")]
    [TestCase("Hud", "microwave_not_now")]
    [TestCase("Hud", "microwave_get_egg")]
    [TestCase("Hud", "egg_take")]
    [TestCase("Hud", "egg_pocket_full")]
    [TestCase("Hud", "paper_egg")]
    [TestCase("Hud", "msg_eggs_delivered")]
    public void TheKeysOfTheEggs_AreThere(string collectionName, string key)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(collectionName);
        Assert.IsNotNull(collection, collectionName);
        Assert.IsTrue(collection.SharedData.Contains(key), $"{collectionName}: {key}");
        foreach (string code in Locales)
        {
            StringTable table = collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
            Assert.IsFalse(string.IsNullOrWhiteSpace(table.GetEntry(key)?.Value), $"{collectionName}/{code}: {key}");
        }
    }
}
