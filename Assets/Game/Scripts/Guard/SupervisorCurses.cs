using System;
using Gibberish;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Guard
{
    /// <summary>When and what the supervisor curses while he cleans up (#3614). Pure C#: tested in SupervisorCursesTests.</summary>
    public static class SupervisorCurseRules
    {
        /// <summary>The lines in the "Hud" table: supervisor_curse_01 … _07.</summary>
        public const int LineCount = 7;

        /// <summary>The key of the speaker's name in front of the subtitle.</summary>
        public const string SpeakerKey = "supervisor_curse_speaker";

        /// <summary>Seconds (game speed) after he gets to the mess until the first curse.</summary>
        public const float FirstDelayMin = 0.8f;
        public const float FirstDelayMax = 2f;

        /// <summary>Seconds (game speed) between two curses, from the start of one to the next.</summary>
        public const float GapMin = 3f;
        public const float GapMax = 6.5f;

        /// <summary>Seconds the subtitle stays after he has said the line.</summary>
        public const float SubtitleLinger = 1.2f;

        /// <summary>How close (m) the player reads his curses (#3614): the room he is in, not the corridor outside. GuardDaySettings.CurseSubtitleRadius.</summary>
        public const float DefaultSubtitleRadius = 9f;

        /// <summary>How he says it: lower, fast and loud.</summary>
        public const GibberishMood Mood = GibberishMood.Angry;

        /// <summary>His voice: deeper than any voter's (GibberishVoice.MinPitch), gruff and a little rough.</summary>
        public static GibberishVoice Voice => new() { Pitch = 0.6f, LettersPerSecond = 14f, Jitter = 1.4f, Volume = 1f };

        /// <summary>The key of line <paramref name="index"/> (0-based).</summary>
        public static string LineKey(int index) => $"supervisor_curse_{index + 1:00}";

        /// <summary>The first curse by <paramref name="roll"/> (0..1).</summary>
        public static float FirstDelay(double roll) => Lerp(FirstDelayMin, FirstDelayMax, roll);

        /// <summary>The time to the next curse by <paramref name="roll"/> (0..1): never in a steady beat.</summary>
        public static float Gap(double roll) => Lerp(GapMin, GapMax, roll);

        /// <summary>The next line: any but the one before (-1 = none yet).</summary>
        public static int NextLine(int previous, double roll) => Tools.HammerSqueak.NextIndex(LineCount, previous, roll);

        /// <summary>
        /// Whether the player reads him (#3614): within <paramref name="radius"/> of him
        /// (<paramref name="distance"/> to the ear) and with nothing of the building between -
        /// no wall, no closed door. His voice carries further; the subtitle doesn't.
        /// </summary>
        public static bool InEarshot(float distance, float radius, bool behindWall)
        {
            return distance <= radius && !behindWall;
        }

        /// <summary>
        /// Whether the player still follows the line he is saying: he was in earshot as it began
        /// and has been ever since (<paramref name="followed"/>), and is now. Who comes into
        /// earshot in the middle of a line reads the next one, not the rest of this.
        /// </summary>
        public static bool FollowsLine(bool followed, bool inEarshot) => followed && inEarshot;

        /// <summary>
        /// Whether the subtitle shows: while he says a line or shortly after, and only to a player
        /// who follows it (FollowsLine) - out of earshot it goes at once.
        /// </summary>
        public static bool ShowsSubtitle(bool saying, float sinceLine, bool follows)
        {
            return (saying || sinceLine <= SubtitleLinger) && follows;
        }

        /// <summary>
        /// Whether his own face is left to the curses: not while his sight shows that he sees the
        /// player or was alarmed (GuardSight writes the stern face then).
        /// </summary>
        public static bool OwnsFace(bool seesPlayer, bool alarmed) => !seesPlayer && !alarmed;

        /// <summary>The effects round his head: steam while he curses, the vein and the rolled eyes in between.</summary>
        public static FaceEffects EffectsFor(bool cursing, FaceEffects annoyed)
        {
            return cursing ? FaceEffects.Vein | FaceEffects.Steam : annoyed;
        }

        private static float Lerp(float from, float to, double roll) => Mathf.Lerp(from, to, (float)Math.Min(Math.Max(roll, 0.0), 1.0));
    }

    /**
     * The election supervisor curses while he cleans up a distraction (#3614) - the egg in the
     * microwave (#3567): now and then, never in a steady beat, a short, grumpy line in gibberish
     * in a deep, gruff voice of his own (GibberishSpeaker), an annoyed face with it (the vein and
     * rolled eyes, steam while he curses). The lines are harmless and silly, from the "Hud"
     * table; a player in earshot reads them as a subtitle - within GuardDaySettings'
     * CurseSubtitleRadius of him and with no wall between, from the line on he first hears.
     *
     * The voice is 3D at his head, into the SFX group like every effect (in WebGL scaled by the
     * SFX slider, AudioChannels, #3616), and quieter and duller behind a wall (SfxOcclusion,
     * checked as each line starts). He curses the mess, not the player: nothing here looks for
     * the player, and he still hears nothing on his errand.
     *
     * While his sight shows that he sees the player (GuardSight) the face is the sight's. Added
     * by the supervisor next to his GuardDistraction.
     */
    public class SupervisorCurses : MonoBehaviour
    {
        /// <summary>The height of his mouth (m).</summary>
        private const float MouthHeight = 1.65f;

        /// <summary>Over the phone's subtitle (DeskPhone, 55), under the pause menu.</summary>
        private const int SubtitleSortingOrder = 56;

        private const string MixerGroup = "SFX";

        private readonly System.Random m_Random = new();
        private GuardDistraction m_Distraction;
        private GuardSight m_Sight;
        private CharacterFace m_Face;
        private ExpressionPreset m_Annoyed;
        private GibberishSpeaker m_Speaker;
        private HudTexts m_Texts;
        private Canvas m_Subtitle;
        private Text m_SubtitleText;
        private string m_Line = string.Empty;
        private bool m_Follows;
        private float m_SubtitleRadius = SupervisorCurseRules.DefaultSubtitleRadius;
        private int m_LastLine = -1;
        private bool m_Busy;
        private float m_Next;
        private float m_SinceLine = float.MaxValue;
        private float m_WallFactor = 1f;
        private float m_Cutoff = Sounds.SfxOcclusion.OpenCutoff;
        private bool m_FaceShown;
        private bool m_FaceCursing;

        /// <summary>He started a line: its index (0-based) and its text.</summary>
        public static event Action<SupervisorCurses, int, string> Cursed;

        /// <summary>The voice (tests and probes).</summary>
        public GibberishSpeaker Speaker => m_Speaker;

        /// <summary>The subtitle on screen now, empty if none.</summary>
        public string CurrentSubtitle => m_Subtitle != null && m_Subtitle.enabled ? m_SubtitleText.text : string.Empty;

        /// <summary>Whether he is at it - cleaning up and cursing now and then.</summary>
        public bool IsCursing => m_Busy;

        public static SupervisorCurses Apply(ElectionSupervisor supervisor)
        {
            if (!supervisor.TryGetComponent(out SupervisorCurses curses))
            {
                curses = supervisor.gameObject.AddComponent<SupervisorCurses>();
            }

            return curses;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cursed = null;
        }

        private void Awake()
        {
            var voice = new GameObject("Curse Voice");
            voice.transform.SetParent(transform, false);
            voice.transform.localPosition = new Vector3(0f, MouthHeight, 0f);
            m_Speaker = voice.AddComponent<GibberishSpeaker>();
            m_Speaker.Voice = SupervisorCurseRules.Voice;
            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            m_Speaker.Output = settings != null ? settings.FindOutput(MixerGroup) : null;
            m_Speaker.VolumeScale = () => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx) * m_WallFactor;
            m_Texts = new HudTexts();
        }

        private void Start()
        {
            m_Distraction = GetComponent<GuardDistraction>();
            if (TryGetComponent(out ElectionSupervisor supervisor))
            {
                m_Sight = supervisor.Sight;
                if (supervisor.DaySettings != null)
                {
                    m_SubtitleRadius = supervisor.DaySettings.CurseSubtitleRadius;
                }
            }

            CharacterAppearance appearance = GetComponentInChildren<CharacterAppearance>();
            m_Face = appearance != null ? appearance.Face : null;
            ExpressionLibrary library = appearance != null && appearance.Catalog != null ? appearance.Catalog.Expressions : null;
            m_Annoyed = library != null ? library.Get(Expression.Annoyed) : null;
            if (m_Annoyed == null)
            {
                m_Annoyed = ScriptableObject.CreateInstance<ExpressionPreset>();
                ExpressionDefaults.Apply(m_Annoyed, Expression.Annoyed);
                m_Annoyed.hideFlags = HideFlags.DontSave;
            }
        }

        private void OnDestroy()
        {
            m_Texts?.Dispose();
            if (m_Subtitle != null)
            {
                Destroy(m_Subtitle.gameObject);
            }
        }

        private void Update()
        {
            bool busy = m_Distraction != null && m_Distraction.IsBusy;
            if (!busy)
            {
                if (m_Busy)
                {
                    Stop();
                }

                return;
            }

            if (!m_Busy)
            {
                m_Busy = true;
                m_FaceShown = false;
                m_Next = SupervisorCurseRules.FirstDelay(m_Random.NextDouble());
            }

            m_Next -= Time.deltaTime;
            if (m_Next <= 0f)
            {
                Curse();
                m_Next = SupervisorCurseRules.Gap(m_Random.NextDouble());
            }

            m_SinceLine += Time.deltaTime;
            UpdateFilter();
            UpdateFace();
            UpdateSubtitle();
        }

        /// <summary>A line: picked, checked for walls, said.</summary>
        private void Curse()
        {
            int index = SupervisorCurseRules.NextLine(m_LastLine, m_Random.NextDouble());
            string line = index >= 0 ? m_Texts.Get(SupervisorCurseRules.LineKey(index)) : string.Empty;
            if (string.IsNullOrEmpty(line))
            {
                // The table isn't loaded yet: the next one.
                return;
            }

            m_LastLine = index;
            m_Line = line;
            m_SinceLine = 0f;

            // Only who hears him as the line begins reads it (#3614).
            m_Follows = InEarshot();

            // Quieter and duller behind a wall, checked as the line starts (#3593).
            bool behindWall = Sounds.SfxOcclusion.BehindWall(m_Speaker.transform.position);
            m_WallFactor = Sounds.SfxOcclusion.VolumeFactor(behindWall);
            m_Cutoff = Sounds.SfxOcclusion.Cutoff(behindWall);
            m_Speaker.Speak(line, SupervisorCurseRules.Mood);
            Cursed?.Invoke(this, index, line);
        }

        /// <summary>Done: the voice stops, the subtitle goes, the face calms down.</summary>
        private void Stop()
        {
            m_Busy = false;
            m_Speaker.Stop();
            m_SinceLine = float.MaxValue;
            if (m_Subtitle != null)
            {
                m_Subtitle.enabled = false;
            }

            if (m_Face != null && m_FaceShown && OwnsFace())
            {
                m_Face.Show(FaceParams.Neutral, EyeShape.Normal, FaceEffects.None, false);
            }

            m_FaceShown = false;
        }

        /// <summary>
        /// Duller behind a wall where filters work (not in WebGL): a filter needs a source on its
        /// object, and the speaker makes its sources with the first letter - so it comes then.
        /// </summary>
        private void UpdateFilter()
        {
            if (!Sounds.SfxOcclusion.UsesFilter || !m_Speaker.TryGetComponent(out AudioSource _))
            {
                return;
            }

            if (!m_Speaker.TryGetComponent(out AudioLowPassFilter filter))
            {
                filter = m_Speaker.gameObject.AddComponent<AudioLowPassFilter>();
            }

            filter.cutoffFrequency = m_Cutoff;
        }

        private bool OwnsFace()
        {
            return m_Sight == null || SupervisorCurseRules.OwnsFace(m_Sight.SeesPlayer, m_Sight.IsAlarmed);
        }

        /// <summary>The annoyed face, steaming while he curses - only on a change, and never over his sight's.</summary>
        private void UpdateFace()
        {
            if (m_Face == null || m_Annoyed == null)
            {
                return;
            }

            if (!OwnsFace())
            {
                // The sight shows its face; ours comes back once it is done.
                m_FaceShown = false;
                return;
            }

            bool cursing = m_Speaker.IsSpeaking;
            if (m_FaceShown && cursing == m_FaceCursing)
            {
                return;
            }

            m_FaceShown = true;
            m_FaceCursing = cursing;
            m_Face.Show(m_Annoyed.Face, m_Annoyed.Eyes, SupervisorCurseRules.EffectsFor(cursing, m_Annoyed.Effects), false);
        }

        /// <summary>The player is close enough to read him, with no wall between (#3614).</summary>
        private bool InEarshot()
        {
            Transform ear = Sounds.SfxOcclusion.Ear;
            if (ear == null)
            {
                return false;
            }

            Vector3 mouth = m_Speaker.transform.position;
            float distance = Vector3.Distance(ear.position, mouth);
            return SupervisorCurseRules.InEarshot(distance, m_SubtitleRadius,
                distance <= m_SubtitleRadius && Sounds.SfxOcclusion.Blocked(mouth, ear.position));
        }

        private void UpdateSubtitle()
        {
            // Out of earshot the line is gone for him; the next one he hears comes again.
            m_Follows = SupervisorCurseRules.FollowsLine(m_Follows, InEarshot());
            bool show = SupervisorCurseRules.ShowsSubtitle(m_Speaker.IsSpeaking, m_SinceLine, m_Follows);
            if (!show)
            {
                if (m_Subtitle != null)
                {
                    m_Subtitle.enabled = false;
                }

                return;
            }

            if (m_Subtitle == null)
            {
                BuildSubtitle();
            }

            string speaker = m_Texts.Get(SupervisorCurseRules.SpeakerKey);
            m_SubtitleText.text = (string.IsNullOrEmpty(speaker) ? string.Empty : $"<color=#E8C050>{speaker}:</color> ") + m_Line;
            m_Subtitle.enabled = true;
        }

        /// <summary>A bar of text low on the screen, as the phone's caller has (DeskPhone) - a little higher, so both fit.</summary>
        private void BuildSubtitle()
        {
            var canvasObject = new GameObject("Supervisor Curse Subtitle", typeof(Canvas));
            m_Subtitle = canvasObject.GetComponent<Canvas>();
            m_Subtitle.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Subtitle.sortingOrder = SubtitleSortingOrder;
            UiScaling.UiScale.Apply(m_Subtitle);

            var box = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(canvasObject.transform, false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0f, 290f);
            box.sizeDelta = new Vector2(1100f, 90f);
            var background = box.GetComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.65f);
            background.raycastTarget = false;

            m_SubtitleText = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            RectTransform text = m_SubtitleText.rectTransform;
            text.SetParent(box, false);
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(24f, 10f);
            text.offsetMax = new Vector2(-24f, -10f);

            HudSettings hud = GameManager.Instance != null ? GameManager.Instance.HudSettings : null;
            m_SubtitleText.font = hud != null && hud.Font != null ? hud.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_SubtitleText.fontSize = 30;
            m_SubtitleText.color = Color.white;
            m_SubtitleText.alignment = TextAnchor.MiddleCenter;
            m_SubtitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_SubtitleText.verticalOverflow = VerticalWrapMode.Truncate;
            m_SubtitleText.resizeTextForBestFit = true;
            m_SubtitleText.resizeTextMinSize = 20;
            m_SubtitleText.resizeTextMaxSize = 30;
            m_SubtitleText.supportRichText = true;
            m_SubtitleText.raycastTarget = false;
            m_Subtitle.enabled = false;
        }
    }
}
