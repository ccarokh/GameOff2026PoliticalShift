using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.GuardRoom
{
    /// <summary>
    /// Materials for the parts the egg carton and the microwave make at runtime (#3660): URP's
    /// Lit shader in one colour, one shared material per colour. GameObject.CreatePrimitive gives
    /// its parts the built-in Standard material - in the editor it draws, in the player URP draws
    /// nothing of it: the carton on the pallet was invisible in the build, its eggs could be taken.
    /// </summary>
    public static class LitPaint
    {
        /// <summary>The shader every part gets; the built-in pipeline's only if there is no URP.</summary>
        public const string ShaderName = "Universal Render Pipeline/Lit";

        private static readonly Dictionary<Color, Material> s_Materials = new();

        /// <summary>The shared material in <paramref name="color"/>.</summary>
        public static Material Of(Color color)
        {
            if (s_Materials.TryGetValue(color, out Material material) && material != null)
            {
                return material;
            }

            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            material = new Material(shader) { name = $"Lit {ColorUtility.ToHtmlStringRGB(color)}", color = color, hideFlags = HideFlags.DontSave };
            s_Materials[color] = material;
            return material;
        }

        /// <summary>Gives <paramref name="part"/> the shared material in <paramref name="color"/>.</summary>
        public static void Paint(Renderer part, Color color)
        {
            part.sharedMaterial = Of(color);
        }
    }
}
