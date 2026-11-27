using System;
using UnityEngine;

namespace PoliticalShift.Duels
{
    /**
     * Decoration in a party's colour (#3512): the buttons of the check-in desk, the header and
     * keys of the vending machine, the papers on the counting tables, the costumes and the cap
     * in the office, the yard signs at the entrance. They were built red and blue; while a
     * duel runs they take the colour of the candidate standing on that place
     * (GameManager.PartyColorOf) - Olaf against Fritz is red against black.
     *
     * The colour goes on through a property block per material slot, so the material assets
     * stay as they are. Without a duel nothing changes: the scene keeps the red and blue it
     * was built with.
     */
    public class PartyTint : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>One material slot of a renderer that shows a party's colour.</summary>
        [Serializable]
        public struct Slot
        {
            public Renderer Renderer;

            [Tooltip("The material slot of the renderer that is in the party's colour.")]
            public int Material;

            public Party Party;

            [Tooltip("Brightness against the party colour: 1 = the party colour itself, 0.72 = the darker trays.")]
            public float Shade;
        }

        [SerializeField]
        private Slot[] m_Slots = Array.Empty<Slot>();

        private MaterialPropertyBlock m_Block;

        public Slot[] Slots => m_Slots;

        private void Start()
        {
            Apply();
        }

        /// <summary>Puts the running duel's party colours on every slot; without a duel nothing happens.</summary>
        public void Apply()
        {
            if (GameManager.CandidateOf(Party.Red) == null)
            {
                return;
            }

            m_Block ??= new MaterialPropertyBlock();
            foreach (Slot slot in m_Slots)
            {
                if (slot.Renderer == null)
                {
                    continue;
                }

                Color colour = Shaded(GameManager.PartyColorOf(slot.Party), slot.Shade);
                int index = Mathf.Clamp(slot.Material, 0, Mathf.Max(0, slot.Renderer.sharedMaterials.Length - 1));
                slot.Renderer.GetPropertyBlock(m_Block, index);
                m_Block.SetColor(BaseColorId, colour);
                m_Block.SetColor(ColorId, colour);
                slot.Renderer.SetPropertyBlock(m_Block, index);
            }
        }

        /// <summary><paramref name="colour"/> darkened (or lightened) by <paramref name="shade"/>; 0 or less counts as 1.</summary>
        public static Color Shaded(Color colour, float shade)
        {
            if (shade <= 0f)
            {
                shade = 1f;
            }

            return new Color(Mathf.Clamp01(colour.r * shade), Mathf.Clamp01(colour.g * shade), Mathf.Clamp01(colour.b * shade), 1f);
        }
    }
}
