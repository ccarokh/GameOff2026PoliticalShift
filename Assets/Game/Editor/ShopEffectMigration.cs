using System.Collections.Generic;
using System.Reflection;
using System.Text;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * Moves the shop items from the effect number of the old enum to the effect assets (#3560):
 * makes the missing ShopEffectDefinition asset of every ShopEffect id (Assets/Config/Shop/Effects)
 * and gives every ShopItem without a definition the one its old number stood for.
 *
 * Safe to run again: an item that already points to the right effect is left alone. An item
 * whose definition says something else than its old number, or whose number the table does not
 * know, is only reported - nothing is overwritten. The old number stays in the item (m_Effect,
 * hidden), so the tests can compare before and after.
 *
 * Batchmode: -executeMethod ShopEffectMigration.MigrateBatch (exit code 1 on a problem).
 */
public static class ShopEffectMigration
{
    public const string EffectsFolder = "Assets/Config/Shop/Effects";

    private const string MenuPath = "Tools/Political Shift/Migrate Shop Effects (#3560)";

    /// <summary>
    /// The old enum, index = its number: what the item assets stored. null = None. Never
    /// change an entry - an item that was not migrated yet still carries its number.
    /// </summary>
    private static readonly string[] s_LegacyIds =
    {
        null,                           // 0 None
        ShopEffect.MoveSpeed,           // 1
        ShopEffect.CostumeCount,        // 2
        ShopEffect.VotingStamp,         // 3
        ShopEffect.AutoFold,            // 4
        ShopEffect.BoothTime,           // 5
        ShopEffect.Pockets,             // 6 (PreparedBallots until #3631)
        ShopEffect.Bat,                 // 7
        ShopEffect.BallotStack,         // 8
        ShopEffect.StreakMax,           // 9
        ShopEffect.GuardBreaks,         // 10
        ShopEffect.AutoSort,            // 11
        ShopEffect.Eraser,              // 12
        ShopEffect.Printer,             // 13 (SwapSheets until #3631)
        ShopEffect.BoughtHelperLevel,   // 14
        ShopEffect.Rebooking,           // 15
        ShopEffect.WaterGun,            // 16
        ShopEffect.DartBlaster,         // 17
        ShopEffect.Accomplices,         // 18
        ShopEffect.AccompliceCostumes,  // 19
        ShopEffect.Eggs,                // 20
    };

    /// <summary>The highest number the old enum had.</summary>
    public static int HighestLegacyNumber => s_LegacyIds.Length - 1;

    /// <summary>The id the old number stood for; null for None or a number the enum never had.</summary>
    public static string IdOfLegacyNumber(int number)
    {
        return number >= 0 && number < s_LegacyIds.Length ? s_LegacyIds[number] : null;
    }

    /// <summary>Every id of ShopEffect (its public constants).</summary>
    public static List<string> AllIds()
    {
        var ids = new List<string>();
        foreach (FieldInfo field in typeof(ShopEffect).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.IsLiteral && field.FieldType == typeof(string))
            {
                ids.Add((string)field.GetRawConstantValue());
            }
        }

        return ids;
    }

    [MenuItem(MenuPath)]
    public static void Migrate()
    {
        var log = new StringBuilder();
        int problems = Run(log);
        string text = $"{nameof(ShopEffectMigration)}: {problems} problem(s).\n{log}";
        if (problems > 0)
        {
            Debug.LogWarning(text);
        }
        else
        {
            Debug.Log(text);
        }
    }

    public static void MigrateBatch()
    {
        var log = new StringBuilder();
        int problems = Run(log);
        Debug.Log($"{nameof(ShopEffectMigration)}: {problems} problem(s).\n{log}");
        EditorApplication.Exit(problems > 0 ? 1 : 0);
    }

    /// <summary>Makes the missing effect assets and migrates the items. Returns the number of problems; log says what happened.</summary>
    public static int Run(StringBuilder log)
    {
        int problems = 0;
        Dictionary<string, ShopEffectDefinition> definitions = EnsureDefinitions(log, ref problems);

        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShopItem)))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var item = AssetDatabase.LoadAssetAtPath<ShopItem>(path);
            if (item == null)
            {
                continue;
            }

            var serialized = new SerializedObject(item);
            int number = serialized.FindProperty("m_Effect").intValue;
            SerializedProperty definition = serialized.FindProperty("m_EffectDefinition");
            if (number < 0)
            {
                continue;
            }

            string id = IdOfLegacyNumber(number);
            if (id == null)
            {
                if (number != 0)
                {
                    problems++;
                    log.AppendLine($"  ? {path}: old number {number} is not in the table - set its effect by hand.");
                }

                continue;
            }

            ShopEffectDefinition wanted = definitions.TryGetValue(id, out ShopEffectDefinition found) ? found : null;
            if (wanted == null || definition.objectReferenceValue == wanted)
            {
                continue;
            }

            if (definition.objectReferenceValue != null)
            {
                problems++;
                log.AppendLine($"  ! {path}: old number {number} = {id}, but it points to {definition.objectReferenceValue.name} - left as it is.");
                continue;
            }

            definition.objectReferenceValue = wanted;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            log.AppendLine($"  {path}: {number} -> {id}");
        }

        AssetDatabase.SaveAssets();
        return problems;
    }

    private static Dictionary<string, ShopEffectDefinition> EnsureDefinitions(StringBuilder log, ref int problems)
    {
        var definitions = new Dictionary<string, ShopEffectDefinition>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShopEffectDefinition)))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var definition = AssetDatabase.LoadAssetAtPath<ShopEffectDefinition>(path);
            if (definition == null)
            {
                continue;
            }

            if (definitions.ContainsKey(definition.Id))
            {
                problems++;
                log.AppendLine($"  ! {path}: a second asset for {definition.Id}.");
                continue;
            }

            definitions.Add(definition.Id, definition);
        }

        foreach (string id in AllIds())
        {
            if (definitions.ContainsKey(id))
            {
                continue;
            }

            if (!AssetDatabase.IsValidFolder(EffectsFolder))
            {
                AssetDatabase.CreateFolder("Assets/Config/Shop", "Effects");
            }

            var definition = ScriptableObject.CreateInstance<ShopEffectDefinition>();
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("m_Id").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{EffectsFolder}/{id}.asset";
            AssetDatabase.CreateAsset(definition, path);
            definitions.Add(id, definition);
            log.AppendLine($"  + {path}");
        }

        return definitions;
    }
}
