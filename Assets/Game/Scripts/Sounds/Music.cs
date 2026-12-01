using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace PoliticalShift.Sounds
{
    /// <summary>Where the player is, for the music (#3646): each place has its tracks.</summary>
    public enum MusicPlace { Menu, Day, Night }

    /// <summary>
    /// One track (#3646): its clip under Resources, the loop in it (seconds of the clip: where it
    /// goes back to and where it leaves, the same place in the tune) and its gain - the tracks
    /// are normalised on import, the gain evens out how loud they sound.
    /// </summary>
    public readonly struct MusicTrack
    {
        public readonly string Title;
        public readonly string Resource;
        public readonly float LoopStart;
        public readonly float LoopEnd;
        public readonly float Gain;

        public MusicTrack(string title, string resource, float loopStart, float loopEnd, float gain)
        {
            Title = title;
            Resource = resource;
            LoopStart = loopStart;
            LoopEnd = loopEnd;
            Gain = gain;
        }
    }

    /// <summary>
    /// Whether a track that should run stands (#3662) - in the browser a start can get lost on the
    /// very first load: it says it plays, at 0:00, for good. Pure C#: tested in MusicTests.
    /// </summary>
    public static class MusicWatch
    {
        /// <summary>How long the music looks at its track after a click, a load or a return (s).</summary>
        public const float Seconds = 1.5f;

        /// <summary>
        /// Whether the track stands: the audio may play (<paramref name="allowed"/>), its clip is
        /// loaded and <paramref name="watched"/> seconds have gone by - but it doesn't play, or its
        /// time moved less than a quarter of that from <paramref name="before"/> to <paramref name="now"/>.
        /// </summary>
        public static bool Stuck(bool allowed, bool loaded, bool playing, float before, float now, float watched)
        {
            if (!allowed || !loaded || watched < Seconds)
            {
                return false;
            }

            return !playing || Mathf.Abs(now - before) < watched * 0.25f;
        }
    }

    /**
     * The music, all by Kevin MacLeod (incompetech.com, CC BY 4.0, see CREDITS.md): in the main
     * menu "Presenterator", in the day "Local Forecast - Elevator" (#3599) and "Airport Lounge"
     * by turns, in the counting night "Sneaky Snitch" (#3651) - loud in the menu, quieter under the
     * effects in the game, quieter again in the night. One player for the whole session
     * (DontDestroyOnLoad), made when the first scene has loaded, so the music runs on through a
     * change of scene, glides to the level of the new place (FadeSeconds) and crosses over to
     * its track (ChangeSeconds, the two at equal power). In the day the two tracks take turns:
     * at the end of one the next fades in from its start.
     *
     * A clip is its track up to a little after its loop's end. It starts with the track's intro;
     * a place with one track loops it: at the loop's end - for "Local Forecast" 52 bars after
     * LoopStart, the same place in the tune - a second source starts at the loop's start, and
     * the two cross over in Crossfade seconds around that point, so the loop has no seam. The clip itself never loops, so no gap of the encoder at its ends can be
     * heard either (WebGL's compressed audio).
     *
     * The level goes into the Music group of the settings' mixer, so the music slider applies.
     * In WebGL, where the sources skip the mixer (#3508), the sources carry master and music
     * slider themselves (AudioChannels, #3616), so the slider acts there as on the desktop,
     * whatever the other sliders say.
     *
     * The music goes on in the pause (ignoreListenerPause).
     *
     * A watch on the start (#3662): after the first click or key, after the clip has loaded and
     * after the window is back in focus, the music looks a moment later whether its track really
     * runs - and starts it again if it stands. In the browser only after the first click or key:
     * before it the audio may not play yet, and moving a waiting clip would stop it for good.
     */
    public class Music : MonoBehaviour
    {
        /// <summary>The clip of "Local Forecast - Elevator" under Resources (#3599).</summary>
        public const string ResourceName = "Music/LocalForecastElevator";

        /// <summary>Where the loop goes back to and where it leaves (seconds of the clip): the downbeats of bar 8 and bar 60.</summary>
        public const float LoopStart = 20.505f;
        public const float LoopEnd = 172.700f;

        /// <summary>Seconds the two sources cross over, half before and half after the bar line.</summary>
        public const float Crossfade = 1f;

        /// <summary>Seconds one track takes to cross over to another (#3646), at equal power.</summary>
        public const float ChangeSeconds = 2f;

        /// <summary>The tracks (#3646); loops by comparing the spectrogram 8 s after the start and the end (Tools/music_tracks.py).</summary>
        public static readonly MusicTrack Elevator = new("Local Forecast - Elevator", ResourceName, LoopStart, LoopEnd, 1f);
        public static readonly MusicTrack Presenterator = new("Presenterator", "Music/Presenterator", 1.927f, 90.540f, 0.53f);
        public static readonly MusicTrack SneakySnitch = new("Sneaky Snitch", "Music/SneakySnitch", 11.054f, 99.330f, 1f);
        public static readonly MusicTrack AirportLounge = new("Airport Lounge", "Music/AirportLounge", 43.746f, 102.823f, 0.71f);

        private static readonly MusicTrack[] s_Menu = { Presenterator };
        private static readonly MusicTrack[] s_Day = { Elevator, AirportLounge };
        private static readonly MusicTrack[] s_Night = { SneakySnitch };

        /// <summary>The music's level of the slider's: under the menu sounds and the effects.</summary>
        public const float Trim = 0.5f;

        /// <summary>
        /// The level at each place, of Trim. The menu a little above the day, low enough that its
        /// clicks stand out of the music (#3648).
        /// </summary>
        public const float MenuLevel = 0.6f;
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
        private readonly MusicTrack[] m_SourceTracks = new MusicTrack[2];
        private int m_Current;
        private bool m_Crossing;
        private bool m_Changing;
        private float m_ChangeStarted;
        private float m_Level;
        private MusicPlace m_Place;
        private int m_TrackIndex;

        // The watch on the start (#3662).
        private static bool s_Watches = true;
        private System.IDisposable m_FirstPress;
        private bool m_Pressed;
        private float m_WatchUntil = -1f;
        private float m_WatchFrom;
        private float m_WatchTime;
        private AudioDataLoadState m_LoadState = AudioDataLoadState.Unloaded;

        /// <summary>The player of this session; null before the first scene or without the clip.</summary>
        public static Music Instance => s_Instance;

        /// <summary>The level the music glides to now (of Trim, before the slider).</summary>
        public float TargetLevel { get; private set; }

        /// <summary>The level it has reached.</summary>
        public float Level => m_Level;

        /// <summary>Whether two sources are crossing over.</summary>
        public bool IsCrossing => m_Crossing;

        /// <summary>The place the music plays for now (#3646).</summary>
        public MusicPlace Place => m_Place;

        /// <summary>The track playing now - the one coming in while two cross over (#3646).</summary>
        public MusicTrack Playing => m_SourceTracks[m_Crossing ? 1 - m_Current : m_Current];

        /// <summary>The place of the main menu, the counting night or the day (#3646).</summary>
        public static MusicPlace PlaceFor(bool inMenu, bool night) => inMenu ? MusicPlace.Menu : night ? MusicPlace.Night : MusicPlace.Day;

        /// <summary>The tracks of a place, played by turns (#3646).</summary>
        public static MusicTrack[] TracksFor(MusicPlace place) => place == MusicPlace.Menu ? s_Menu : place == MusicPlace.Night ? s_Night : s_Day;

        /// <summary>The track after <paramref name="index"/> of <paramref name="count"/>: the next one, round.</summary>
        public static int NextTrack(int index, int count) => count > 0 ? (index + 1) % count : 0;

        /// <summary>The weight of the track coming in at <paramref name="progress"/> (0..1) of a change; the other has ChangeWeight(1 - progress) - equal power for two different tunes.</summary>
        public static float ChangeWeight(float progress) => Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI * 0.5f);

        /// <summary>
        /// How far the crossing over is (0..1) at <paramref name="time"/> of <paramref name="track"/>;
        /// -1 before it begins, half a Crossfade before the loop's end.
        /// </summary>
        public static float CrossProgress(float time, MusicTrack track)
        {
            float from = track.LoopEnd - Crossfade * 0.5f;
            return time < from ? -1f : Mathf.Clamp01((time - from) / Crossfade);
        }

        /// <summary>When a track hands over to the next of its place (#3646): ChangeSeconds before its clip ends.</summary>
        public static float ChangeAt(MusicTrack track, float clipLength) => Mathf.Min(track.LoopEnd, clipLength - ChangeSeconds - 0.05f);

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
        public static float CrossProgress(float time) => CrossProgress(time, Elevator);

        /// <summary>The time in the tune at LoopStart that matches <paramref name="time"/> at LoopEnd.</summary>
        public static float Wrapped(float time) => Wrapped(time, Elevator);

        /// <summary>The time in <paramref name="track"/> at its loop's start that matches <paramref name="time"/> at its end.</summary>
        public static float Wrapped(float time, MusicTrack track) => time - (track.LoopEnd - track.LoopStart);

        /// <summary>The volume of a source at <paramref name="level"/> and slider factor <paramref name="channel"/>, crossed by <paramref name="weight"/>.</summary>
        public static float SourceVolume(float level, float channel, float weight, float gain = 1f)
        {
            return Mathf.Clamp01(Trim * Mathf.Max(0f, level) * Mathf.Clamp01(weight) * Mathf.Max(0f, channel) * Mathf.Max(0f, gain));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (s_Instance != null || Resources.Load<AudioClip>(ResourceName) == null)
            {
                return;
            }

            var holder = new GameObject("Music");
            DontDestroyOnLoad(holder);
            holder.AddComponent<Music>().Begin();
        }

        private void Begin()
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
                source.volume = 0f;
                source.outputAudioMixerGroup = output;
                m_Sources[i] = source;
            }

            m_Level = 0f;
            TargetLevel = Target(out m_Place);
            m_TrackIndex = 0;
            PlayTrack(m_Sources[0], 0, TracksFor(m_Place)[0], 0f);

            // The first click or key lets the browser play: then the start is looked at (#3662).
            m_FirstPress = InputSystem.onAnyButtonPress.CallOnce(_ =>
            {
                m_Pressed = true;
                Watch();
            });
        }

        /// <summary>Looks in MusicWatch.Seconds whether the playing track really runs (#3662).</summary>
        private void Watch()
        {
            AudioSource current = m_Sources[m_Current];
            if (current == null)
            {
                return;
            }

            m_WatchFrom = Time.unscaledTime;
            m_WatchTime = current.time;
            m_WatchUntil = m_WatchFrom + MusicWatch.Seconds;
        }

        /// <summary>The watch's look (#3662): a track that stands starts again where it stood.</summary>
        private void CheckWatch(AudioSource current)
        {
            AudioDataLoadState load = current.clip != null ? current.clip.loadState : AudioDataLoadState.Unloaded;
            if (load == AudioDataLoadState.Loaded && m_LoadState != AudioDataLoadState.Loaded)
            {
                // The clip has just loaded.
                Watch();
            }

            m_LoadState = load;
            if (m_WatchUntil < 0f || Time.unscaledTime < m_WatchUntil)
            {
                return;
            }

            m_WatchUntil = -1f;
            bool allowed = Application.platform != RuntimePlatform.WebGLPlayer || m_Pressed;
            if (!s_Watches || m_Crossing || !MusicWatch.Stuck(allowed, load == AudioDataLoadState.Loaded, current.isPlaying, m_WatchTime, current.time, Time.unscaledTime - m_WatchFrom))
            {
                return;
            }

            Debug.Log($"{nameof(Music)}: {current.clip.name} stood at {current.time:0.0} s - started again (#3662).", this);
            current.Stop();
            StartClip(current, current.clip, m_WatchTime);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus)
            {
                Watch();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                Watch();
            }
        }

        /// <summary>
        /// Puts <paramref name="track"/> on source <paramref name="index"/> and plays it from <paramref name="time"/>.
        /// The place in the clip is set before Play, never after it: in the browser a clip
        /// started before the first click or key waits for the audio to be allowed, and moving a
        /// waiting clip stops it for good - the source still said it played, at 0:00, and the
        /// main menu stayed silent (#3646).
        /// </summary>
        private void PlayTrack(AudioSource source, int index, MusicTrack track, float time)
        {
            AudioClip clip = Resources.Load<AudioClip>(track.Resource);
            if (clip == null)
            {
                clip = Resources.Load<AudioClip>(ResourceName);
                track = Elevator;
            }

            m_SourceTracks[index] = track;
            StartClip(source, clip, time);
        }

        /// <summary>
        /// <paramref name="clip"/> on <paramref name="source"/>, playing from <paramref name="time"/>:
        /// the place first, then one Play - no Stop, no second call that would touch a start still
        /// waiting in the browser.
        /// </summary>
        public static void StartClip(AudioSource source, AudioClip clip, float time)
        {
            source.clip = clip;
            source.time = StartTime(time, clip != null ? clip.length : 0f);
            source.Play();
        }

        /// <summary>Where a clip of <paramref name="length"/> seconds starts for <paramref name="time"/>: inside the clip, short of its very end.</summary>
        public static float StartTime(float time, float length)
        {
            return Mathf.Clamp(time, 0f, Mathf.Max(0f, length - 0.1f));
        }

        private void Update()
        {
            AudioSource current = m_Sources[m_Current];
            if (current == null)
            {
                return;
            }

            CheckWatch(current);
            TargetLevel = Target(out MusicPlace place);
            m_Level = Glide(m_Level, TargetLevel, Time.unscaledDeltaTime);
            AudioSource next = m_Sources[1 - m_Current];
            MusicTrack playing = m_SourceTracks[m_Current];
            float length = current.clip != null ? current.clip.length : 0f;

            if (!m_Crossing)
            {
                MusicTrack[] tracks = TracksFor(place);
                if (place != m_Place)
                {
                    // Another place: its track comes in from its start.
                    m_Place = place;
                    m_TrackIndex = 0;
                    BeginChange(next, tracks[0]);
                }
                else if (tracks.Length > 1 && (!current.isPlaying || current.time >= ChangeAt(playing, length)))
                {
                    // The day's tracks by turns: at the end of one the next one comes in from its start.
                    m_TrackIndex = NextTrack(m_TrackIndex, tracks.Length);
                    BeginChange(next, tracks[m_TrackIndex]);
                }
                else if (tracks.Length == 1 && (!current.isPlaying || CrossProgress(current.time, playing) >= 0f))
                {
                    // One track: the next source picks up where the playing one is in the tune, at the loop's start.
                    m_Crossing = true;
                    m_Changing = false;
                    PlayTrack(next, 1 - m_Current, playing, current.isPlaying ? Wrapped(current.time, playing) : playing.LoopStart);
                }
            }

            float channel = ChannelFactor();
            if (m_Crossing)
            {
                float progress = m_Changing
                    ? Mathf.Clamp01((Time.unscaledTime - m_ChangeStarted) / ChangeSeconds)
                    : current.isPlaying ? Mathf.Max(0f, CrossProgress(current.time, playing)) : 1f;
                float outgoing = m_Changing ? ChangeWeight(1f - progress) : 1f - progress;
                float incoming = m_Changing ? ChangeWeight(progress) : progress;
                current.volume = SourceVolume(m_Level, channel, outgoing, playing.Gain);
                next.volume = SourceVolume(m_Level, channel, incoming, m_SourceTracks[1 - m_Current].Gain);
                if (progress >= 1f)
                {
                    current.Stop();
                    m_Current = 1 - m_Current;
                    m_Crossing = false;
                    m_Changing = false;
                }
            }
            else
            {
                current.volume = SourceVolume(m_Level, channel, 1f, playing.Gain);
            }
        }

        /// <summary>Another track comes in from its start while the playing one fades out (#3646).</summary>
        private void BeginChange(AudioSource next, MusicTrack track)
        {
            PlayTrack(next, 1 - m_Current, track, 0f);
            next.volume = 0f;
            m_Crossing = true;
            m_Changing = true;
            m_ChangeStarted = Time.unscaledTime;
        }

        private void OnDestroy()
        {
            m_FirstPress?.Dispose();
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        /// <summary>The level of the place the player is at now, and the place.</summary>
        private static float Target(out MusicPlace place)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsInMainMenu)
            {
                place = MusicPlace.Menu;
                return MenuLevel;
            }

            TimeSystem.ScheduledWindow voting = manager.Schedule.Voting;
            TimeSystem.GameClock clock = manager.Schedule.Clock;
            bool night = voting != null && Boards.NightBoard.ShowsNight(voting.IsOpen, clock != null ? clock.ElapsedMinutes : 0f, voting.EndMinute);
            place = PlaceFor(false, night);
            return LevelFor(false, night);
        }

        /// <summary>1 where the mixer carries the slider; the music slider where the sources skip the mixer (WebGL).</summary>
        private static float ChannelFactor() => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Music);
    }
}
