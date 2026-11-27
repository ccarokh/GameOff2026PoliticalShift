using UnityEngine;
using UnityEngine.Audio;

namespace PoliticalShift.Sounds
{
    /**
     * The elevator music (#3599): "Local Forecast - Elevator" by Kevin MacLeod (CC BY 4.0,
     * see CREDITS.md) in the main menu and, quieter, under the effects in the game - quieter
     * again in the counting night. One player for the whole session (DontDestroyOnLoad), made
     * when the first scene has loaded, so the music runs on through a change of scene and only
     * glides to the level of the new place (FadeSeconds).
     *
     * The clip is the track up to a little after LoopEnd. It starts with the track's intro;
     * at LoopEnd - 52 bars after LoopStart, the same place in the tune - a second source starts
     * at LoopStart, and the two cross over in Crossfade seconds around the bar line, so the loop
     * has no seam. The clip itself never loops, so no gap of the encoder at its ends can be
     * heard either (WebGL's compressed audio).
     *
     * The level goes into the Music group of the settings' mixer, so the music slider applies.
     * In WebGL, where the sources skip the mixer and the listener carries only the master
     * volume (#3508), the sources carry the music slider themselves (AudioChannels, #3616), so
     * it acts there as on the desktop, whatever the other sliders say.
     *
     * The music goes on in the pause (ignoreListenerPause).
     */
    public class Music : MonoBehaviour
    {
        /// <summary>The clip under Resources.</summary>
        public const string ResourceName = "Music/LocalForecastElevator";

        /// <summary>Where the loop goes back to and where it leaves (seconds of the clip): the downbeats of bar 8 and bar 60.</summary>
        public const float LoopStart = 20.505f;
        public const float LoopEnd = 172.700f;

        /// <summary>Seconds the two sources cross over, half before and half after the bar line.</summary>
        public const float Crossfade = 1f;

        /// <summary>The music's level of the slider's: under the menu sounds and the effects.</summary>
        public const float Trim = 0.5f;

        /// <summary>The level at each place, of Trim.</summary>
        public const float MenuLevel = 1f;
        public const float DayLevel = 0.5f;
        public const float NightLevel = 0.35f;

        /// <summary>
        /// Seconds (unscaled) the level takes to get most of the way to a new place's - from the
        /// menu to the day as from the day to the night: it closes in by time, not by step.
        /// </summary>
        public const float FadeSeconds = 3f;

        /// <summary>The longest frame the glide counts: a scene's loading frame doesn't make it jump.</summary>
        public const float LongestStep = 0.1f;

        private const string MixerGroup = "Music";

        private static Music s_Instance;

        private readonly AudioSource[] m_Sources = new AudioSource[2];
        private int m_Current;
        private bool m_Crossing;
        private float m_Level;

        /// <summary>The player of this session; null before the first scene or without the clip.</summary>
        public static Music Instance => s_Instance;

        /// <summary>The level the music glides to now (of Trim, before the slider).</summary>
        public float TargetLevel { get; private set; }

        /// <summary>The level it has reached.</summary>
        public float Level => m_Level;

        /// <summary>Whether two sources are crossing over.</summary>
        public bool IsCrossing => m_Crossing;

        /// <summary>The level of a place: the main menu, the counting night or the day.</summary>
        public static float LevelFor(bool inMenu, bool night)
        {
            return inMenu ? MenuLevel : night ? NightLevel : DayLevel;
        }

        /// <summary>
        /// The level one frame of <paramref name="seconds"/> (at most LongestStep) further from
        /// <paramref name="level"/> to <paramref name="target"/>: 95 % of the way in FadeSeconds.
        /// </summary>
        public static float Glide(float level, float target, float seconds)
        {
            float step = Mathf.Clamp(seconds, 0f, LongestStep);
            float next = Mathf.Lerp(level, target, 1f - Mathf.Exp(-3f * step / FadeSeconds));
            return Mathf.Abs(next - target) < 0.002f ? target : next;
        }

        /// <summary>
        /// How far the crossing over is (0..1) with the playing source at <paramref name="time"/>
        /// of the clip; -1 before it begins, half a Crossfade before LoopEnd.
        /// </summary>
        public static float CrossProgress(float time)
        {
            float from = LoopEnd - Crossfade * 0.5f;
            return time < from ? -1f : Mathf.Clamp01((time - from) / Crossfade);
        }

        /// <summary>The time in the tune at LoopStart that matches <paramref name="time"/> at LoopEnd.</summary>
        public static float Wrapped(float time) => time - (LoopEnd - LoopStart);

        /// <summary>The volume of a source at <paramref name="level"/> and slider factor <paramref name="channel"/>, crossed by <paramref name="weight"/>.</summary>
        public static float SourceVolume(float level, float channel, float weight)
        {
            return Mathf.Clamp01(Trim * Mathf.Max(0f, level) * Mathf.Clamp01(weight) * Mathf.Max(0f, channel));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (s_Instance != null)
            {
                return;
            }

            var clip = Resources.Load<AudioClip>(ResourceName);
            if (clip == null)
            {
                return;
            }

            var holder = new GameObject("Music");
            DontDestroyOnLoad(holder);
            holder.AddComponent<Music>().Begin(clip);
        }

        private void Begin(AudioClip clip)
        {
            s_Instance = this;
            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            AudioMixerGroup output = settings != null ? settings.FindOutput(MixerGroup) : null;
            for (int i = 0; i < m_Sources.Length; i++)
            {
                var source = new GameObject($"Music {i + 1}").AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.priority = 0;
                source.clip = clip;
                source.volume = 0f;
                source.outputAudioMixerGroup = output;
                m_Sources[i] = source;
            }

            m_Level = 0f;
            TargetLevel = Target();
            m_Sources[0].Play();
        }

        private void Update()
        {
            AudioSource current = m_Sources[m_Current];
            if (current == null)
            {
                return;
            }

            TargetLevel = Target();
            m_Level = Glide(m_Level, TargetLevel, Time.unscaledDeltaTime);

            float progress = current.isPlaying ? CrossProgress(current.time) : 1f;
            AudioSource next = m_Sources[1 - m_Current];
            if (progress >= 0f && !m_Crossing)
            {
                // The next source picks up where the playing one is in the tune, at the loop's start.
                m_Crossing = true;
                next.Play();
                next.time = Mathf.Max(0f, current.isPlaying ? Wrapped(current.time) : LoopStart);
            }

            float channel = ChannelFactor();
            if (m_Crossing)
            {
                current.volume = SourceVolume(m_Level, channel, 1f - progress);
                next.volume = SourceVolume(m_Level, channel, progress);
                if (progress >= 1f)
                {
                    current.Stop();
                    m_Current = 1 - m_Current;
                    m_Crossing = false;
                }
            }
            else
            {
                current.volume = SourceVolume(m_Level, channel, 1f);
            }
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        /// <summary>The level of the place the player is at now.</summary>
        private static float Target()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return MenuLevel;
            }

            if (manager.IsInMainMenu)
            {
                return MenuLevel;
            }

            TimeSystem.ScheduledWindow voting = manager.Schedule.Voting;
            TimeSystem.GameClock clock = manager.Schedule.Clock;
            bool night = voting != null && Boards.NightBoard.ShowsNight(voting.IsOpen, clock != null ? clock.ElapsedMinutes : 0f, voting.EndMinute);
            return LevelFor(false, night);
        }

        /// <summary>1 where the mixer carries the slider; the music slider where the sources skip the mixer (WebGL).</summary>
        private static float ChannelFactor() => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Music);
    }
}
