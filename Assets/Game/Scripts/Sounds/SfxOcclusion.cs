using UnityEngine;

namespace PoliticalShift.Sounds
{
    /**
     * Walls between a sound effect and the ear (#3593): the automatic door was heard through
     * the wall of the building as if there were none. A line from the sound to the listener
     * (the player's camera) that the building cuts makes it quieter - the WallFactor a guard
     * hears a fight through a wall with (GuardHearing, #3577) - and, where filters work, duller.
     * WebGL has no audio filters (#3508: the sources go straight to the listener there), so
     * there it is only quieter.
     *
     * Only the building blocks the sound: walls, doors, furniture - not the people (voters,
     * helpers, guards, the player), not triggers, not things that fly about (a can, a dart).
     *
     * One line per sound when it starts; a loop (the microwave's hum) checks again every
     * LoopCheckSeconds (SfxOcclusionLoop) - never every frame.
     */
    public static class SfxOcclusion
    {
        /// <summary>How loud a sound is behind a wall, of its level in the open (as GuardHearingSettings.WallFactor).</summary>
        public const float WallFactor = 0.35f;

        /// <summary>The low-pass cutoff (Hz) in the open - nothing cut - and behind a wall.</summary>
        public const float OpenCutoff = 22000f;
        public const float WallCutoff = 1200f;

        /// <summary>
        /// Metres around the sound that don't count: the thing that makes it - the door's leaf,
        /// the machine's housing - doesn't stand between it and the ear.
        /// </summary>
        public const float SourceClearance = 0.3f;

        /// <summary>Seconds (unscaled) between two checks of a loop.</summary>
        public const float LoopCheckSeconds = 0.25f;

        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        private static AudioListener s_Listener;

        /// <summary>The level of a sound with (true) or without a wall between it and the ear.</summary>
        public static float VolumeFactor(bool behindWall) => behindWall ? WallFactor : 1f;

        /// <summary>The low-pass cutoff for a sound with or without a wall between it and the ear.</summary>
        public static float Cutoff(bool behindWall) => behindWall ? WallCutoff : OpenCutoff;

        /// <summary>Whether the sources get a low-pass filter: not in WebGL, which has no audio filters.</summary>
        public static bool UsesFilter => UsesFilterOn(Application.platform);

        /// <summary>Whether the sources get a low-pass filter on <paramref name="platform"/>: where they go through the mixer, not in WebGL.</summary>
        public static bool UsesFilterOn(RuntimePlatform platform) => Settings.SettingsManager.RoutesToMixerOn(platform);

        /// <summary>The ear: the active audio listener, null without one.</summary>
        public static Transform Ear
        {
            get
            {
                if (s_Listener == null || !s_Listener.isActiveAndEnabled)
                {
                    s_Listener = Object.FindAnyObjectByType<AudioListener>();
                }

                return s_Listener != null ? s_Listener.transform : null;
            }
        }

        /// <summary>Whether the building lies between <paramref name="source"/> and the ear.</summary>
        public static bool BehindWall(Vector3 source)
        {
            Transform ear = Ear;
            return ear != null && Blocked(source, ear.position);
        }

        /// <summary>
        /// Whether something of the building lies on the line from <paramref name="from"/> (the
        /// sound) to <paramref name="to"/> (the ear), past the SourceClearance around the sound.
        /// </summary>
        public static bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 line = to - from;
            float distance = line.magnitude;
            if (distance <= SourceClearance)
            {
                return false;
            }

            Vector3 direction = line / distance;
            int hits = Physics.RaycastNonAlloc(from + direction * SourceClearance, direction, s_Hits, distance - SourceClearance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                if (IsBuilding(s_Hits[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether <paramref name="collider"/> belongs to the building and stops a sound: not a
        /// trigger, not something that moves by physics, not a person (the player included).
        /// </summary>
        public static bool IsBuilding(Collider collider)
        {
            if (collider == null || collider.isTrigger)
            {
                return false;
            }

            Rigidbody body = collider.attachedRigidbody;
            if (body != null && !body.isKinematic)
            {
                return false;
            }

            return collider.GetComponentInParent<Voters.VoterNpc>() == null
                   && collider.GetComponentInParent<Characters.CharacterAppearance>() == null
                   && collider.GetComponentInParent<Guard.GuardHitTarget>() == null
                   && collider.GetComponentInParent<global::Player.PlayerController>() == null;
        }

        /// <summary>
        /// Sets <paramref name="source"/> to <paramref name="volume"/>, quieter and duller behind a
        /// wall - and in WebGL scaled by the SFX slider (AudioChannels, #3616), so a loop follows it too.
        /// </summary>
        public static void Apply(AudioSource source, float volume, bool behindWall)
        {
            if (source == null)
            {
                return;
            }

            source.volume = volume * VolumeFactor(behindWall) * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);
            if (!UsesFilter)
            {
                return;
            }

            if (!source.TryGetComponent(out AudioLowPassFilter filter))
            {
                filter = source.gameObject.AddComponent<AudioLowPassFilter>();
            }

            filter.cutoffFrequency = Cutoff(behindWall);
        }
    }
}
