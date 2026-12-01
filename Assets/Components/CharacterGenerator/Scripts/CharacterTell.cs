using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The sign over a figure's head that says the player can act on it right now (#3580).
    /// Red belongs to his own people, yellow to the opponent's - one symbol per side, so the
    /// colour alone answers "is this mine?" from across the room.
    /// </summary>
    public enum TellSign
    {
        /// <summary>Nothing over the head.</summary>
        None,

        /// <summary>The red "!" - one of the player's own people, and he can warn them now.</summary>
        Alert,

        /// <summary>The yellow "?" - one of the opponent's people, and he can report them now.</summary>
        Doubt,
    }

    /**
     * What the four automated figures of the automation concept show (#3580; the concept is in
     * Docs/Concepts/Automation.md): a sign over the head while the player can act on them, and
     * nervous glancing while they are faking.
     *
     * The two are deliberately not the same thing:
     *
     *   Sign      = "you can act on this figure right now."
     *   Nervous   = "this figure is faking right now."
     *
     * They often run together - a bought poll worker about to be checked is both - but the
     * player's own people are nervous whenever they fake, which on its own is harmless to him;
     * only the sign is an invitation.
     *
     * Nothing here is drawn: the signs are the ones the face rig already builds on the Symbol
     * bone over the head (FaceRig, red "!" and yellow "?"), and the nervous look is the data of
     * Expression.Suspicious, read straight out of ExpressionDefaults so there is never a second
     * definition of "nervous" to keep in step.
     *
     * Two consumers, two ways in, because the figures are built differently:
     * - Figures with no mood of their own (the counting room's poll workers) let this component
     *   write the face itself: Apply() does it, the way GuardSight does it for the guard.
     * - Voters have VoterMood, which owns their face and picks by priority. It reads Sign and
     *   Nervous off here and folds them into its own choice instead - see VoterMood.
     *
     * Without a built capsule face (a test scene, a placeholder body) a plain coloured ball goes
     * over the head instead: an upgrade that was paid for must never be invisible, and a tell
     * nobody can see would make warning or reporting impossible.
     */
    public class CharacterTell : MonoBehaviour
    {
        /// <summary>Radius of the fallback ball over the head (m).</summary>
        private const float BallRadius = 0.075f;

        /// <summary>How far over the top of the figure the fallback ball floats (m).</summary>
        private const float BallHeight = 2.05f;

        private static ExpressionPreset s_Nervous;
        private static readonly Dictionary<Expression, ExpressionPreset> s_Reactions = new();

        private CharacterAppearance m_Appearance;
        private CharacterFace m_Face;
        private GameObject m_Ball;
        private Renderer m_BallRenderer;
        private bool m_Applied;
        private TellSign m_AppliedSign;
        private bool m_AppliedNervous;
        private bool m_AppliedReacting;
        private ExpressionPreset m_Reaction;
        private float m_ReactionUntil = float.NegativeInfinity;

        /// <summary>The sign over the head right now.</summary>
        public TellSign Sign { get; private set; }

        /// <summary>The figure is faking right now and shows it.</summary>
        public bool Nervous { get; private set; }

        /// <summary>Nothing to show - neither a sign nor nerves.</summary>
        public bool IsQuiet => Sign == TellSign.None && !Nervous;

        /// <summary>
        /// Whether this component writes the face itself. Off for figures whose face belongs to
        /// somebody else (VoterMood): those read <see cref="Sign"/> and <see cref="Nervous"/>.
        /// </summary>
        [Tooltip("Write the face directly. Off for voters, whose VoterMood owns the face and reads this instead.")]
        [SerializeField]
        private bool m_WritesFace = true;

        /// <summary>
        /// Settable for figures built at runtime without a prefab (the voters, VoterNpc.Create):
        /// their VoterMood turns it off, because it owns their face.
        /// </summary>
        public bool WritesFace
        {
            get => m_WritesFace;
            set => m_WritesFace = value;
        }

        /// <summary>The face effects of the current tell (sign plus nerves).</summary>
        public FaceEffects Effects => TellRules.EffectsFor(Sign, Nervous);

        private void Awake()
        {
            TryGetComponent(out m_Appearance);
        }

        /// <summary>
        /// Shows <paramref name="sign"/> over the head and glances nervously while
        /// <paramref name="nervous"/>. Called every time either changes, not every frame -
        /// but calling it with what is already showing costs nothing.
        /// </summary>
        public void Show(TellSign sign, bool nervous)
        {
            Sign = sign;
            Nervous = nervous;
        }

        /// <summary>Back to a plain face: no sign, no nerves, no reaction.</summary>
        public void Clear()
        {
            Show(TellSign.None, false);
            m_ReactionUntil = float.NegativeInfinity;
        }

        /// <summary>
        /// A passing reaction (#3641): the face of <paramref name="expression"/> for
        /// <paramref name="seconds"/>, then the tell again - a poll worker reported for nothing
        /// is annoyed, the way a voter is. Only the face and its effects: the hands and the body
        /// stay where they are, since he goes on sitting at his table. Only for figures whose
        /// face this component writes (<see cref="WritesFace"/>); the voters have VoterMood.
        /// </summary>
        public void React(Expression expression, float seconds)
        {
            m_Reaction = ReactionPreset(expression);
            m_ReactionUntil = Time.time + Mathf.Max(0f, seconds);
        }

        /// <summary>The reaction showing right now, null without one.</summary>
        public Expression? Reaction => Time.time < m_ReactionUntil && m_Reaction != null ? m_Reaction.Expression : null;

        private void LateUpdate()
        {
            if (!m_WritesFace)
            {
                // Somebody else owns the face; the ball is still ours, since a figure without a
                // face has no mood either.
                UpdateBall();
                return;
            }

            bool reacting = Reaction.HasValue;
            if (m_Applied && m_AppliedSign == Sign && m_AppliedNervous == Nervous && m_AppliedReacting == reacting)
            {
                return;
            }

            if (!Apply(reacting))
            {
                return;
            }

            m_Applied = true;
            m_AppliedSign = Sign;
            m_AppliedNervous = Nervous;
            m_AppliedReacting = reacting;
        }

        /// <summary>
        /// Writes the current tell onto the figure's face. False while the capsule face is not
        /// built yet - then the fallback ball carries the sign and this is tried again next frame.
        /// </summary>
        private bool Apply(bool reacting)
        {
            CharacterFace face = Face();
            if (face == null)
            {
                UpdateBall();
                return false;
            }

            if (reacting)
            {
                // The reaction's face with the sign still over the head; hands and body unchanged.
                face.Show(m_Reaction.Face, m_Reaction.Eyes, m_Reaction.Effects | TellRules.EffectsFor(Sign, false), false);
                return true;
            }

            ExpressionPreset nervous = Nervous ? NervousPreset() : null;
            FaceParams look = nervous != null ? nervous.Face : FaceParams.Neutral;
            face.Show(look, EyeShape.Normal, Effects,
                nervous != null ? nervous.Hands : HandPose.Relaxed,
                Nervous ? BodyMotion.Glance : BodyMotion.Breathe);
            return true;
        }

        private CharacterFace Face()
        {
            if (m_Face != null)
            {
                return m_Face;
            }

            if (m_Appearance == null)
            {
                return null;
            }

            return m_Face = m_Appearance.Face;
        }

        /// <summary>
        /// The fallback for a figure with no capsule face: a coloured ball over the head, in the
        /// colour of the sign. Built the first time one is needed and hidden again with it.
        /// </summary>
        private void UpdateBall()
        {
            if (Face() != null)
            {
                return;
            }

            if (Sign == TellSign.None)
            {
                if (m_Ball != null)
                {
                    m_Ball.SetActive(false);
                }

                return;
            }

            if (m_Ball == null)
            {
                m_Ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                m_Ball.name = "Tell";
                m_Ball.layer = gameObject.layer;

                // Never block a bat swing or the interaction ray (like the voters' markers).
                Destroy(m_Ball.GetComponent<Collider>());
                m_Ball.transform.SetParent(transform, false);
                m_Ball.transform.localPosition = new Vector3(0f, BallHeight, 0f);
                m_Ball.transform.localScale = Vector3.one * (BallRadius * 2f);
                m_BallRenderer = m_Ball.GetComponent<Renderer>();
            }

            m_Ball.SetActive(true);
            if (m_BallRenderer != null)
            {
                m_BallRenderer.sharedMaterial = TellRules.BallMaterial(Sign);
            }
        }

        /// <summary>
        /// The nervous look, built once for the whole game from ExpressionDefaults: the same data
        /// the voters' Suspicious face uses, so "nervous" is defined in exactly one place.
        /// </summary>
        private static ExpressionPreset NervousPreset()
        {
            if (s_Nervous != null)
            {
                return s_Nervous;
            }

            s_Nervous = ScriptableObject.CreateInstance<ExpressionPreset>();
            s_Nervous.name = "Nervous (built-in)";
            s_Nervous.hideFlags = HideFlags.DontSave;
            ExpressionDefaults.Apply(s_Nervous, Expression.Suspicious);
            return s_Nervous;
        }

        /// <summary>The face of a reaction, built once per expression from ExpressionDefaults (#3641).</summary>
        private static ExpressionPreset ReactionPreset(Expression expression)
        {
            if (s_Reactions.TryGetValue(expression, out ExpressionPreset preset) && preset != null)
            {
                return preset;
            }

            preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            preset.name = expression + " (reaction, built-in)";
            preset.hideFlags = HideFlags.DontSave;
            ExpressionDefaults.Apply(preset, expression);
            s_Reactions[expression] = preset;
            return preset;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Nervous = null;
            s_Reactions.Clear();
        }
    }

    /**
     * What a tell looks like (#3580) - pure, so it can be measured in EditMode
     * (CharacterTellTests). Who shows which tell and when is the game's business and lives
     * with the figures that do it.
     */
    public static class TellRules
    {
        private static Material s_AlertMaterial;
        private static Material s_DoubtMaterial;

        /// <summary>
        /// The face effects of a tell: the sign over the head, plus wandering eyes and sweat
        /// while the figure is faking.
        ///
        /// FaceEffects.Dots is deliberately left out, although Expression.Suspicious brings it:
        /// the "..." hangs on the same Symbol bone as the "!" and the "?" (FaceRig), so showing
        /// both would put two signs in one spot. The sign wins - it is the one the player acts on.
        /// </summary>
        public static FaceEffects EffectsFor(TellSign sign, bool nervous)
        {
            FaceEffects effects = nervous ? FaceEffects.ShiftyEyes | FaceEffects.Sweat : FaceEffects.None;
            switch (sign)
            {
                case TellSign.Alert:
                    return effects | FaceEffects.Exclaim;
                case TellSign.Doubt:
                    return effects | FaceEffects.Question;
                default:
                    return effects;
            }
        }

        /// <summary>
        /// The colour of a sign: red for the player's own people, yellow for the opponent's.
        ///
        /// Only the fallback ball uses this. The drawn signs take their colour from the capsule
        /// palette texture, which is addressed by UV and not by Color (CapsulePalette.Hue), so
        /// these are the same hues as FaceRig uses for them - 0 for the "!" and 0.14 for the "?" -
        /// resolved to a colour here rather than read back out of the atlas.
        /// </summary>
        public static Color ColorOf(TellSign sign)
        {
            switch (sign)
            {
                case TellSign.Alert:
                    return Color.HSVToRGB(0f, 0.8f, 0.85f);
                case TellSign.Doubt:
                    return Color.HSVToRGB(0.14f, 0.85f, 0.95f);
                default:
                    return Color.clear;
            }
        }

        /// <summary>The material of the fallback ball for a figure with no capsule face.</summary>
        public static Material BallMaterial(TellSign sign)
        {
            if (sign == TellSign.Alert)
            {
                return s_AlertMaterial != null ? s_AlertMaterial : s_AlertMaterial = Paint(ColorOf(sign));
            }

            return s_DoubtMaterial != null ? s_DoubtMaterial : s_DoubtMaterial = Paint(ColorOf(TellSign.Doubt));
        }

        private static Material Paint(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(shader) { color = color, hideFlags = HideFlags.DontSave };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_AlertMaterial = null;
            s_DoubtMaterial = null;
        }
    }
}
