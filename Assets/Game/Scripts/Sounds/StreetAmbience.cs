using UnityEngine;
using UnityEngine.Audio;

namespace PoliticalShift.Sounds
{
    /**
     * The street outside the polling station (#3595): the traffic of the team's own recording
     * (Tools/sfx_ambience.py), all the time, under everything else. Put it on the outside world
     * (Exterior); it plays as long as that is there.
     *
     * In the day it plays the Day Clips by turns, after the polling station has closed the
     * quieter Evening Clips, gliding to the level of the time (as the music does, #3599). The
     * clips never loop: each one ends in a tail of Crossfade seconds, and while that fades out
     * the next clip fades in from its start - no gap of WebGL's compressed audio at their ends,
     * and no seam. When the evening comes, the evening clip fades in at once.
     *
     * Indoors - above a floor of the building (IndoorFloors) - the street is heard through the
     * walls: quieter by SfxOcclusion.WallFactor and, where filters work (not in WebGL, #3508),
     * duller, like every sound behind a wall (#3593). Through a door it glides over IndoorSeconds.
     *
     * It goes into the SFX group of the settings' mixer, so the effects slider applies; in
     * WebGL, where it skips the mixer (#3508), it scales itself by master and effects slider
     * every frame (AudioChannels, #3616).
     */
    public class StreetAmbience : MonoBehaviour
    {
        private const string MixerGroup = "SFX";

        /// <summary>Seconds (unscaled) the street takes to go quiet indoors or open up outside.</summary>
        public const float IndoorSeconds = 0.5f;

        [Tooltip("The street in the day, played by turns - each ends in a tail of Crossfade seconds.")]
        [SerializeField]
        private AudioClip[] m_DayClips = new AudioClip[0];

        [Tooltip("The quieter street after the polling station has closed.")]
        [SerializeField]
        private AudioClip[] m_EveningClips = new AudioClip[0];

        [Tooltip("Level in the day, outside.")]
        [SerializeField, Range(0f, 1f)]
        private float m_DayVolume = 0.5f;

        [Tooltip("Level in the evening, outside.")]
        [SerializeField, Range(0f, 1f)]
        private float m_EveningVolume = 0.3f;

        [Tooltip("Seconds two clips cross over: the length of the tail each clip ends in.")]
        [SerializeField, Min(0.5f)]
        private float m_Crossfade = 4f;

        private readonly AudioSource[] m_Sources = new AudioSource[2];
        private AudioLowPassFilter[] m_Filters = new AudioLowPassFilter[0];
        private int m_Current;
        private bool m_Crossing;
        private float m_CrossBegin;
        private bool m_Evening;
        private AudioClip m_LastClip;
        private float m_Level;
        private float m_Indoors;
        private bool m_IndoorsTarget;
        private float m_NextCheck;

        /// <summary>It plays the evening clips (the polling station has closed).</summary>
        public bool IsEvening => m_Evening;

        /// <summary>How far indoors the ear is (0 outside .. 1 indoors), gliding.</summary>
        public float Indoors => m_Indoors;

        /// <summary>The level it has glided to (before indoors and the crossing).</summary>
        public float Level => m_Level;

        /// <summary>The clip playing now (the one fading in while two cross).</summary>
        public AudioClip Playing => m_Crossing ? m_Sources[1 - m_Current]?.clip : m_Sources[m_Current]?.clip;

        public AudioClip[] DayClips => m_DayClips;

        public AudioClip[] EveningClips => m_EveningClips;

        public float Crossfade => m_Crossfade;

        /// <summary>
        /// How far a crossing begun at <paramref name="begin"/> (seconds of the playing clip) is
        /// at <paramref name="time"/>: 0..1 over <paramref name="crossfade"/> seconds.
        /// </summary>
        public static float CrossProgress(float time, float begin, float crossfade)
        {
            return crossfade > 0f ? Mathf.Clamp01((time - begin) / crossfade) : 1f;
        }

        /// <summary>When the clip playing (<paramref name="length"/> s) hands over: its tail of <paramref name="crossfade"/> s begins.</summary>
        public static float CrossAt(float length, float crossfade) => Mathf.Max(0f, length - crossfade);

        /// <summary>
        /// The weight of the clip fading in at <paramref name="progress"/> (0..1); the one fading
        /// out has CrossWeight(1 - progress). Equal power: the two takes are different traffic,
        /// so their sum keeps the level through the crossing.
        /// </summary>
        public static float CrossWeight(float progress) => Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI * 0.5f);

        /// <summary>The level of the time: the day's, or the evening's once the polling station has closed.</summary>
        public static float LevelFor(bool evening, float dayVolume, float eveningVolume) => evening ? eveningVolume : dayVolume;

        /// <summary>How loud the street is <paramref name="indoors"/> (0 outside .. 1 indoors): through the walls as every sound (#3593).</summary>
        public static float IndoorFactor(float indoors) => Mathf.Lerp(1f, SfxOcclusion.WallFactor, Mathf.Clamp01(indoors));

        /// <summary>The low-pass cutoff (Hz) <paramref name="indoors"/>: from open to behind a wall, evenly in pitch.</summary>
        public static float IndoorCutoff(float indoors)
        {
            float open = Mathf.Log(SfxOcclusion.OpenCutoff), wall = Mathf.Log(SfxOcclusion.WallCutoff);
            return Mathf.Exp(Mathf.Lerp(open, wall, Mathf.Clamp01(indoors)));
        }

