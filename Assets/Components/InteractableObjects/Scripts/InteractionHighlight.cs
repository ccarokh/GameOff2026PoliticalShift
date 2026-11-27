using System.Collections.Generic;
using UnityEngine;

namespace Interaction
{
    /**
     * Brightens the interactable the player is looking at, so it stands out from
     * the rest of the room. Owned and driven by the PlayerInteractor: one object at
     * a time, switched with Apply(interactable, on).
     *
     * Works through MaterialPropertyBlocks on the object's renderers (_BaseColor =
     * the material's color x Brightness, alpha unchanged) - no outline, no renderer
     * feature, no extra shader, so it runs everywhere incl. WebGL.
     *
     * Renderers: the interactable's Highlight Renderers, or - if that list is empty -
     * every active renderer of the object and its children. Either way skipped are
     * renderers that already have a property block (someone else drives them, e.g.
     * the ballot mini game) and materials without _BaseColor.
     * Switching off only removes blocks this class set itself and that still hold its
     * color; a renderer someone else took over in the meantime is left alone.
     */
    public sealed class InteractionHighlight
    {
        public const float DefaultBrightness = 1.35f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly List<Renderer> s_FoundRenderers = new();

        private readonly List<Entry> m_Entries = new();

        // Created on first use: Unity doesn't allow it while a MonoBehaviour is being
        // constructed, and the PlayerInteractor creates this class in a field initializer.
        private MaterialPropertyBlock m_Block;

        /// <summary>Factor on the material color while highlighted; 1 = no change.</summary>
        public float Brightness { get; set; } = DefaultBrightness;

        /// <summary>The currently highlighted interactable, null if none.</summary>
        public Interactable Target { get; private set; }

        #region Public Methods

        /// <summary>The material color with its RGB scaled by factor; alpha stays as it is.</summary>
        public static Color Brighten(Color baseColor, float factor)
        {
            return new Color(baseColor.r * factor, baseColor.g * factor, baseColor.b * factor, baseColor.a);
        }

        /// <summary>
        /// Highlights the interactable (on = true; a previously highlighted one is
        /// switched off first) or removes its highlight (on = false; does nothing if it
        /// isn't the highlighted one).
        /// </summary>
        public void Apply(Interactable interactable, bool on)
        {
            if (interactable == null)
            {
                return;
            }

            if (!on)
            {
                if (interactable == Target)
                {
                    Clear();
                }
                return;
            }

            if (interactable == Target)
            {
                return;
            }

            Clear();
            Target = interactable;

            Renderer[] assigned = interactable.HighlightRenderers;
            if (assigned != null && assigned.Length > 0)
            {
                foreach (Renderer target in assigned)
                {
                    Highlight(target);
                }
                return;
            }

            interactable.GetComponentsInChildren(s_FoundRenderers);
            foreach (Renderer target in s_FoundRenderers)
            {
                Highlight(target);
            }
            s_FoundRenderers.Clear();
        }

        /// <summary>Removes the highlight from whatever is highlighted.</summary>
        public void Clear()
        {
            m_Block ??= new MaterialPropertyBlock();

            foreach (Entry entry in m_Entries)
            {
                // Destroyed in the meantime.
                if (entry.Renderer == null)
                {
                    continue;
                }

                if (entry.MaterialIndex < 0)
                {
                    entry.Renderer.GetPropertyBlock(m_Block);
                    if (m_Block.GetColor(BaseColorId) == entry.Color)
                    {
                        entry.Renderer.SetPropertyBlock(null);
                    }
                }
                else
                {
                    entry.Renderer.GetPropertyBlock(m_Block, entry.MaterialIndex);
                    if (m_Block.GetColor(BaseColorId) == entry.Color)
                    {
                        entry.Renderer.SetPropertyBlock(null, entry.MaterialIndex);
                    }
                }
            }

            m_Entries.Clear();
            m_Block.Clear();
            Target = null;
        }

        #endregion

        #region Private Methods

        private void Highlight(Renderer target)
        {
            if (target == null || target.HasPropertyBlock())
            {
                return;
            }

            Material[] materials = target.sharedMaterials;

            // One material: a block for the whole renderer. Several: one per material,
            // each with its own color.
            if (materials.Length == 1)
            {
                SetBlock(target, materials[0], -1);
                return;
            }

            for (int i = 0; i < materials.Length; i++)
            {
                SetBlock(target, materials[i], i);
            }
        }

        private void SetBlock(Renderer target, Material material, int materialIndex)
        {
            if (material == null || !material.HasProperty(BaseColorId))
            {
                return;
            }

            Color color = Brighten(material.GetColor(BaseColorId), Brightness);

            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            m_Block.SetColor(BaseColorId, color);
            if (materialIndex < 0)
            {
                target.SetPropertyBlock(m_Block);
            }
            else
            {
                target.SetPropertyBlock(m_Block, materialIndex);
            }

            m_Entries.Add(new Entry(target, materialIndex, color));
        }

        private readonly struct Entry
        {
            public readonly Renderer Renderer;

            /// <summary>-1 = the block of the whole renderer.</summary>
            public readonly int MaterialIndex;

            /// <summary>The color this class set - to tell whether the block is still its own.</summary>
            public readonly Color Color;

            public Entry(Renderer renderer, int materialIndex, Color color)
            {
                Renderer = renderer;
                MaterialIndex = materialIndex;
                Color = color;
            }
        }

        #endregion
    }
}
