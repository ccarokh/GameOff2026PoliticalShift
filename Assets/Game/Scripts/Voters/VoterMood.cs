using System;
using Player;
using PoliticalShift.Characters;
using PoliticalShift.EndScreen;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The mood of a voter (#3516): listens to its state, its hits, how long it waits, to the
     * player standing in its way (VoterShove), to the player's disguise (DisguiseState) and
     * to the end of the election, and shows the expression that wins by priority
     * (VoterMoodRules) on the voter's face (CharacterFace). Added by VoterNpc.Create.
     *
     * Variation (#3516): every voter has a temperament from its seed (VoterTemperament). The
     * expression that wins is shown as one of its variants (VoterMoodRules.LookFor) - leaving
     * with its vote one voter beams and waves, another looks content, relieved or smug; how
     * strong, with or without ^^ eyes, which hands and body. Each variant is rolled once per
     * voter (LookBook) and kept, so nobody flips from glad to another mood without a cause. Calm changes come up to
     * MaxDelay late, so a crowd doesn't change in unison, and now and then a calm face glances
     * aside or smirks for a moment. Hard reactions (fright, fear, attack, dizzy, knock-out)
     * stay as they are and come at once.
     *
     * Only tells the face when the look changes; timers move on with Time.deltaTime, so a mood
     * stands still in the pause. Without a face (a kit look) it keeps its mood anyway.
     */
    public class VoterMood : MonoBehaviour
    {
        /// <summary>Seconds a voter reels after a hit it carried on from (after the fright).</summary>
        public const float DizzySeconds = 2.5f;

        /// <summary>Seconds a voter stays annoyed after the player stood in its way.</summary>
        public const float AnnoyedSeconds = 3f;

        /// <summary>Seconds a nerfed voter (#3550) looks annoyed at least - on its way home it stays annoyed anyway.</summary>
        public const float NerfedSeconds = 6f;

        /// <summary>Seconds a soaked voter (#3609) looks annoyed after its flinch at least - on its way home it stays annoyed anyway.</summary>
        public const float SoakedSeconds = 6f;

        /// <summary>How close (m) the recognized player has to be for a voter to grow suspicious.</summary>
        public const float SuspicionRange = 4f;

        private VoterNpc m_Voter;
        private VoterShove m_Shove;
        private GameManager m_Manager;
        private CharacterFace m_Face;
        private ExpressionPreset[] m_Presets;
        private int[] m_Priorities;
        private float m_SurpriseSeconds = ExpressionDefaults.SurpriseSeconds;
        private MoodInput m_Input;
        private Expression m_Current = Expression.Neutral;
        private VoterTemperament m_Temperament;
        private System.Random m_Random;
        private LookBook m_Looks;
        private MoodLook m_Look;
        private bool m_HasLook;
        private float m_ShowAt = -1f;
        private FaceParams m_LookFace;
        private EyeShape m_LookEyes;
        private FaceEffects m_LookEffects;
        private float m_Clock;
        private float m_FidgetAt;
        private float m_FidgetUntil = -1f;

        /// <summary>When the water hit it (m_Clock, #3609); -1 = no reaction to the water running.</summary>
        private float m_SplashAt = -1f;
        private bool m_SplashFirst;
        private SplashPhase m_SplashPhase;

        /// <summary>
        /// The sign over this voter's head and his nerves (#3580), set by whatever role he has
        /// (a complice of the player, one of the opponent's smugglers). The mood owns the face,
        /// so it reads the tell off here and folds it into its own choice instead of letting the
        /// tell write the face itself.
        /// </summary>
        private CharacterTell m_Tell;

        /// <summary>What of the tell is on the face right now, so a change can re-show it.</summary>
        private FaceEffects m_ShownTell;
        private bool m_ShownGlance;

        /// <summary>The expression the voter shows now (its look may follow a moment later).</summary>
        public Expression Current => m_Current;

        /// <summary>The voter's temperament (from its seed).</summary>
        public VoterTemperament Temperament => m_Temperament;

        /// <summary>The variant the face shows (or is about to).</summary>
        public MoodLook Look => m_Look;

        /// <summary>What the mood goes by right now (for tests and debugging).</summary>
        public MoodInput Input => m_Input;

        /// <summary>The reaction to the water the face shows right now (#3609), None if there is none.</summary>
        public SplashPhase Splash => m_SplashPhase;

        /// <summary>Raised with the new expression whenever it changes.</summary>
        public event Action<VoterMood, Expression> Changed;

        #region Unity Event Functions

        private void Awake()
        {
            m_Voter = GetComponent<VoterNpc>();
            if (TryGetComponent(out m_Tell))
            {
                // This mood owns the face; the tell only holds the state (#3580).
                m_Tell.WritesFace = false;
            }

            Prepare(m_Voter != null ? m_Voter.Seed : 0);
        }

        /// <summary>
        /// The tell of this voter, added on demand: the role that makes him fake asks for it
        /// and then drives it with CharacterTell.Show.
        /// </summary>
        public CharacterTell Tell => m_Tell != null ? m_Tell : m_Tell = Add();

        private CharacterTell Add()
        {
            CharacterTell tell = gameObject.AddComponent<CharacterTell>();
            tell.WritesFace = false;
            return tell;
        }

        /// <summary>The face effects the tell adds right now: the sign over the head and the nerves.</summary>
        private FaceEffects TellEffects => m_Tell != null ? m_Tell.Effects : FaceEffects.None;

        private void Start()
        {
            CharacterAppearance appearance = m_Voter != null ? m_Voter.Appearance : null;
            m_Face = appearance != null ? appearance.Face : null;
            ReadLibrary(appearance != null && appearance.Catalog != null ? appearance.Catalog.Expressions : null);

            // The spawner adds the shove only after VoterNpc.Create.
            m_Shove = GetComponent<VoterShove>();
            if (m_Shove != null)
            {
                m_Shove.Shoved += OnShoved;
            }

            m_Manager = GameManager.Instance;
            if (m_Manager != null)
            {
                m_Manager.ElectionEnded += OnElectionEnded;
            }

            // VoterNpc.Create sets the seed after adding the components.
            Prepare(m_Voter != null ? m_Voter.Seed : 0);
            Choose(Expression.Neutral, true);
        }

        private void OnEnable()
        {
            if (m_Voter != null)
            {
                m_Voter.Hit += OnHit;
                m_Voter.Nerfed += OnNerfed;
                m_Voter.Splashed += OnSplashed;
            }
        }

        private void OnDisable()
        {
            if (m_Voter != null)
            {
                m_Voter.Hit -= OnHit;
                m_Voter.Nerfed -= OnNerfed;
                m_Voter.Splashed -= OnSplashed;
            }
        }

        private void OnDestroy()
        {
            if (m_Shove != null)
            {
                m_Shove.Shoved -= OnShoved;
            }

            if (m_Manager != null)
            {
                m_Manager.ElectionEnded -= OnElectionEnded;
            }
        }

        private void Update()
        {
            if (m_Voter == null)
            {
                return;
            }

            Tick(Time.deltaTime);
        }

        #endregion

        #region Public Methods

        /// <summary>Moves the mood on by <paramref name="deltaTime"/> and shows what wins now.</summary>
        public void Tick(float deltaTime)
        {
            if (m_Priorities == null)
            {
                ReadLibrary(null);
            }

            m_Input.State = m_Voter.State;
            m_Input.HasVoted = m_Voter.HasVoted;
            m_Input.WaitingSeconds = m_Input.State == VoterState.Waiting ? m_Input.WaitingSeconds + deltaTime : 0f;
            m_Input.SeesRecognizedPlayer = SeesRecognizedPlayer();
            m_Input.Faking = m_Tell != null && m_Tell.Nervous;
            m_Clock += deltaTime;

            // Choose before the timers run down, so even a long frame shows a fresh fright.
            Show(VoterMoodRules.Choose(m_Input, m_Priorities));
            if (!UpdateSplash())
            {
                UpdateLook();
            }

            m_Input.SurpriseLeft = Mathf.Max(0f, m_Input.SurpriseLeft - deltaTime);
            m_Input.DizzyLeft = Mathf.Max(0f, m_Input.DizzyLeft - deltaTime);
            m_Input.AnnoyedLeft = Mathf.Max(0f, m_Input.AnnoyedLeft - deltaTime);
        }

        /// <summary>Hit with the bat: the fright at the first hit, reeling when it carries on.</summary>
        public void OnHit(VoterNpc voter, HitReaction reaction)
        {
            if (reaction == HitReaction.Ignored)
            {
                return;
            }

            float fright = voter != null && voter.Hits == 1 && reaction != HitReaction.KnockOut ? m_SurpriseSeconds : 0f;
            m_Input.SurpriseLeft = fright;
            m_Input.DizzyLeft = reaction == HitReaction.CarryOn ? fright + DizzySeconds : 0f;
        }

        #endregion

        #region Private Methods

        private void OnShoved(VoterShove shove, Vector3 direction)
        {
            Annoy();
        }

        /// <summary>
        /// Annoyed for a few seconds - the player stood in his way, or accused him of something
        /// he was not doing (#3581, VoterReport).
        /// </summary>
        public void Annoy()
        {
            m_Input.AnnoyedLeft = AnnoyedSeconds;
        }

        /// <summary>
        /// Squirted (#3609): the face shows the flinch and the shaking off (UpdateSplash), and
        /// annoyed it stays - the first time for a while, at more water for a moment.
        /// </summary>
        private void OnSplashed(VoterNpc voter, bool first)
        {
            m_SplashAt = m_Clock;
            m_SplashFirst = first;
            m_SplashPhase = SplashPhase.None;
            m_Input.AnnoyedLeft = Mathf.Max(m_Input.AnnoyedLeft, first ? SoakedSeconds : AnnoyedSeconds);
        }

        /// <summary>
        /// Shows the reaction to the water while it runs (#3609) and the voter's own look again
        /// when it is over. True while it runs - the look and its glances wait meanwhile.
        /// A knock-out ends it at once.
        /// </summary>
        private bool UpdateSplash()
        {
            SplashPhase phase = m_SplashAt >= 0f && m_Current != Expression.KnockedOut
                ? SplashRules.PhaseAt(m_Clock - m_SplashAt, m_SplashFirst)
                : SplashPhase.None;
            if (phase == SplashPhase.None)
            {
                m_SplashAt = -1f;
                if (m_SplashPhase == SplashPhase.None)
                {
                    return false;
                }

                // Over: straight back to its own look (annoyed, by now), no calm delay.
                m_SplashPhase = SplashPhase.None;
                m_ShowAt = -1f;
                ShowLook();
                return true;
            }

            if (phase != m_SplashPhase)
            {
                m_SplashPhase = phase;
                ShowSplash(VoterMoodRules.SplashLook(phase, m_SplashFirst));
            }

            return true;
        }

        private void ShowSplash(MoodLook? splash)
        {
            ExpressionPreset preset = splash.HasValue && m_Presets != null ? m_Presets[(int)splash.Value.Preset] : null;
            if (m_Face == null || preset == null)
            {
                return;
            }

            MoodLook look = splash.Value;
            FaceParams face = FaceParams.Add(FaceParams.LerpUnclamped(FaceParams.Neutral, preset.Face, look.Intensity), look.Delta);
            FaceEffects tell = TellEffects;
            m_ShownTell = tell;
            m_Face.Show(face, look.SpecialEyes ? preset.Eyes : EyeShape.Normal,
                VoterMoodRules.WithTell(look.Effects ? preset.Effects : FaceEffects.None, tell),
                look.Hands ?? preset.Hands, look.Body ?? preset.Body);
        }

        /// <summary>Nerfed (#3550): annoyed at once and for a while, even before it turned away.</summary>
        private void OnNerfed(VoterNpc voter, Vector3 from)
        {
            m_Input.AnnoyedLeft = Mathf.Max(m_Input.AnnoyedLeft, NerfedSeconds);
        }

        private void OnElectionEnded(ElectionResult result)
        {
            m_Input.Outcome = VoterMoodRules.ForOutcome(m_Voter.Party, result);
        }

        private bool SeesRecognizedPlayer()
        {
            if (m_Manager == null || !m_Manager.Disguise.IsRecognized)
            {
                return false;
            }

            PlayerController player = m_Manager.Player;
            if (player == null)
            {
                return false;
            }

            return (player.transform.position - transform.position).sqrMagnitude <= SuspicionRange * SuspicionRange;
        }

        private void ReadLibrary(ExpressionLibrary library)
        {
            var values = (Expression[])Enum.GetValues(typeof(Expression));
            m_Presets = new ExpressionPreset[values.Length];
            m_Priorities = VoterMoodRules.DefaultPriorities();
            if (library == null)
            {
                return;
            }

            foreach (Expression expression in values)
            {
                ExpressionPreset preset = library.Get(expression);
                m_Presets[(int)expression] = preset;
                if (preset != null)
                {
                    m_Priorities[(int)expression] = preset.Priority;
                    if (expression == Expression.Surprised && preset.Duration > 0f)
                    {
                        m_SurpriseSeconds = preset.Duration;
                    }
                }
            }
        }

        private void Show(Expression expression)
        {
            if (expression == m_Current)
            {
                return;
            }

            Expression previous = m_Current;
            m_Current = expression;
            Choose(previous, false);
            Changed?.Invoke(this, expression);
        }

        /// <summary>The temperament and the random stream of the voter with <paramref name="seed"/>.</summary>
        private void Prepare(int seed)
        {
            m_Temperament = VoterTemperament.FromSeed(seed);
            m_Random = new System.Random(VoterTemperament.Mix(seed, 0x2f6bu));
            m_Looks = new LookBook(m_Temperament, new System.Random(VoterTemperament.Mix(seed, 0x51edu)));
            m_Input.BoredAfter = m_Temperament.BoredAfter;
            m_FidgetAt = m_Clock + NextFidget();
        }

        /// <summary>Rolls the variant of the current expression and when it shows (at once at the start).</summary>
        private void Choose(Expression previous, bool start)
        {
            // Once per expression and voter: back from a short reaction, the same look as before.
            m_Look = m_Looks.For(m_Current);
            float delay = VoterMoodRules.DelayFor(previous, m_Current, (float)m_Random.NextDouble());
            m_ShowAt = m_Clock + (start ? 0f : delay);
            m_FidgetUntil = -1f;
            UpdateLook();
        }

        /// <summary>Shows a look that is due, and the short glances and smirks of a calm face.</summary>
        private void UpdateLook()
        {
            if (m_ShowAt >= 0f && m_Clock >= m_ShowAt)
            {
                m_ShowAt = -1f;
                ShowLook();
                return;
            }

            // The sign over the head can come and go without the expression changing at all
            // (#3580) - a bought man about to be checked keeps the face he had. Showing the look
            // again is what puts it on, and it has to happen before the fidgets below, which
            // only ever re-show what is already there.
            if (m_HasLook && m_Face != null && (TellEffects != m_ShownTell || m_Input.Faking != m_ShownGlance))
            {
                ShowLook();
                return;
            }

            if (!m_HasLook || m_Face == null || VoterMoodRules.IsHard(m_Current) || m_ShowAt >= 0f)
            {
                return;
            }

            if (m_FidgetUntil >= 0f)
            {
                if (m_Clock >= m_FidgetUntil)
                {
                    m_FidgetUntil = -1f;
                    m_FidgetAt = m_Clock + NextFidget();
                    m_Face.Show(m_LookFace, m_LookEyes, m_LookEffects, false);
                }
            }
            else if (m_Clock >= m_FidgetAt)
            {
                FaceParams fidget = VoterMoodRules.Fidget(m_LookFace, m_Random.Next(2), m_Random.NextDouble() < 0.5 ? -1f : 1f);
                m_FidgetUntil = m_Clock + Mathf.Lerp(0.8f, 1.4f, (float)m_Random.NextDouble());
                m_Face.Show(fidget, m_LookEyes, m_LookEffects, false);
            }
        }

        private float NextFidget()
        {
            return Mathf.Lerp(4f, 11f, (float)m_Random.NextDouble());
        }

        private void ShowLook()
        {
            m_HasLook = true;
            ExpressionPreset preset = m_Presets != null ? m_Presets[(int)m_Look.Preset] : null;
            if (m_Face == null || preset == null)
            {
                return;
            }

            m_LookFace = FaceParams.Add(FaceParams.LerpUnclamped(FaceParams.Neutral, preset.Face, m_Look.Intensity), m_Look.Delta);
            m_LookEyes = m_Look.SpecialEyes ? preset.Eyes : EyeShape.Normal;

            // The tell goes on top of the look, and it stays in m_LookEffects, so the short
            // glances and smirks below keep showing the sign instead of dropping it (#3580).
            FaceEffects tell = TellEffects;
            m_LookEffects = VoterMoodRules.WithTell(m_Look.Effects ? preset.Effects : FaceEffects.None, tell);
            m_ShownTell = tell;
            m_ShownGlance = m_Input.Faking;

            // Glancing about beats the body of the expression: it is what reads from across the
            // room, and the face alone is too small to see that somebody is afraid.
            BodyMotion body = m_Input.Faking ? BodyMotion.Glance : m_Look.Body ?? preset.Body;
            m_Face.Show(m_LookFace, m_LookEyes, m_LookEffects, m_Look.Hands ?? preset.Hands, body);
        }

        #endregion
    }
}
