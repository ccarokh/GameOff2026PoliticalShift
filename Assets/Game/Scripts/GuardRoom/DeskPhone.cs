using Gibberish;
using Interaction;
using Player;
using SecurityCameras;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.GuardRoom
{
    /**
     * The easter egg phone on the console desk of the guard room (#3498). Now and then
     * (DeskPhoneState: a random pause of real time) it rings for a few seconds - the
     * message LED blinks, the display lights up, a soft ring - and only then it can be
     * picked up ("[E] Pick up"). Picked up, the handset lifts, a click and a dial tone,
     * and a caller talks in gibberish like the voters, with a subtitle: one of a few
     * silly calls, the candidates' names from the GameSettings filled in, German and
     * English through the Interaction table. One pick-up per call; quiet in the pause
     * menu and once the day is over.
     *
     * The permanent BlinkingLight of the LED (from the guard room) is switched off -
     * the LED only blinks while the phone rings. The ring is a recording of a real phone
     * (Ring Sound, #3593), looped while it rings; without it, and for the pick-up, the
     * sounds are made in code. They go to the SFX group of the mixer like the voices.
     *
     * The call texts may hold {red} and {blue} for the candidates' names.
     */
    public class DeskPhone : Interactable
    {
        private const string MixerGroup = "SFX";
        private const int SampleRate = 44100;
        private const int SubtitleSortingOrder = 55;

        [Header("Calls")]
        [Tooltip("Seconds the phone rings before it gives up (real time).")]
        [SerializeField, Min(0.5f)]
        private float m_RingSeconds = DeskPhoneState.DefaultRingSeconds;

        [Tooltip("Shortest and longest pause between two calls (seconds of real time).")]
        [SerializeField]
        private Vector2 m_PauseSeconds = new(DeskPhoneState.DefaultMinPause, DeskPhoneState.DefaultMaxPause);

        [Tooltip("The calls, one is picked at random. {red} and {blue} become the candidates' names.")]
        [SerializeField]
        private LocalizedString[] m_Calls = new LocalizedString[0];

        [Tooltip("Who talks, in front of the subtitle (\"Caller\").")]
        [SerializeField]
        private LocalizedString m_CallerLabel = new(DefaultTable, "phone_caller");

        [Header("Look")]
        [SerializeField]
        private Renderer m_Led;

        [SerializeField]
        private Renderer m_Display;

        [SerializeField]
        private Transform m_Handset;

        [Tooltip("The permanent blinking of the LED - switched off, the LED blinks only while ringing.")]
        [SerializeField]
        private BlinkingLight m_PermanentBlink;

        [Tooltip("Seconds of one on/off cycle of the LED while ringing.")]
        [SerializeField, Min(0.05f)]
        private float m_BlinkPeriod = 0.5f;

        [Tooltip("Colour of the display while ringing.")]
        [SerializeField]
        private Color m_DisplayRingColor = new(0.55f, 1f, 0.6f);

        [Header("Sound")]
        [Tooltip("One ring and the pause after it, looped while the phone rings (#3593). Empty = a ring made in code.")]
        [SerializeField]
        private AudioClip m_RingSound;

        [Tooltip("Volume of the ring (soft).")]
        [SerializeField, Range(0f, 1f)]
        private float m_RingVolume = 0.25f;

        [Tooltip("From this distance (m) on the ring can't be heard.")]
        [SerializeField, Min(1f)]
        private float m_RingMaxDistance = 14f;

        [Tooltip("Seconds the subtitle stays after the caller is done.")]
        [SerializeField, Min(0f)]
        private float m_SubtitleHold = 2f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private DeskPhoneState m_State;
        private string[] m_CallTexts = new string[0];
        private LocalizedString.ChangeHandler[] m_CallHandlers = new LocalizedString.ChangeHandler[0];
        private string m_CallerText = string.Empty;
        private GibberishSpeaker m_Speaker;
        private AudioSource m_RingSource;
        private AudioSource m_ClickSource;
        private AudioClip m_RingClip;
        private AudioClip m_PickUpClip;
        private MaterialPropertyBlock m_DisplayBlock;
        private Color m_DisplayColor = Color.black;
        private Vector3 m_HandsetPosition;
        private Quaternion m_HandsetRotation;
        private Canvas m_Subtitle;
        private Text m_SubtitleText;
        private float m_SubtitleLeft;
        private float m_SpeakIn;
        private string m_PendingLine;

        /// <summary>The recorded ring (#3593), null if the ring is made in code.</summary>
        public AudioClip RingSound => m_RingSound;

                /// <summary>The rules behind it (for tests and debugging).</summary>
        public DeskPhoneState State => m_State;

        /// <summary>The line of the running call as shown in the subtitle, empty when nobody talks.</summary>
        public string CurrentSubtitle => m_Subtitle != null && m_Subtitle.enabled ? m_SubtitleText.text : string.Empty;

        #region Unity Event Functions

        private void Awake()
        {
            m_State = new DeskPhoneState(m_RingSeconds, m_PauseSeconds.x, m_PauseSeconds.y, () => Random.value);
            m_State.StartedRinging += OnStartedRinging;
            m_State.StoppedRinging += OnStoppedRinging;

            if (m_PermanentBlink != null)
            {
                m_PermanentBlink.enabled = false;
            }

            if (m_Handset != null)
            {
                m_HandsetPosition = m_Handset.localPosition;
                m_HandsetRotation = m_Handset.localRotation;
            }

            if (m_Display != null && m_Display.sharedMaterial != null)
            {
                m_DisplayColor = m_Display.sharedMaterial.HasProperty(BaseColorId)
                    ? m_Display.sharedMaterial.GetColor(BaseColorId)
                    : m_Display.sharedMaterial.color;
            }

            BuildSound();
            BuildSubtitle();
            ShowRinging(false);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            m_CallTexts = new string[m_Calls.Length];
            m_CallHandlers = new LocalizedString.ChangeHandler[m_Calls.Length];
            for (int i = 0; i < m_Calls.Length; i++)
            {
                int index = i;
                if (m_Calls[i] != null && !m_Calls[i].IsEmpty)
                {
                    m_CallHandlers[i] = text => m_CallTexts[index] = text ?? string.Empty;
                    m_Calls[i].StringChanged += m_CallHandlers[i];
                }
            }

            if (m_CallerLabel != null && !m_CallerLabel.IsEmpty)
            {
                m_CallerLabel.StringChanged += OnCallerLabelChanged;
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            for (int i = 0; i < m_Calls.Length && i < m_CallHandlers.Length; i++)
            {
                if (m_Calls[i] != null && m_CallHandlers[i] != null)
                {
                    m_Calls[i].StringChanged -= m_CallHandlers[i];
                }
            }

            if (m_CallerLabel != null)
            {
                m_CallerLabel.StringChanged -= OnCallerLabelChanged;
            }
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.StartedRinging -= OnStartedRinging;
                m_State.StoppedRinging -= OnStoppedRinging;
            }

            if (m_Subtitle != null)
            {
                Destroy(m_Subtitle.gameObject);
            }

            if (m_RingClip != null)
            {
                Destroy(m_RingClip);
            }

            if (m_PickUpClip != null)
            {
                Destroy(m_PickUpClip);
            }
        }

        private void Update()
        {
            bool quiet = IsQuiet;
            m_State.Tick(Time.unscaledDeltaTime, quiet);

            if (m_State.Phase == DeskPhonePhase.Ringing)
            {
                if (m_Led != null)
                {
                    m_Led.enabled = BlinkingLight.IsOn(m_State.RingingFor, m_BlinkPeriod, 0.5f, 0f);
                }
            }
            else if (m_State.Phase == DeskPhonePhase.Talking)
            {
                UpdateCall(quiet);
            }
        }

        #endregion

        #region Interactable

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && m_State != null && m_State.CanPickUp && !IsQuiet;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            PickUp();
        }

        #endregion

        #region Public Methods

        /// <summary>Picks up a ringing phone (what [E] does). False if it isn't ringing.</summary>
        public bool PickUp()
        {
            int call = m_State.PickUp(m_Calls.Length);
            if (call < 0)
            {
                return false;
            }

            ShowRinging(false);
            m_RingSource.Stop();
            m_ClickSource.PlayOneShot(m_PickUpClip, Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx));
            LiftHandset(true);

            m_PendingLine = FillIn(call >= 0 && call < m_CallTexts.Length ? m_CallTexts[call] : string.Empty);
            m_Speaker.Voice = GibberishVoice.FromSeed(7919 * (call + 1));
            // The caller starts after the click and the dial tone.
            m_SpeakIn = m_PickUpClip.length * 0.8f;
            m_SubtitleLeft = float.PositiveInfinity;
            return true;
        }

        /// <summary>Rings right away (debugging and tests).</summary>
        public void RingNow()
        {
            m_State.RingNow();
        }

        /// <summary>Puts {red} and {blue} as the candidates' names into <paramref name="text"/>.</summary>
        public static string FillIn(string text, string red, string blue)
        {
            return (text ?? string.Empty).Replace("{red}", red ?? string.Empty).Replace("{blue}", blue ?? string.Empty);
        }

        #endregion

        #region Private Methods

        private static bool IsQuiet
        {
            get
            {
                GameManager manager = GameManager.Instance;
                // Also before the player punches in (#3532): the clock stands, the game does not.
                return Time.timeScale <= 0f || (manager != null && (manager.IsPaused || manager.Clock.IsFinished || manager.IsClockHeld));
            }
        }

        private static string FillIn(string text)
        {
            return FillIn(text, GameManager.CandidateNameOf(Party.Red), GameManager.CandidateNameOf(Party.Blue));
        }

        private void OnCallerLabelChanged(string text)
        {
            m_CallerText = text ?? string.Empty;
        }

        private void OnStartedRinging()
        {
            ShowRinging(true);
            m_RingSource.volume = m_RingVolume * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);
            m_RingSource.Play();
        }

        private void OnStoppedRinging()
        {
            ShowRinging(false);
            m_RingSource.Stop();
        }

        private void UpdateCall(bool quiet)
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.Clock.IsFinished)
            {
                // The day is over: hang up.
                EndCall();
                return;
            }

            if (quiet)
            {
                return;
            }

            float seconds = Time.unscaledDeltaTime;
            if (m_PendingLine != null)
            {
                m_SpeakIn -= seconds;
                if (m_SpeakIn > 0f)
                {
                    return;
                }

                string line = m_PendingLine;
                m_PendingLine = null;
                m_Speaker.Speak(line, GibberishMood.Neutral);
                ShowSubtitle(line);
                return;
            }

            if (m_Speaker.IsSpeaking)
            {
                return;
            }

            if (float.IsPositiveInfinity(m_SubtitleLeft))
            {
                // Done talking: the subtitle stays a moment longer, at least as long as reading takes.
                m_SubtitleLeft = m_SubtitleHold;
            }

            m_SubtitleLeft -= seconds;
            if (m_SubtitleLeft <= 0f)
            {
                EndCall();
            }
        }

        private void EndCall()
        {
            m_Speaker.Stop();
            m_PendingLine = null;
            if (m_Subtitle != null)
            {
                m_Subtitle.enabled = false;
            }

            LiftHandset(false);
            m_State.CallFinished();
        }

        private void ShowRinging(bool ringing)
        {
            if (m_Led != null)
            {
                m_Led.enabled = ringing;
            }

            if (m_Display != null)
            {
                m_DisplayBlock ??= new MaterialPropertyBlock();
                m_Display.GetPropertyBlock(m_DisplayBlock);
                Color color = ringing ? m_DisplayRingColor : m_DisplayColor;
                m_DisplayBlock.SetColor(BaseColorId, color);
                m_DisplayBlock.SetColor(EmissionColorId, ringing ? m_DisplayRingColor * 1.5f : Color.black);
                m_Display.SetPropertyBlock(m_DisplayBlock);
            }
        }

        private void LiftHandset(bool lifted)
        {
            if (m_Handset == null)
            {
                return;
            }

            m_Handset.localPosition = m_HandsetPosition + (lifted ? new Vector3(0f, 0.07f, 0f) : Vector3.zero);
            m_Handset.localRotation = lifted ? m_HandsetRotation * Quaternion.Euler(0f, 0f, 25f) : m_HandsetRotation;
        }

        private void ShowSubtitle(string line)
        {
            if (m_Subtitle == null)
            {
                return;
            }

            string caller = string.IsNullOrEmpty(m_CallerText) ? string.Empty : $"<color=#E8C050>{m_CallerText}:</color> ";
            m_SubtitleText.text = caller + line;
            m_Subtitle.enabled = true;
        }

        private void BuildSound()
        {
            AudioMixerGroup output = FindOutput();

            var voice = new GameObject("Caller Voice");
            voice.transform.SetParent(m_Handset != null ? m_Handset : transform, false);
            m_Speaker = voice.AddComponent<GibberishSpeaker>();
            m_Speaker.Output = output;
            m_Speaker.VolumeScale = SfxFactor;
            m_Speaker.MaxDistance = 6f;

            m_RingClip = m_RingSound == null ? CreateRingClip() : null;
            m_PickUpClip = CreatePickUpClip();

            m_RingSource = CreateSource("Ring", output, m_RingVolume, true);
            m_RingSource.clip = m_RingSound != null ? m_RingSound : m_RingClip;
            m_ClickSource = CreateSource("Pick Up", output, 0.5f, false);
        }

        private AudioSource CreateSource(string sourceName, AudioMixerGroup output, float volume, bool loop)
        {
            var source = new GameObject(sourceName).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = m_RingMaxDistance;
            source.outputAudioMixerGroup = output;
            return source;
        }

        /// <summary>A soft electronic ring: 0.8 s of a quick two-tone warble, then 1.4 s of silence.</summary>
        private static AudioClip CreateRingClip()
        {
            int length = (int)(SampleRate * 2.2f);
            int ringing = (int)(SampleRate * 0.8f);
            var data = new float[length];
            double phase = 0;
            for (int i = 0; i < ringing; i++)
            {
                float t = (float)i / SampleRate;
                // Switch between two tones 25 times a second, like an old desk phone.
                double frequency = ((int)(t * 25f) % 2 == 0) ? 850.0 : 1050.0;
                phase += 2.0 * Mathf.PI * frequency / SampleRate;
                float envelope = Mathf.Min(1f, t / 0.02f) * Mathf.Min(1f, (0.8f - t) / 0.03f);
                data[i] = (float)System.Math.Sin(phase) * 0.35f * envelope;
            }

            var clip = AudioClip.Create("Desk Phone Ring", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>The handset lifted: a short click, then half a second of dial tone.</summary>
        private static AudioClip CreatePickUpClip()
        {
            int click = (int)(SampleRate * 0.03f);
            int gap = (int)(SampleRate * 0.12f);
            int tone = (int)(SampleRate * 0.5f);
            var data = new float[click + gap + tone];
            var random = new System.Random(3498);
            for (int i = 0; i < click; i++)
            {
                float fade = 1f - (float)i / click;
                data[i] = (float)(random.NextDouble() * 2.0 - 1.0) * 0.6f * fade;
            }

            for (int i = 0; i < tone; i++)
            {
                float t = (float)i / SampleRate;
                float envelope = Mathf.Min(1f, t / 0.01f) * Mathf.Min(1f, (0.5f - t) / 0.05f);
                data[click + gap + i] = Mathf.Sin(2f * Mathf.PI * 425f * t) * 0.25f * envelope;
            }

            var clip = AudioClip.Create("Desk Phone Pick Up", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>1 into the mixer; the SFX slider where the sources skip it (WebGL, #3616).</summary>
        private static float SfxFactor() => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);

        /// <summary>The SFX group of the settings' mixer; null if there is none, and always in WebGL (#3508).</summary>
        private static AudioMixerGroup FindOutput()
        {
            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            return settings != null ? settings.FindOutput(MixerGroup) : null;
        }

        private void BuildSubtitle()
        {
            var canvasObject = new GameObject("Desk Phone Subtitle", typeof(Canvas));
            m_Subtitle = canvasObject.GetComponent<Canvas>();
            m_Subtitle.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Subtitle.sortingOrder = SubtitleSortingOrder;
            UiScaling.UiScale.Apply(m_Subtitle);

            var box = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(canvasObject.transform, false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0f, 150f);
            box.sizeDelta = new Vector2(1300f, 120f);
            var background = box.GetComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.65f);
            background.raycastTarget = false;

            m_SubtitleText = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            RectTransform text = m_SubtitleText.rectTransform;
            text.SetParent(box, false);
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(28f, 12f);
            text.offsetMax = new Vector2(-28f, -12f);

            PoliticalShift.Hud.HudSettings hud = GameManager.Instance != null ? GameManager.Instance.HudSettings : null;
            m_SubtitleText.font = hud != null && hud.Font != null ? hud.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_SubtitleText.fontSize = 32;
            m_SubtitleText.color = Color.white;
            m_SubtitleText.alignment = TextAnchor.MiddleCenter;
            m_SubtitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            m_SubtitleText.verticalOverflow = VerticalWrapMode.Truncate;
            m_SubtitleText.resizeTextForBestFit = true;
            m_SubtitleText.resizeTextMinSize = 20;
            m_SubtitleText.resizeTextMaxSize = 32;
            m_SubtitleText.supportRichText = true;
            m_SubtitleText.raycastTarget = false;
            m_Subtitle.enabled = false;
        }

        #endregion
    }
}
