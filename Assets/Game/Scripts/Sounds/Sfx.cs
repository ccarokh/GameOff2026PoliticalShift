using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace PoliticalShift.Sounds
{
    /**
     * Plays the sound effects of the fight and the guards (#3590, #3591) the way the hammer
     * squeaks (#3569, HammerSqueak): one of the clips of the sound at random, never the same
     * one twice in a row, a little higher or lower each time, 3D at the place of the event and
     * into the SFX group of the settings' mixer, so the volume setting applies (in WebGL, where
     * the sources skip the mixer, #3508, the source carries the SFX slider: AudioChannels,
     * #3616, set in SfxOcclusion.Apply). A few sources
     * are kept and reused, so quick hits don't cut each other off.
     *
     * The water pistol's stream is a loop instead (SetLoop): a source on its nozzle that runs
     * while it sprays.
     *
     * Behind a wall a 3D sound is quieter and duller (#3593, SfxOcclusion): checked when it
     * starts, for a loop every quarter second.
     *
     * The knock-out needs no call: a voter the player's weapons knock out (PlayerWeapons.
     * VoterAttacked, HitReaction.KnockOut) bonks by itself. Neither do the doors with a handle
     * (Doors.Door.Swung, #3593): the handle as one opens, the latch as it falls shut.
     *
     * The sounds of the menus (#3594, SfxEntry.Ui) are 2D and go into the UI group instead,
     * heard in the pause as well. In WebGL their source carries the UI slider (AudioChannels).
     */
    public static class Sfx
    {
        private const string MixerGroup = "SFX";
        private const string UiMixerGroup = "UI";
        private const int Sources = 8;
        private const int UiSources = 4;

        private static readonly System.Random s_Random = new();
        private static readonly Dictionary<SfxSound, int> s_Last = new();
        private static AudioSource[] s_Sources;
        private static int s_NextSource;
        private static AudioSource[] s_UiSources;
        private static int s_NextUiSource;
        private static int s_UiFrame = -1;

        /// <summary>Raised for every sound played: which, which clip (index), its pitch and where.</summary>
        public static event Action<SfxSound, int, float, Vector3> Played;

        /// <summary>Raised when a loop starts (true) or stops (false).</summary>
        public static event Action<SfxSound, bool> LoopChanged;

        /// <summary>The pitch by <paramref name="roll"/> (0..1): 1 ± <paramref name="variation"/>.</summary>
        public static float Pitch(double roll, float variation)
        {
            return 1f + ((float)Math.Min(Math.Max(roll, 0.0), 1.0) * 2f - 1f) * Mathf.Max(0f, variation);
        }

        /// <summary>
        /// The clip of <paramref name="sound"/> to play next: any but the one played last
        /// (HammerSqueak.NextIndex). -1 without clips. Remembers it.
        /// </summary>
        public static int NextIndex(SfxSound sound, int count)
        {
            int previous = s_Last.TryGetValue(sound, out int last) ? last : -1;
            int index = Tools.HammerSqueak.NextIndex(count, previous, s_Random.NextDouble());
            if (index >= 0)
            {
                s_Last[sound] = index;
            }

            return index;
        }

        /// <summary>Plays <paramref name="sound"/> once at <paramref name="point"/>. False if there is nothing to play.</summary>
        public static bool Play(SfxSound sound, Vector3 point)
        {
            SfxLibrary library = SfxLibrary.Instance;
            SfxEntry entry = library != null ? library.Get(sound) : null;
            if (entry != null && entry.Ui)
            {
                return PlayUi(sound);
            }

            int index = entry != null ? NextIndex(sound, entry.Clips.Length) : -1;
            if (index < 0 || entry.Clips[index] == null)
            {
                return false;
            }

            float pitch = Pitch(s_Random.NextDouble(), entry.PitchVariation);
            AudioSource source = NextSource();
            if (source != null)
            {
                Setup(source, entry);
                source.transform.position = point;

                // Quieter and duller behind a wall, checked once as it starts (#3593).
                SfxOcclusion.Apply(source, entry.Volume, SfxOcclusion.BehindWall(point));
                source.pitch = pitch;
                source.clip = entry.Clips[index];
                source.Play();
            }

            Played?.Invoke(sound, index, pitch, point);
            return true;
        }

        /// <summary>
        /// Plays the menu sound <paramref name="sound"/> once, 2D (#3594). A click or a hover
        /// gives way to any other menu sound played in the same frame (UiGivesWay): the buy
        /// button rings the till, not the till and a click. False if nothing was played.
        /// </summary>
        public static bool PlayUi(SfxSound sound)
        {
            int frame = Time.frameCount;
            if (UiGivesWay(sound, s_UiFrame == frame))
            {
                return false;
            }

            SfxLibrary library = SfxLibrary.Instance;
            SfxEntry entry = library != null ? library.Get(sound) : null;
            int index = entry != null ? NextIndex(sound, entry.Clips.Length) : -1;
            if (index < 0 || entry.Clips[index] == null)
            {
                return false;
            }

            if (!IsMinor(sound))
            {
                s_UiFrame = frame;
            }

            float pitch = Pitch(s_Random.NextDouble(), entry.PitchVariation);
            AudioSource source = NextUiSource();
            if (source != null)
            {
                source.volume = entry.Volume * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Ui);
                source.pitch = pitch;
                source.clip = entry.Clips[index];
                source.Play();
            }

            Played?.Invoke(sound, index, pitch, Vector3.zero);
            return true;
        }

        /// <summary>A click or a hover: the small menu sounds that give way to the others (#3594).</summary>
        public static bool IsMinor(SfxSound sound) => sound == SfxSound.UiClick || sound == SfxSound.UiHover;

        /// <summary>Whether <paramref name="sound"/> is left out because another menu sound came this frame.</summary>
        public static bool UiGivesWay(SfxSound sound, bool otherThisFrame) => otherThisFrame && IsMinor(sound);

        /// <summary>
        /// Starts (<paramref name="on"/>) or stops the loop of <paramref name="sound"/> on
        /// <paramref name="at"/> (it follows it); <paramref name="source"/> keeps the source
        /// between the calls. A new start takes another variation.
        /// </summary>
        public static void SetLoop(ref AudioSource source, SfxSound sound, Transform at, bool on)
        {
            if (!on)
            {
                if (source != null && source.isPlaying)
                {
                    source.Stop();
                }

                LoopChanged?.Invoke(sound, false);
                return;
            }

            SfxLibrary library = SfxLibrary.Instance;
            SfxEntry entry = library != null ? library.Get(sound) : null;
            int index = entry != null ? NextIndex(sound, entry.Clips.Length) : -1;
            if (index < 0 || entry.Clips[index] == null)
            {
                return;
            }

            if (Application.isPlaying && at != null)
            {
                if (source == null)
                {
                    source = new GameObject($"{sound} Loop").AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.outputAudioMixerGroup = FindOutput();
                }

                source.transform.SetParent(at, false);
                Setup(source, entry);
                source.loop = true;
                source.pitch = Pitch(s_Random.NextDouble(), entry.PitchVariation);
                source.clip = entry.Clips[index];
                source.Play();

                // A loop checks the walls between it and the ear again and again (#3593).
                if (!source.TryGetComponent(out SfxOcclusionLoop walls))
                {
                    walls = source.gameObject.AddComponent<SfxOcclusionLoop>();
                }

                walls.Volume = entry.Volume;
                walls.CheckNow();
            }

            LoopChanged?.Invoke(sound, true);
        }

        /// <summary>Forgets the clips played last (tests).</summary>
        public static void ResetLast()
        {
            s_Last.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Sources = null;
            s_NextSource = 0;
            s_UiSources = null;
            s_NextUiSource = 0;
            s_UiFrame = -1;
            s_Last.Clear();
            Tools.PlayerWeapons.VoterAttacked -= OnVoterAttacked;
            Tools.PlayerWeapons.VoterAttacked += OnVoterAttacked;
            global::Doors.Door.Swung -= OnDoorSwung;
            global::Doors.Door.Swung += OnDoorSwung;
        }

        /// <summary>A door with a handle opens or falls shut: the handle, the latch, at the height of the handle (#3593).</summary>
        private static void OnDoorSwung(global::Doors.Door door, bool opening)
        {
            if (door != null)
            {
                Play(opening ? SfxSound.HandleDoorOpen : SfxSound.HandleDoorClose, door.transform.position + Vector3.up * DoorHandleHeight);
            }
        }

        /// <summary>How high (m) the handle of a door is: where its sounds come from.</summary>
        public const float DoorHandleHeight = 1.05f;

        /// <summary>A voter the player knocked out bonks where he is hit, at about his chest (#3590).</summary>
        private static void OnVoterAttacked(Voters.VoterNpc voter, Voters.HitReaction reaction, Vector3 playerEye, Tools.PlayerAttack attack)
        {
            if (voter != null && reaction == Voters.HitReaction.KnockOut)
            {
                Play(SfxSound.KnockOut, voter.transform.position + Vector3.up * Tools.PlayerWeapons.NoiseHeight);
            }
        }

        private static void Setup(AudioSource source, SfxEntry entry)
        {
            source.loop = false;
            source.volume = entry.Volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = entry.MinDistance;
            source.maxDistance = Mathf.Max(entry.MinDistance, entry.MaxDistance);
        }

        private static AudioSource NextUiSource()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_UiSources == null || s_UiSources[0] == null)
            {
                Settings.SettingsManager settings = Settings.SettingsManager.Instance;
                AudioMixerGroup output = settings != null ? settings.FindOutput(UiMixerGroup) : null;
                var holder = new GameObject("Menu Sounds");
                UnityEngine.Object.DontDestroyOnLoad(holder);
                s_UiSources = new AudioSource[UiSources];
                for (int i = 0; i < UiSources; i++)
                {
                    var source = new GameObject($"Menu Sound {i + 1}").AddComponent<AudioSource>();
                    source.transform.SetParent(holder.transform, false);
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    source.ignoreListenerPause = true;
                    source.outputAudioMixerGroup = output;
                    s_UiSources[i] = source;
                }
            }

            AudioSource next = s_UiSources[s_NextUiSource];
            s_NextUiSource = (s_NextUiSource + 1) % s_UiSources.Length;
            return next;
        }

        private static AudioSource NextSource()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_Sources == null || s_Sources[0] == null)
            {
                AudioMixerGroup output = FindOutput();
                var holder = new GameObject("Sound Effects");
                UnityEngine.Object.DontDestroyOnLoad(holder);
                s_Sources = new AudioSource[Sources];
                for (int i = 0; i < Sources; i++)
                {
                    var source = new GameObject($"Effect {i + 1}").AddComponent<AudioSource>();
                    source.transform.SetParent(holder.transform, false);
                    source.playOnAwake = false;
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
