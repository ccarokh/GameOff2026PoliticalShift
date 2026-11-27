using System;
using UnityEngine;
using UnityEngine.Audio;

namespace PoliticalShift.Tools
{
    /**
     * The squeak of the squeaky hammer (#3569): the team's own recording, six squeaks
     * (ToolModels.HammerSqueaks). Every blow of the player's hammer that hits somebody - a voter
     * or a guard (#3561) - squeaks once where it hit: one of the six at random, never the same
     * one twice in a row, a little higher or lower each time. A swing into thin air is silent,
     * and so are the fists.
     *
     * The sound is 3D at the point of the hit and goes into the SFX group of the settings'
     * mixer, so the volume setting applies (like DeskPhone; in WebGL, where the sources skip the
     * mixer, the source carries the SFX slider, AudioChannels, #3616). A few sources are kept and reused, so quick
     * blows don't cut each other off. The guards hear it too (#3577, GameNoise).
     */
    public static class HammerSqueak
    {
        /// <summary>The pitch goes up or down by up to this much (±8 %).</summary>
        public const float PitchVariation = 0.08f;

        public const float Volume = 1f;
        public const float MinDistance = 3f;
        public const float MaxDistance = 18f;

        private const string MixerGroup = "SFX";
        private const int Sources = 4;

        private static readonly System.Random s_Random = new();
        private static AudioSource[] s_Sources;
        private static int s_NextSource;
        private static int s_Last = -1;

        /// <summary>Raised for every squeak: which clip (index), its pitch and where.</summary>
        public static event Action<int, float, Vector3> Squeaked;

        /// <summary>
        /// The clip after <paramref name="previous"/> by <paramref name="roll"/> (0..1): any of
        /// <paramref name="count"/> but that one (the first time, -1: any). -1 without clips.
        /// </summary>
        public static int NextIndex(int count, int previous, double roll)
        {
            if (count <= 0)
                return -1;
            if (count == 1)
                return 0;

            roll = Math.Min(Math.Max(roll, 0.0), 0.999999);
            if (previous < 0 || previous >= count)
                return (int)(roll * count);

            // One of the others: count - 1 choices, skipping the previous one.
            int pick = (int)(roll * (count - 1));
            return pick >= previous ? pick + 1 : pick;
        }

        /// <summary>The pitch by <paramref name="roll"/> (0..1): 1 ± PitchVariation.</summary>
        public static float Pitch(double roll)
        {
            return 1f + ((float)Math.Min(Math.Max(roll, 0.0), 1.0) * 2f - 1f) * PitchVariation;
        }

        /// <summary>Whether a blow squeaks: only if it hit somebody - a voter or a guard.</summary>
        public static bool Squeaks(bool hitVoter, bool hitGuard) => hitVoter || hitGuard;

        /// <summary>Squeaks once at <paramref name="point"/>. False if there is nothing to play.</summary>
        public static bool Play(Vector3 point)
        {
            ToolModels models = ToolModels.Instance;
            AudioClip[] clips = models != null ? models.HammerSqueaks : null;
            int count = clips != null ? clips.Length : 0;
            int index = NextIndex(count, s_Last, s_Random.NextDouble());
            if (index < 0 || clips[index] == null)
                return false;

            s_Last = index;
            float pitch = Pitch(s_Random.NextDouble());
            AudioSource source = NextSource();
            if (source != null)
            {
                source.transform.position = point;
                source.volume = Volume * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);
                source.pitch = pitch;
                source.clip = clips[index];
                source.Play();
            }

            Squeaked?.Invoke(index, pitch, point);

            // A guard nearby hears it and turns to look (#3577).
            GameNoise.Make(point, GameNoise.Squeak);
            return true;
        }

        /// <summary>Forgets the last clip (tests).</summary>
        public static void ResetLast()
        {
            s_Last = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Sources = null;
            s_NextSource = 0;
            s_Last = -1;
        }

        private static AudioSource NextSource()
        {
            if (!Application.isPlaying)
                return null;

            if (s_Sources == null || s_Sources[0] == null)
            {
                AudioMixerGroup output = FindOutput();
                var holder = new GameObject("Hammer Squeaks");
                UnityEngine.Object.DontDestroyOnLoad(holder);
                s_Sources = new AudioSource[Sources];
                for (int i = 0; i < Sources; i++)
                {
                    var source = new GameObject($"Squeak {i + 1}").AddComponent<AudioSource>();
                    source.transform.SetParent(holder.transform, false);
                    source.playOnAwake = false;
                    source.loop = false;
                    source.volume = Volume;
                    source.spatialBlend = 1f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                    source.minDistance = MinDistance;
                    source.maxDistance = MaxDistance;
                    source.outputAudioMixerGroup = output;
                    s_Sources[i] = source;
                }
            }

            AudioSource next = s_Sources[s_NextSource];
            s_NextSource = (s_NextSource + 1) % s_Sources.Length;
            return next;
        }

        /// <summary>The SFX group of the settings' mixer; null if there is none, and always in WebGL (#3508).</summary>
        private static AudioMixerGroup FindOutput()
        {
            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            return settings != null ? settings.FindOutput(MixerGroup) : null;
        }
    }
}
