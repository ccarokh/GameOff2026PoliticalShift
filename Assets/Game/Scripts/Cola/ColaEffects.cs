using Hud;
using Player;
using PoliticalShift.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Cola
{
    /**
     * The can of cola the player has drunk, at work in the level (#3571, rules in ColaRules):
     * - Speed boost: faster walking (GameManager.ApplyUpgrades reads MoveSpeedFactor) and a
     *   shorter cooldown between swings and punches (PlayerWeapons.CooldownFactor).
     * - Unnoticed / Hiccups: every guard's view shrinks / grows (GuardSight.ViewScale - the fan on
     *   the floor shows it) and the suspicion rises slower / faster (SuspicionState.Rate). The
     *   hiccups are heard now and then.
     * - Slow motion: the clock turns slower (ClockTempo); the people and everything that runs on
     *   real time run on as usual - the player wins real time in the day.
     * - Sugar crash: clearly slower walking.
     * - Spiked: the view sways (ColaSway on the player's camera) and the letters on the ballots
     *   swim (BallotLayout.TextFilter) - in the booth and at the counting table.
     * The HUD line (bottom left) names the effect with the time left; it is the first the
     * player learns of it.
     *
     * One per level, made by the first can (Instance); it goes with the level, and with it
     * whatever the can still does.
     */
    public class ColaEffects : MonoBehaviour
    {
        private const string ClockSource = "cola";
        private const int SortingOrder = 44;

        private static ColaEffects s_Instance;

        private readonly ColaState m_State = new();
        private ColaSettings m_Settings;
        private ColaFlavor m_Flavor;
        private PlayerController m_Player;
        private ColaSway m_Sway;
        private AudioSource m_Audio;
        private AudioClip m_Hic;
        private float m_NextHic;
        private int m_Seed;

        private HudTexts m_Texts;
        private CanvasGroup m_Root;
        private Text m_Line;

        /// <summary>The effects of the level, null before the first can.</summary>
        public static ColaEffects Instance => s_Instance;

        /// <summary>The walking speed factor of the can at work (1 without one).</summary>
        public static float MoveSpeedFactor => s_Instance != null && s_Instance.m_State.IsActive
            ? s_Instance.m_Settings.MoveSpeedOf(s_Instance.m_State.Effect)
            : 1f;

        /// <summary>What the player has in him right now.</summary>
        public ColaState State => m_State;

        /// <summary>The colour of the last can.</summary>
        public ColaFlavor Flavor => m_Flavor;

        /// <summary>The effects of this level, made if missing.</summary>
        public static ColaEffects GetOrCreate()
        {
            if (s_Instance == null)
            {
                s_Instance = new GameObject("Cola Effects").AddComponent<ColaEffects>();
            }

            return s_Instance;
        }

        /// <summary>
        /// The player drinks a can of <paramref name="flavor"/>: its effect is rolled from the pool
        /// with that colour's weights (<paramref name="roll"/> 0..1) and replaces whatever ran.
        /// Returns the effect.
        /// </summary>
        public ColaEffect Drink(ColaFlavor flavor, ColaSettings settings, float roll)
        {
            m_Settings = settings != null ? settings : ColaSettings.CreateDefault();
            m_Flavor = flavor;
            ColaEffect effect = ColaRules.Pick(m_Settings.WeightsOf(flavor), roll);
            m_Seed = Random.Range(1, int.MaxValue);
            m_State.Drink(effect, m_Settings.SecondsOf(effect));
            m_NextHic = 0.6f;
            return effect;
        }

        private void Awake()
        {
            s_Instance = this;
            m_State.Changed += Apply;
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0f;

            // Into the SFX group like every effect, so the slider applies; in WebGL the source carries it (#3616).
            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            m_Audio.outputAudioMixerGroup = settings != null ? settings.FindOutput("SFX") : null;
            m_Hic = MakeHic();
            BuildHud();
        }

        private void OnDestroy()
        {
            m_State.Changed -= Apply;
            m_State.Clear();
            Restore();
            m_Texts?.Dispose();
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        private void Update()
        {
            m_State.Tick(Time.deltaTime);

            // The player is made anew after a knock-out: the can keeps working on the new one.
            GameManager manager = GameManager.Instance;
            PlayerController player = manager != null ? manager.Player : null;
            if (player != m_Player)
            {
                m_Player = player;
                Apply();
            }

            if (m_State.Effect == ColaEffect.Hiccups && m_State.IsActive)
            {
                m_NextHic -= Time.deltaTime;
                if (m_NextHic <= 0f)
                {
                    Vector2 every = m_Settings.HiccupEvery;
                    m_NextHic = Random.Range(Mathf.Min(every.x, every.y), Mathf.Max(every.x, every.y));
                    m_Audio.pitch = Random.Range(0.9f, 1.15f);
                    m_Audio.PlayOneShot(m_Hic, 0.8f * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx));
                    if (m_Sway != null)
                    {
                        m_Sway.Jolt();
                    }
                }
            }

            UpdateHud();
        }

        /// <summary>Puts the effect of this moment on the game - or takes it off again.</summary>
        private void Apply()
        {
            GameManager manager = GameManager.Instance;
            ColaEffect effect = m_State.IsActive ? m_State.Effect : ColaEffect.None;
            ColaSettings settings = m_Settings != null ? m_Settings : ColaSettings.CreateDefault();
            m_Settings = settings;

            PoliticalShift.Guard.GuardSight.ViewScale = settings.GuardViewOf(effect);
            PoliticalShift.Tools.PlayerWeapons.CooldownFactor = settings.CooldownOf(effect);
            if (manager != null)
            {
                if (manager.Suspicion != null)
                {
                    manager.Suspicion.Rate = settings.SuspicionOf(effect);
                }

                ClockTempo.Set(manager.Clock, ClockSource, settings.ClockOf(effect));
                manager.ApplyUpgrades();
            }

            int seed = m_Seed;
            float share = settings.SpikedScramble;
            PoliticalShift.BallotMiniGame.BallotLayout.TextFilter = effect == ColaEffect.Spiked
                ? text => ColaRules.Scramble(text, share, seed ^ text.GetHashCode())
                : null;

            // The sway (and the hiccups' jolt) lives on the player's camera.
            bool sway = effect == ColaEffect.Spiked || effect == ColaEffect.Hiccups;
            Transform camera = manager != null && manager.Player != null && manager.Player.Camera != null ? manager.Player.Camera.transform : null;
            if (m_Sway != null && (!sway || m_Sway.transform != camera))
            {
                Destroy(m_Sway);
                m_Sway = null;
            }

            if (sway && m_Sway == null && camera != null)
            {
                m_Sway = camera.gameObject.AddComponent<ColaSway>();
            }

            if (m_Sway != null)
            {
                m_Sway.Degrees = effect == ColaEffect.Spiked ? settings.SpikedSway : 0f;
            }
        }

        /// <summary>Everything back to normal (the level ends).</summary>
        private void Restore()
        {
            PoliticalShift.Guard.GuardSight.ViewScale = 1f;
            PoliticalShift.Tools.PlayerWeapons.CooldownFactor = 1f;
            PoliticalShift.BallotMiniGame.BallotLayout.TextFilter = null;
            GameManager manager = GameManager.Instance;
            if (manager != null)
            {
                if (manager.Suspicion != null)
                {
                    manager.Suspicion.Rate = 1f;
                }

                ClockTempo.Set(manager.Clock, ClockSource, 1f);
            }

            if (m_Sway != null)
            {
                Destroy(m_Sway);
            }
        }

        #region HUD

        private void BuildHud()
        {
            m_Texts = new HudTexts();
            GameManager manager = GameManager.Instance;
            Font font = manager != null && manager.HudSettings != null ? manager.HudSettings.HeavyFont : null;
            Canvas canvas = HudUi.Canvas("Cola HUD", SortingOrder, transform);
            m_Root = canvas.gameObject.AddComponent<CanvasGroup>();
            m_Root.alpha = 0f;
            m_Root.interactable = false;
            m_Root.blocksRaycasts = false;
            m_Line = HudUi.Chip("Cola", canvas.transform, font, 22, HudColors.Paper, HudColors.PanelStrong, 14, 6);
            var chip = (RectTransform)m_Line.transform.parent;
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudUi.Place(chip, Vector2.zero, new Vector2(HudZones.Margin, HudZones.Margin), new Vector2(0f, 38f));
            chip.pivot = Vector2.zero;
        }

        private void UpdateHud()
        {
            if (m_Root == null)
            {
                return;
            }

            bool show = m_State.IsActive;
            if (show)
            {
                string name = m_Texts.Get(ColaHud.EffectKey(m_State.Effect));
                string flavor = m_Texts.Get(ColaHud.FlavorKey(m_Flavor));
                m_Line.text = m_Texts.Get(ColaHud.LineKey, flavor, name, ColaHud.TimeLeft(m_State.Remaining)).ToUpper(HudTexts.Culture);
                m_Line.color = ColaRules.IsGood(m_State.Effect) ? HudColors.Paper : HudColors.Yellow;
            }

            m_Root.alpha = Mathf.MoveTowards(m_Root.alpha, show ? 1f : 0f, 6f * Time.unscaledDeltaTime);
        }

        #endregion

        /// <summary>A short "hic": a click of breath and a little rising squeak, made here (the real sound comes with the audio pass).</summary>
        private static AudioClip MakeHic()
        {
            const int rate = 22050;
            int length = (int)(rate * 0.16f);
            var data = new float[length];
            var random = new System.Random(3571);
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Exp(-t * 28f) * Mathf.Clamp01(t * 400f);
                float frequency = Mathf.Lerp(420f, 760f, t / 0.16f);
                phase += 2f * Mathf.PI * frequency / rate;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f);
                data[i] = (0.55f * Mathf.Sin(phase) + 0.45f * noise) * envelope;
            }

            AudioClip clip = AudioClip.Create("Hic", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>The texts of the cola HUD line (#3571), as pure functions. Tested in ColaRulesTests.</summary>
    public static class ColaHud
    {
        /// <summary>The line: {0} the colour, {1} the effect, {2} the time left.</summary>
        public const string LineKey = "cola_line";

        public static string EffectKey(ColaEffect effect) => "cola_effect_" + effect.ToString().ToLowerInvariant();

        /// <summary>
        /// The key of the can's name: the one of the running duel's candidate on that side
        /// (#3512, "Black Cola"), else "cola_red" / "cola_blue".
        /// </summary>
        public static string FlavorKey(ColaFlavor flavor)
        {
            Duels.DuelCandidate candidate = GameManager.CandidateOf(flavor == ColaFlavor.Red ? Party.Red : Party.Blue);
            if (candidate != null && !string.IsNullOrEmpty(candidate.ColaKey))
            {
                return candidate.ColaKey;
            }

            return flavor == ColaFlavor.Red ? "cola_red" : "cola_blue";
        }

        /// <summary>The time left as m:ss, rounded up (0:42).</summary>
        public static string TimeLeft(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
