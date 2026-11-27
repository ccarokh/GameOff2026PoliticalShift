using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>All expression presets of the game in one place (#3516): one per Expression.</summary>
    [CreateAssetMenu(menuName = "Political Shift/Expression Library", fileName = "ExpressionLibrary")]
    public class ExpressionLibrary : ScriptableObject
    {
        public List<ExpressionPreset> Presets = new();

        /// <summary>The preset for <paramref name="expression"/>, null if the library has none.</summary>
        public ExpressionPreset Get(Expression expression)
        {
            foreach (ExpressionPreset preset in Presets)
            {
                if (preset != null && preset.Expression == expression)
                {
                    return preset;
                }
            }

            return null;
        }
    }
}
