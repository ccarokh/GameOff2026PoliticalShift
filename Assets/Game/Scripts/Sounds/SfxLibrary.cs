using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Sounds
{
    /// <summary>The clips of one sound and how they are played (#3590, #3591).</summary>
    [Serializable]
    public class SfxEntry
    {
        public SfxSound Sound;

        [Tooltip("The variations; one at random each time, never the same one twice in a row.")]
        public AudioClip[] Clips = new AudioClip[0];

        [Tooltip("Volume of the source. The clips are as loud as the hammer squeaks (#3569) where it sounds; tonal sounds that carry further are turned down here.")]
        [Range(0f, 1f)]
        public float Volume = 1f;

        [Tooltip("The pitch goes up or down by up to this much each time (0.08 = ±8 %).")]
        [Range(0f, 0.3f)]
        public float PitchVariation = 0.06f;

        [Tooltip("A sound of the menus (#3594): 2D, into the UI group of the mixer (its own volume setting), heard in the pause as well. The distances don't apply.")]
        public bool Ui;

        [Tooltip("Full volume up to this distance (m), 3D at the place of the event.")]
        [Min(0f)]
        public float MinDistance = 3f;

        [Tooltip("Silent beyond this distance (m).")]
        [Min(0f)]
        public float MaxDistance = 18f;
    }

    /**
     * The sound effects of the fight and the guards (#3590, #3591), one entry per SfxSound.
     * Lives in Resources like ToolModels, so the code-built weapons and guards find it
     * without a reference in the scene. The clips are made by Tools/sfx_a.py.
     */
    [CreateAssetMenu(fileName = ResourceName, menuName = "Political Shift/Sfx Library")]
    public class SfxLibrary : ScriptableObject
    {
        /// <summary>Resources.Load name of the asset.</summary>
        public const string ResourceName = "SfxLibrary";

        [SerializeField]
        private List<SfxEntry> m_Entries = new();

        private static SfxLibrary s_Instance;

        public IReadOnlyList<SfxEntry> Entries => m_Entries;

        /// <summary>The asset in Resources; null (with a warning) if it is missing.</summary>
        public static SfxLibrary Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    s_Instance = Resources.Load<SfxLibrary>(ResourceName);
                    if (s_Instance == null)
                    {
                        Debug.LogWarning($"{nameof(SfxLibrary)}: Resources/{ResourceName} is missing - no sound effects.");
                    }
                }

                return s_Instance;
            }
        }

        /// <summary>The entry of <paramref name="sound"/>, null if there is none.</summary>
        public SfxEntry Get(SfxSound sound)
        {
            foreach (SfxEntry entry in m_Entries)
            {
                if (entry != null && entry.Sound == sound)
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
