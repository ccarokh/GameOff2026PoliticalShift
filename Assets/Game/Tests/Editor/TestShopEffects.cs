using System.Collections.Generic;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * Effect definitions for items the tests make on the fly (#3560): one per id, made once and
 * kept for the whole run - nothing on the disk.
 */
internal static class TestShopEffects
{
    private static readonly Dictionary<string, ShopEffectDefinition> s_Made = new();

    /// <summary>The definition with id effect, or null for null.</summary>
    public static ShopEffectDefinition Of(string effect)
    {
        if (effect == null)
        {
            return null;
        }

        if (s_Made.TryGetValue(effect, out ShopEffectDefinition made) && made != null)
        {
            return made;
        }

        made = ScriptableObject.CreateInstance<ShopEffectDefinition>();
        made.name = effect;
        made.hideFlags = HideFlags.HideAndDontSave;
        var serialized = new SerializedObject(made);
        serialized.FindProperty("m_Id").stringValue = effect;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        s_Made[effect] = made;
        return made;
    }
}