        /// <summary>One frame of <paramref name="seconds"/> further from <paramref name="indoors"/> to inside (true) or outside.</summary>
        public static float GlideIndoors(float indoors, bool inside, float seconds)
        {
            float step = IndoorSeconds > 0f ? Mathf.Max(0f, seconds) / IndoorSeconds : 1f;
            return Mathf.MoveTowards(Mathf.Clamp01(indoors), inside ? 1f : 0f, step);
        }

        private void Start()
        {
            if (m_DayClips.Length == 0 && m_EveningClips.Length == 0)
            {
                enabled = false;
                return;
            }

            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            AudioMixerGroup output = settings != null ? settings.FindOutput(MixerGroup) : null;
            bool filters = SfxOcclusion.UsesFilter;
            m_Filters = new AudioLowPassFilter[filters ? m_Sources.Length : 0];
            for (int i = 0; i < m_Sources.Length; i++)
            {
                var source = new GameObject($"Street Ambience {i + 1}").AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.priority = 16;
                source.volume = 0f;
                source.outputAudioMixerGroup = output;
                m_Sources[i] = source;
                if (filters)
                {
                    m_Filters[i] = source.gameObject.AddComponent<AudioLowPassFilter>();
                }
            }

            m_Evening = IsEveningNow();
            m_IndoorsTarget = EarIndoors();
            m_Indoors = m_IndoorsTarget ? 1f : 0f;
            m_Level = 0f;
            Begin(m_Sources[m_Current], Random.value);
        }

        private void Update()
        {
            AudioSource current = m_Sources[m_Current];
            if (current == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime >= m_NextCheck)
            {
                m_NextCheck = Time.unscaledTime + SfxOcclusion.LoopCheckSeconds;
                m_IndoorsTarget = EarIndoors();
                bool evening = IsEveningNow();
                if (evening != m_Evening)
                {
                    // The evening comes (or a restarted day): its clip fades in at once.
                    m_Evening = evening;
                    if (!m_Crossing)
                    {
                        StartCrossing(current);
                    }
                }
            }

            m_Indoors = GlideIndoors(m_Indoors, m_IndoorsTarget, dt);
            m_Level = Music.Glide(m_Level, LevelFor(m_Evening, m_DayVolume, m_EveningVolume), dt);

            if (!m_Crossing && (!current.isPlaying || current.clip == null || current.time >= CrossAt(current.clip.length, m_Crossfade)))
            {
                StartCrossing(current);
            }

            // The SFX slider where the sources skip the mixer (WebGL, #3616); 1 into the mixer.
            float volume = m_Level * IndoorFactor(m_Indoors) * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);
            AudioSource next = m_Sources[1 - m_Current];
            if (m_Crossing)
            {
                float progress = current.isPlaying ? CrossProgress(current.time, m_CrossBegin, m_Crossfade) : 1f;
                current.volume = volume * CrossWeight(1f - progress);
                next.volume = volume * CrossWeight(progress);
                if (progress >= 1f)
                {
                    current.Stop();
                    m_Current = 1 - m_Current;
                    m_Crossing = false;
                }
            }
            else
            {
                current.volume = volume;
            }

            float cutoff = IndoorCutoff(m_Indoors);
            foreach (AudioLowPassFilter filter in m_Filters)
            {
                if (filter != null)
                {
                    filter.cutoffFrequency = cutoff;
                }
            }
        }

        /// <summary>The next clip fades in from its start while the playing one fades out.</summary>
        private void StartCrossing(AudioSource current)
        {
            AudioSource next = m_Sources[1 - m_Current];
            if (!Begin(next, 0f))
            {
                return;
            }

            next.volume = 0f;
            m_Crossing = true;
            m_CrossBegin = current.isPlaying ? current.time : 0f;
        }

        /// <summary>Puts the next clip of the time on <paramref name="source"/> and plays it from <paramref name="share"/> of its loop.</summary>
        private bool Begin(AudioSource source, float share)
        {
            AudioClip[] clips = m_Evening && m_EveningClips.Length > 0 ? m_EveningClips : m_DayClips.Length > 0 ? m_DayClips : m_EveningClips;
            // Never the same take twice in a row (HammerSqueak.NextIndex).
            int index = Tools.HammerSqueak.NextIndex(clips.Length, System.Array.IndexOf(clips, m_LastClip), Random.value);
            if (index < 0 || clips[index] == null)
            {
                return false;
            }

            m_LastClip = clips[index];
            // The place before Play, as the music does: in the browser a take started while the
            // audio waits for the first click would otherwise stay silent (Music.StartClip).
            Music.StartClip(source, clips[index], Mathf.Clamp01(share) * CrossAt(clips[index].length, m_Crossfade));
            return true;
        }

        private static bool EarIndoors()
        {
            Transform ear = SfxOcclusion.Ear;
            return ear != null && IndoorFloors.Below(ear.position);
        }

        private static bool IsEveningNow()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Schedule == null)
            {
                return false;
            }

            TimeSystem.ScheduledWindow voting = manager.Schedule.Voting;
            TimeSystem.GameClock clock = manager.Schedule.Clock;
            return voting != null && Boards.NightBoard.ShowsNight(voting.IsOpen, clock != null ? clock.ElapsedMinutes : 0f, voting.EndMinute);
        }
    }
}
