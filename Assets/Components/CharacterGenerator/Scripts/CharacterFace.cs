using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * Plays expressions on the procedural face of a human look (#3516): moves the face bones
     * FaceRig made - lids, pupils, brows, the lip points, teeth and tongue - from a set of
     * FaceParams. A new expression blends in over BlendSeconds; special eyes (^^, X, spiral,
     * stars) swap behind a blink. Blinks now and then on its own. Only moves bones while
     * something changes, so a still face costs nothing.
     *
     * Step 3: the effects of an expression (sweat, tears, blush and flush, red and folded
     * ears, gloom lines, the anger vein, steam, circling stars, sparkles and the signs !, ?
     * and ... over the head), its eye movements (yawning, rolling, shifty, wandering), the
     * glasses sliding down in a fright and the moustache following the upper lip. The hands
     * and the body of a preset go on to HumanEmote. Moving effects keep the face updating
     * while they show; a face without them stays still.
     * Sits on "Visual"; CharacterAppearance adds it with the face.
     */
    public class CharacterFace : MonoBehaviour
    {
        /// <summary>How long a new expression takes to blend in (s).</summary>
        public const float BlendSeconds = 0.15f;

        /// <summary>How long a blink takes, closed in the middle (s).</summary>
        public const float BlinkSeconds = 0.14f;

        // The lid's edge goes this far (deg) past the visible part of the eye, so open is open.
        const float LidMargin = 8f;

        [Tooltip("Blinks now and then on its own.")]
        public bool AutoBlink = true;

        [Tooltip("Seconds between two blinks (random in this range).")]
        public Vector2 BlinkInterval = new(2f, 6f);

        // Effects that move on their own, so the face keeps updating while they show.
        const FaceEffects MovingEffects = FaceEffects.Yawn | FaceEffects.EyeRoll | FaceEffects.ShiftyEyes |
                                          FaceEffects.Wander | FaceEffects.Vein | FaceEffects.Steam |
                                          FaceEffects.Stars | FaceEffects.Birds | FaceEffects.Sparkle |
                                          FaceEffects.Exclaim | FaceEffects.Question | FaceEffects.Dots;

        // Below this a continuous effect (sweat, tears, blush...) doesn't show.
        const float EffectThreshold = 0.12f;

        FaceRig.Bones m_Bones;
        FaceEffects m_Effects;
        HumanEmote m_Emote;

        FrameStride m_Stride;
        bool m_HasStride;

        /// <summary>
        /// Runs only every this many frames (1 = every frame, the default): e.g. the face of a
        /// character far away that nobody sees (#3563).
        /// </summary>
        public int UpdateEvery
        {
            get => m_Stride.Every;
            set
            {
                if (!m_HasStride)
                {
                    m_Stride = new FrameStride(GetInstanceID());
                    m_HasStride = true;
                }

                m_Stride.Every = value;
            }
        }
        Transform m_Eyewear;
        Vector3 m_EyewearHome;
        Transform m_Moustache;
        Vector3 m_MoustacheHome;
        Quaternion m_MoustacheRest;
        float m_UpperRestY;
        Vector3 m_SweatHome;
        Vector3[] m_TearHome;
        Vector3 m_SteamHome;
        Vector3 m_SymbolHome;

        // Each face runs its yawns, sweat drops and stars on its own clock: no two in step.
        float m_TimeOffset;
        FaceParams m_From;
        FaceParams m_To;
        FaceParams m_Current;
        float m_BlendStart = -1f;
        EyeShape m_Shape;
        EyeShape m_NextShape;
        bool m_SwapPending;
        float m_BlinkStart = -1f;
        float m_NextBlink;
        bool m_Dirty;
        float m_Talk;

        /// <summary>The face as it shows now (mid-blend included).</summary>
        public FaceParams Current => m_Current;

        /// <summary>The face being blended to.</summary>
        public FaceParams Target => m_To;

        /// <summary>The eyes that show now.</summary>
        public EyeShape Eyes => m_Shape;

        /// <summary>The bones of the face (for tests and debugging).</summary>
        public FaceRig.Bones Bones => m_Bones;

        /// <summary>True while a blink runs.</summary>
        public bool IsBlinking => m_BlinkStart >= 0f;

        /// <summary>The effects that show now.</summary>
        public FaceEffects Effects => m_Effects;

        /// <summary>The glasses (kit eyewear) the face slides down, null if none.</summary>
        public Transform Eyewear => m_Eyewear;

        /// <summary>The kit moustache that follows the upper lip, null if none.</summary>
        public Transform Moustache => m_Moustache;

        /// <summary>Takes the face's bones and shows the neutral face at once.</summary>
        public void Initialize(FaceRig.Bones bones)
        {
            m_Bones = bones;
            m_From = m_To = m_Current = FaceParams.Neutral;
            m_Shape = m_NextShape = EyeShape.Normal;
            m_Effects = FaceEffects.None;
            m_SweatHome = bones.Sweat != null ? bones.Sweat.localPosition : Vector3.zero;
            m_TearHome = new Vector3[bones.Tears.Count];
            for (int i = 0; i < m_TearHome.Length; i++)
            {
                m_TearHome[i] = bones.Tears[i].localPosition;
            }

            m_SteamHome = bones.Steam != null ? bones.Steam.localPosition : Vector3.zero;
            m_SymbolHome = bones.Symbol != null ? bones.Symbol.localPosition : Vector3.zero;
            m_TimeOffset = Random.Range(0f, 30f);
            ScheduleBlink();
            Apply(m_Current, 0f);
            m_UpperRestY = bones.Upper[FaceRig.LipPoints / 2].localPosition.y;
        }

        /// <summary>
        /// The kit parts the face moves (#3516): <paramref name="eyewear"/> slides down in a
        /// fright, <paramref name="moustache"/> follows the upper lip. Either may be null.
        /// </summary>
        public void SetKitParts(Transform eyewear, Transform moustache)
        {
            m_Eyewear = eyewear;
            m_EyewearHome = eyewear != null ? eyewear.localPosition : Vector3.zero;
            m_Moustache = moustache;
            m_MoustacheHome = moustache != null ? moustache.localPosition : Vector3.zero;
            m_MoustacheRest = moustache != null ? moustache.localRotation : Quaternion.identity;
            m_Dirty = true;
        }

        /// <summary>Blends to <paramref name="preset"/>'s face, eyes and effects; its hands and body go to HumanEmote.</summary>
        public void Show(ExpressionPreset preset)
        {
            if (preset == null)
            {
                return;
            }

            Show(preset.Face, preset.Eyes, preset.Effects, preset.Hands, preset.Body);
        }

        /// <summary>
        /// Blends to <paramref name="face"/> with <paramref name="eyes"/> and
        /// <paramref name="effects"/>; <paramref name="hands"/> and <paramref name="body"/> go
        /// to HumanEmote - an expression varied by the caller (a voter's temperament).
        /// </summary>
        public void Show(FaceParams face, EyeShape eyes, FaceEffects effects, HandPose hands, BodyMotion body)
        {
            Show(face, eyes, effects, false);
            if (m_Emote == null)
            {
                TryGetComponent(out m_Emote);
            }

            if (m_Emote != null)
            {
                m_Emote.Show(hands, body);
            }
        }

        /// <summary>
        /// Blends to <paramref name="face"/> over BlendSeconds (<paramref name="instant"/>: at
        /// once); other <paramref name="eyes"/> come in behind a blink. No effects.
        /// </summary>
        public void Show(FaceParams face, EyeShape eyes, bool instant = false)
        {
            Show(face, eyes, FaceEffects.None, instant);
        }

        /// <summary>As above, with <paramref name="effects"/> (they show at once).</summary>
        public void Show(FaceParams face, EyeShape eyes, FaceEffects effects, bool instant)
        {
            m_Effects = effects;
            m_From = m_Current;
            m_To = face;
            if (instant)
            {
                m_Current = face;
                m_BlendStart = -1f;
                m_Shape = m_NextShape = eyes;
                m_SwapPending = false;
            }
            else
            {
                m_BlendStart = Time.time;
                if (eyes != (m_SwapPending ? m_NextShape : m_Shape))
                {
                    m_NextShape = eyes;
                    m_SwapPending = eyes != m_Shape;
                    if (m_SwapPending)
                    {
                        Blink();
                    }
                }
            }

            m_Dirty = true;
        }

        /// <summary>Closes and opens the eyes once.</summary>
        public void Blink()
        {
            if (m_BlinkStart < 0f)
            {
                m_BlinkStart = Time.time;
            }
        }

        /// <summary>How far the lids are closed by a blink <paramref name="elapsed"/> s after it began (0 open, 1 shut).</summary>
        public static float BlinkClosure(float elapsed)
        {
            if (elapsed <= 0f || elapsed >= BlinkSeconds)
            {
                return 0f;
            }

            return 1f - Mathf.Abs(elapsed / BlinkSeconds * 2f - 1f);
        }

        /// <summary>
        /// The front edge of a lid (deg up from the eye's middle) for a lid
        /// <paramref name="closed"/> 0..1, with <paramref name="visibleAngle"/> the half angle
        /// of the eye that shows: open = above the eye, shut = below it.
        /// </summary>
        public static float LidEdge(float closed, float visibleAngle)
        {
            return (visibleAngle + LidMargin) * (1f - 2f * Mathf.Clamp01(closed));
        }

        void Update()
        {
            // All of it follows Time.time: a skipped frame is simply caught up on the next one.
            if (m_Bones == null || !m_Stride.Due(Time.frameCount, Time.deltaTime, out _))
            {
                return;
            }

            float now = Time.time;
            bool changed = m_Dirty || Moves(m_Effects, m_Current, m_Moustache != null);
            m_Dirty = false;
            if (m_BlendStart >= 0f)
            {
                float t = (now - m_BlendStart) / BlendSeconds;
                m_Current = FaceParams.Lerp(m_From, m_To, Mathf.SmoothStep(0f, 1f, t));
                if (t >= 1f)
                {
                    m_BlendStart = -1f;
                }

                changed = true;
            }

            // Special eyes don't blink on their own (an X stays an X).
            if (AutoBlink && m_BlinkStart < 0f && now >= m_NextBlink && m_Shape == EyeShape.Normal && !m_SwapPending)
            {
                m_BlinkStart = now;
            }

            float closure = 0f;
            if (m_BlinkStart >= 0f)
            {
                float elapsed = now - m_BlinkStart;
                closure = BlinkClosure(elapsed);
                if (m_SwapPending && elapsed >= BlinkSeconds * 0.5f)
                {
                    // Behind the closed lids.
                    m_Shape = m_NextShape;
                    m_SwapPending = false;
                }

                if (elapsed >= BlinkSeconds)
                {
                    m_BlinkStart = -1f;
                    ScheduleBlink();
                }

                changed = true;
            }

            changed |= m_Talk > 0f;
            if (changed)
            {
                Apply(WithTalk(Animate(m_Current, m_Effects, now + m_TimeOffset), m_Talk), closure);
            }
        }

        /// <summary>
        /// How far the mouth is open for talking, on top of the expression (0..1, #3589): whoever
        /// lets the figure speak sets it while the voice runs (TalkOpen), and 0 when it is done -
        /// the mouth goes with the voice.
        /// </summary>
        public float Talk
        {
            get => m_Talk;
            set
            {
                value = Mathf.Clamp01(value);
                if (!Mathf.Approximately(value, m_Talk))
                {
                    m_Talk = value;
                    m_Dirty = true;
                }
            }
        }

        /// <summary>How many times a second the mouth opens and shuts while talking (#3589).</summary>
        public const float TalkHertz = 5.5f;

        /// <summary>How far a talking mouth is open at <paramref name="time"/> (s, #3589): never quite shut, opening and shutting TalkHertz times a second.</summary>
        public static float TalkOpen(float time)
        {
            return 0.2f + 0.6f * Mathf.Abs(Mathf.Sin(time * TalkHertz * Mathf.PI));
        }

        /// <summary><paramref name="face"/> with the mouth at least <paramref name="talk"/> open (#3589), a little round - an expression's own open mouth stays.</summary>
        public static FaceParams WithTalk(FaceParams face, float talk)
        {
            if (talk <= 0f)
            {
                return face;
            }

            face.MouthOpen = Mathf.Max(face.MouthOpen, talk);
            face.MouthRound = Mathf.Max(face.MouthRound, 0.35f * talk);
            return face;
        }

        /// <summary>
        /// True if a face with <paramref name="effects"/> and <paramref name="face"/> moves on
        /// its own (so it has to be updated every frame); false for a still face.
        /// </summary>
        public static bool Moves(FaceEffects effects, FaceParams face, bool moustache)
        {
            return (effects & MovingEffects) != 0 || face.Sweat > EffectThreshold || face.Tears > EffectThreshold ||
                   moustache && Mathf.Abs(face.MouthWave) > 0.05f;
        }

        /// <summary>
        /// The eye and mouth movements of <paramref name="effects"/> on top of
        /// <paramref name="face"/> at <paramref name="time"/>: a yawn now and then, rolling the
        /// eyes up, shifty glances from side to side, a wandering look.
        /// </summary>
        public static FaceParams Animate(FaceParams face, FaceEffects effects, float time)
        {
            if ((effects & FaceEffects.ShiftyEyes) != 0)
            {
                face.LookX = Mathf.Clamp(Mathf.Sin(time * 2.4f) * 3f, -1f, 1f) * 0.85f;
            }

            if ((effects & FaceEffects.Wander) != 0)
            {
                face.LookX = 0.7f * Mathf.Sin(time * 0.9f);
                face.LookY = -0.5f * Mathf.Abs(Mathf.Sin(time * 1.3f));
            }

            if ((effects & FaceEffects.EyeRoll) != 0)
            {
                float phase = Mathf.Repeat(time, 3.5f);
                if (phase < 0.9f)
                {
                    float k = Mathf.Sin(phase / 0.9f * Mathf.PI);
                    face.LookY = Mathf.Lerp(face.LookY, -1f, k);
                    face.LookX = Mathf.Lerp(face.LookX, 0.4f, k);
                }
            }

            if ((effects & FaceEffects.Yawn) != 0)
            {
                float phase = Mathf.Repeat(time, 6f);
                if (phase < 1.5f)
                {
                    float k = Mathf.Sin(phase / 1.5f * Mathf.PI);
                    face.MouthOpen = Mathf.Max(face.MouthOpen, k);
                    face.MouthRound = Mathf.Max(face.MouthRound, 0.8f * k);
                    face.LidTop = Mathf.Lerp(face.LidTop, 0.85f, k);
                }
            }

            return face;
        }

        /// <summary>Moves every face bone for <paramref name="p"/>, the lids closed by <paramref name="blink"/> more.</summary>
        void Apply(FaceParams p, float blink)
        {
            bool special = m_Shape != EyeShape.Normal;
            foreach (FaceRig.Eye eye in m_Bones.EyeList)
            {
                eye.Ball.localScale = special ? Vector3.zero : Vector3.one * Mathf.Max(0.01f, p.EyeScale);
                for (int s = 0; s < eye.Specials.Length; s++)
                {
                    eye.Specials[s].localScale = (int)m_Shape == s + 1 ? Vector3.one : Vector3.zero;
                }

                if (special)
                {
                    continue;
                }

                // Gaze: positive LookY looks down; LookX is right as the onlooker sees it.
                eye.PupilPivot.localRotation = Quaternion.Euler(p.LookY * 18f, -p.LookX * 24f, 0f);
                float pupil = Mathf.Max(0.05f, p.Pupil);
                eye.Pupil.localScale = new Vector3(pupil, pupil, 1f);

                float top = Mathf.Clamp01(p.LidTop + eye.Side * p.LidAsym * 0.5f);
                top = Mathf.Lerp(top, 1f, blink);
                float roll = eye.Side * p.LidAngle * Mathf.Rad2Deg;
                eye.LidTop.localRotation = Quaternion.AngleAxis(roll, Vector3.forward) *
                                           Quaternion.AngleAxis(-LidEdge(top, m_Bones.VisibleAngle), Vector3.right);
                float bottomEdge = -LidEdge(Mathf.Clamp01(p.LidBottom), m_Bones.VisibleAngle);
                eye.LidBottom.localRotation = Quaternion.AngleAxis(-bottomEdge, Vector3.right);
            }

            for (int i = 0; i < m_Bones.Brows.Count; i++)
            {
                float side = m_Bones.BrowSides[i];
                Quaternion rest = m_Bones.BrowRest[i];
                float up = -p.BrowY * FaceRig.PixelToKit - side * p.BrowAsym * 0.03f;
                m_Bones.Brows[i].localPosition = m_Bones.BrowHome[i] + rest * (Vector3.up * up);
                m_Bones.Brows[i].localRotation = rest * Quaternion.AngleAxis(side * p.BrowAngle * Mathf.Rad2Deg, Vector3.forward);
            }

            ApplyMouth(p);
            ApplyEffects(p, Time.time + m_TimeOffset);
        }

        /// <summary>Shows, hides and moves the effects and the kit parts for <paramref name="p"/> and m_Effects.</summary>
        void ApplyEffects(FaceParams p, float time)
        {
            FaceRig.Bones b = m_Bones;
            if (b.Sweat != null)
            {
                float sweat = Mathf.Max(p.Sweat, Has(FaceEffects.Sweat) ? 1f : 0f);
                float phase = Mathf.Repeat(time / 1.4f, 1f);
                b.Sweat.localPosition = m_SweatHome + Vector3.down * (0.08f * phase);
                b.Sweat.localScale = Shown(sweat) * Mathf.Lerp(0.7f, 1.1f, sweat) * (1f - Mathf.SmoothStep(0.75f, 1f, phase));
            }

            for (int i = 0; i < b.Tears.Count; i++)
            {
                float phase = Mathf.Repeat(time / 1.1f + i * 0.45f, 1f);
                b.Tears[i].localPosition = m_TearHome[i] + Vector3.down * (0.16f * phase);
                b.Tears[i].localScale = Shown(p.Tears) * (1f - Mathf.SmoothStep(0.8f, 1f, phase));
            }

            for (int i = 0; i < b.Blush.Count; i++)
            {
                b.Blush[i].localScale = Shown(p.Blush) * Mathf.Clamp01(p.Blush + 0.3f);
                b.Flush[i].localScale = Shown(p.Flush) * Mathf.Clamp01(p.Flush + 0.2f);
            }

            for (int i = 0; i < b.Ears.Count; i++)
            {
                // Down (negative) folds the ear's top outwards and down; up perks it.
                b.Ears[i].localRotation = b.EarRest[i] * Quaternion.AngleAxis(b.EarSides[i] * p.EarAngle * 45f, Vector3.forward);
                b.RedEars[i].localScale = p.Flush > 0.5f ? Vector3.one : Vector3.zero;
            }

            if (b.Gloom != null)
            {
                b.Gloom.localScale = Shown(p.Gloom) * Mathf.Lerp(0.7f, 1f, p.Gloom);
            }

            if (b.Vein != null)
            {
                b.Vein.localScale = Has(FaceEffects.Vein) ? Vector3.one * (1f + 0.15f * Mathf.Sin(time * 10f)) : Vector3.zero;
            }

            if (b.Steam != null)
            {
                float phase = Mathf.Repeat(time / 0.9f, 1f);
                b.Steam.localPosition = m_SteamHome + Vector3.up * (0.28f * phase);
                b.Steam.localScale = Has(FaceEffects.Steam) ? Vector3.one * ((0.6f + phase) * (1f - Mathf.SmoothStep(0.7f, 1f, phase))) : Vector3.zero;
            }

            if (b.Halo != null)
            {
                bool stars = Has(FaceEffects.Stars);
                b.Halo.localScale = stars || Has(FaceEffects.Birds) ? Vector3.one * (stars ? 1f : 0.8f) : Vector3.zero;
                b.Halo.localRotation = Quaternion.Euler(0f, time * 200f, 0f);
            }

            if (b.Sparkle != null)
            {
                b.Sparkle.localScale = Has(FaceEffects.Sparkle) ? Vector3.one * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(time * 5f))) : Vector3.zero;
            }

            if (b.Symbol != null)
            {
                b.Symbol.localPosition = m_SymbolHome + Vector3.up * (0.03f * Mathf.Sin(time * 4f));
                b.Exclaim.localScale = Has(FaceEffects.Exclaim) ? Vector3.one : Vector3.zero;
                b.Question.localScale = Has(FaceEffects.Question) ? Vector3.one : Vector3.zero;
                b.Dots.localScale = Has(FaceEffects.Dots) ? Vector3.one : Vector3.zero;
            }

            if (m_Eyewear != null)
            {
                float slide = Mathf.Clamp01(p.GlassesSlide);
                m_Eyewear.localPosition = m_EyewearHome + new Vector3(0f, -0.11f * slide, 0.03f * slide);
            }

            if (m_Moustache != null)
            {
                float lip = m_Bones.Upper[FaceRig.LipPoints / 2].localPosition.y - m_UpperRestY;
                m_Moustache.localPosition = m_MoustacheHome + Vector3.up * (lip * 0.8f);
                float wiggle = p.MouthWave * 6f * Mathf.Sin(time * 14f);
                m_Moustache.localRotation = m_MoustacheRest * Quaternion.AngleAxis(p.MouthSkew * 8f + wiggle, Vector3.forward);
            }
        }

        bool Has(FaceEffects effect) => (m_Effects & effect) != 0;

        static Vector3 Shown(float amount) => amount > EffectThreshold ? Vector3.one : Vector3.zero;

        void ApplyMouth(FaceParams p)
        {
            int count = FaceRig.LipPoints;
            int middle = count / 2;
            float round = Mathf.Clamp01(p.MouthRound);
            float half = Mathf.Max(0.01f, p.MouthWidth * FaceRig.PixelToKit * FaceRig.MouthScale * (1f - 0.45f * round)) * 0.5f;
            float open = Mathf.Clamp01(p.MouthOpen) * (0.07f + 0.03f * round);
            float r = m_Bones.MouthSurfaceRadius;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1) * 2f - 1f;
                float x = u * half;
                float y = p.MouthCurve * half * (0.5f * u * u - 0.12f)
                          + p.MouthWave * 0.012f * Mathf.Sin(u * Mathf.PI * 2.5f)
                          + p.MouthSkew * half * 0.25f * u;
                float profile = Mathf.Lerp(1f - u * u, Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)), round);
                float z = Mathf.Sqrt(Mathf.Max(0f, r * r - x * x)) - r + 0.008f;
                m_Bones.Upper[i].localPosition = new Vector3(x, y + open * Mathf.Lerp(0.25f, 0.5f, round) * profile, z);
                m_Bones.Lower[i].localPosition = new Vector3(x, y - open * Mathf.Lerp(0.75f, 0.5f, round) * profile, z);
            }

            Vector3 upper = m_Bones.Upper[middle].localPosition;
            Vector3 lower = m_Bones.Lower[middle].localPosition;
            float gap = upper.y - lower.y;
            float teeth = Mathf.Min(Mathf.Clamp01(p.Teeth) * 0.035f, gap * 0.85f);
            m_Bones.Teeth.localPosition = new Vector3(0f, upper.y - 0.006f, upper.z);
            m_Bones.Teeth.localScale = teeth > 0.002f ? new Vector3(half * 2f * 0.72f, teeth, 1f) : Vector3.zero;

            float tongue = Mathf.Clamp01(p.Tongue);
            if (tongue > 0.01f)
            {
                m_Bones.Tongue.localPosition = new Vector3(p.MouthSkew * half * 0.55f, lower.y - 0.012f * tongue, lower.z + 0.006f);
                m_Bones.Tongue.localScale = new Vector3(0.02f + 0.06f * tongue, 0.015f + 0.05f * tongue, 0.06f);
            }
            else
            {
                m_Bones.Tongue.localScale = Vector3.zero;
            }
        }

        void ScheduleBlink()
        {
            m_NextBlink = Time.time + Random.Range(BlinkInterval.x, Mathf.Max(BlinkInterval.x, BlinkInterval.y));
        }
    }
}
