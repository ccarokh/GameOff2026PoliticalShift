using System.Collections.Generic;
using PoliticalShift.Characters;
using PoliticalShift.EndScreen;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>What a voter goes through right now, as far as its face cares (VoterMood, #3516).</summary>
    public struct MoodInput
    {
        /// <summary>What the voter does.</summary>
        public VoterState State;

        /// <summary>True once its vote was counted (leaves happy, otherwise annoyed).</summary>
        public bool HasVoted;

        /// <summary>Seconds it has been in the queue without a break.</summary>
        public float WaitingSeconds;

        /// <summary>Seconds of the fright after the first hit still to come (0 = none).</summary>
        public float SurpriseLeft;

        /// <summary>Seconds it still reels from a hit it took and carried on (0 = none).</summary>
        public float DizzyLeft;

        /// <summary>Seconds it is still annoyed - the player stood in its way (0 = none).</summary>
        public float AnnoyedLeft;

        /// <summary>True while the player, already recognized, is close by.</summary>
        public bool SeesRecognizedPlayer;

        /// <summary>The voter's face at the end screen (Triumph, Sad), null before or at a tie.</summary>
        public Expression? Outcome;

        /// <summary>Seconds in the queue until this voter gets bored (0 = BoredAfterSeconds).</summary>
        public float BoredAfter;

        /// <summary>
        /// This voter is faking right now (#3580): a complice of the player casting his extra
        /// vote, or one of the opponent's smugglers putting his bundle in the box. He looks
        /// suspicious and glances about, afraid of being caught.
        ///
        /// It wins over what he is doing (Voting = Focused, priority 1) but loses to everything
        /// hard - a fright, fear, a fight, a knock-out: somebody who has just been hit with a
        /// hammer has stopped worrying about being watched.
        /// </summary>
        public bool Faking;
    }

    /// <summary>
    /// How one voter shows an expression (#3516): which preset, how strongly, with or without
    /// its special eyes and effects, and which hands and body (null = the preset's own) - a
    /// variant picked by the voter's temperament.
    /// </summary>
    public struct MoodLook
    {
        public Expression Preset;

        /// <summary>1 = as the preset, less = milder, more = stronger.</summary>
        public float Intensity;

        /// <summary>Small changes on top (fields left 0 change nothing).</summary>
        public FaceParams Delta;

        /// <summary>True: the preset's special eyes (^^, X, spiral) if it has any; false: normal eyes.</summary>
        public bool SpecialEyes;

        /// <summary>True: the preset's effects (sweat, vein, sparkles...).</summary>
        public bool Effects;

        public HandPose? Hands;
        public BodyMotion? Body;

        public static MoodLook Of(Expression preset, float intensity, bool specialEyes = true, bool effects = true,
            HandPose? hands = null, BodyMotion? body = null)
        {
            return new MoodLook
            {
                Preset = preset, Intensity = intensity, SpecialEyes = specialEyes, Effects = effects, Hands = hands, Body = body,
            };
        }
    }

    /**
     * The looks of one voter (#3516): each expression's variant is rolled once, the first time
     * it comes up, and kept - a voter leaving happy stays that kind of happy, also when a
     * short reaction (suspicion, a push) came in between. Only the moment of a change and the
     * short glances vary.
     */
    public sealed class LookBook
    {
        private readonly VoterTemperament m_Temperament;
        private readonly System.Random m_Random;
        private readonly MoodLook[] m_Looks = new MoodLook[System.Enum.GetValues(typeof(Expression)).Length];
        private readonly bool[] m_Rolled = new bool[System.Enum.GetValues(typeof(Expression)).Length];

        public LookBook(VoterTemperament temperament, System.Random random)
        {
            m_Temperament = temperament;
            m_Random = random;
        }

        /// <summary>The voter's variant of <paramref name="expression"/>: rolled the first time, the same ever after.</summary>
        public MoodLook For(Expression expression)
        {
            int index = (int)expression;
            if (!m_Rolled[index])
            {
                m_Looks[index] = VoterMoodRules.LookFor(expression, m_Temperament, m_Random);
                m_Rolled[index] = true;
            }

            return m_Looks[index];
        }
    }

    /**
     * Which expression a voter shows (#3516), as pure functions, testable in EditMode.
     * Everything that applies is a candidate; the one with the highest priority wins (the
     * priorities of the ExpressionPresets). At the same priority the later candidate wins -
     * something that just happened before the state the voter is in.
     *
     * The candidates and what triggers them (CapsuleGenerator.html, "Emotionen"):
     * - The state: walking to the booth or waiting = Neutral, longer than BoredAfterSeconds
     *   in the queue = Bored, in the booth = Focused, leaving with its vote = Happy (without:
     *   Annoyed - sent home at closing time), fleeing = Scared, fighting = Attack, knocked
     *   out = KnockedOut.
     * - The player stood in its way (VoterShove) = Annoyed for a few seconds.
     * - The player close by while recognized (DisguiseState) = Suspicious.
     * - Hit and carried on = Dizzy for a few seconds.
     * - The first hit = Surprised, a short reaction: while it runs, the hit's own reactions
     *   (Scared, Attack, Dizzy) wait for it; afterwards the voter falls back to what lies
     *   below. Only a knock-out beats the fright.
     * - The end screen: own party won = Triumph, lost = Sad.
     */
    public static class VoterMoodRules
    {
        /// <summary>Seconds in the queue until a voter gets bored.</summary>
        public const float BoredAfterSeconds = 20f;

        /// <summary>The expression of a voter in <paramref name="state"/>, before anything happened to it.</summary>
        public static Expression ForState(VoterState state, bool hasVoted, float waitingSeconds)
        {
            return ForState(state, hasVoted, waitingSeconds, BoredAfterSeconds);
        }

        /// <summary>As above, bored after <paramref name="boredAfter"/> s in the queue (the voter's patience).</summary>
        public static Expression ForState(VoterState state, bool hasVoted, float waitingSeconds, float boredAfter)
        {
            switch (state)
            {
                case VoterState.Waiting:
                    return waitingSeconds >= boredAfter ? Expression.Bored : Expression.Neutral;
                case VoterState.Voting:
                    return Expression.Focused;
                case VoterState.Leaving:
                    return hasVoted ? Expression.Happy : Expression.Annoyed;
                case VoterState.Fleeing:
                    return Expression.Scared;
                case VoterState.Fighting:
                    return Expression.Attack;
                case VoterState.KnockedOut:
                    return Expression.KnockedOut;
                default:
                    return Expression.Neutral;
            }
        }

        /// <summary>
        /// How a voter of <paramref name="party"/> takes the result: Triumph if its party won,
        /// Sad if it lost, null at a tie.
        /// </summary>
        public static Expression? ForOutcome(Party party, ElectionResult result)
        {
            if (result.Outcome == ElectionOutcome.Tied)
            {
                return null;
            }

            // From the outcome, not Winner: an arrested player loses even with more votes.
            Party winner = result.Outcome == ElectionOutcome.Won ? result.PlayerParty : result.OpponentParty;
            return winner == party ? Expression.Triumph : Expression.Sad;
        }

        /// <summary>
        /// The expression to show for <paramref name="input"/>, <paramref name="priorities"/>
        /// indexed by Expression (higher wins).
        /// </summary>
        public static Expression Choose(in MoodInput input, IReadOnlyList<int> priorities)
        {
            bool frightened = input.SurpriseLeft > 0f;
            Expression state = ForState(input.State, input.HasVoted, input.WaitingSeconds,
                input.BoredAfter > 0f ? input.BoredAfter : BoredAfterSeconds);
            if (frightened && IsHitReaction(state))
            {
                // The fright comes first; a voter fleeing in the middle of it looks no different.
                state = Expression.Neutral;
            }

            Expression best = state;
            Consider(ref best, input.AnnoyedLeft > 0f, Expression.Annoyed, priorities);
            Consider(ref best, input.Outcome.HasValue, input.Outcome ?? Expression.Neutral, priorities);
            // Faking and catching sight of the recognized player are the same face (#3580): a
            // voter who is up to something looks exactly as shifty either way, and reusing the
            // expression keeps its priority - above what he is doing, below every hard reaction.
            Consider(ref best, input.SeesRecognizedPlayer || input.Faking, Expression.Suspicious, priorities);
            Consider(ref best, input.DizzyLeft > 0f && !frightened, Expression.Dizzy, priorities);
            Consider(ref best, frightened, Expression.Surprised, priorities);
            return best;
        }

        /// <summary>
        /// The effects of an expression with the effects of a tell on top (#3580).
        ///
        /// The one thing that needs a rule: FaceEffects.Dots - the "..." of the Suspicious face -
        /// hangs on the same Symbol bone over the head as the "!" and the "?" (FaceRig), so a
        /// suspicious voter who also carries a sign would wear two signs in one spot. The sign
        /// wins, because it is the one the player acts on; the "..." only says he is thinking.
        /// </summary>
        public static FaceEffects WithTell(FaceEffects effects, FaceEffects tell)
        {
            FaceEffects both = effects | tell;
            if ((tell & (FaceEffects.Exclaim | FaceEffects.Question)) != 0)
            {
                both &= ~FaceEffects.Dots;
            }

            return both;
        }

        /// <summary>
        /// How a squirted voter looks in <paramref name="phase"/> (#3609): flinching, it jolts back
        /// with its arms up before its face - frightened the first time, indignant at more water
        /// once it is wet - then shakes the water off, the body and the hands, indignant. Full
        /// strength for everybody, like the hard reactions, and more on top (Startled,
        /// Indignant): from across the room the face has to read at once. Null for None.
        /// </summary>
        public static MoodLook? SplashLook(SplashPhase phase, bool first)
        {
            MoodLook look;
            switch (phase)
            {
                case SplashPhase.Flinch:
                    look = MoodLook.Of(first ? Expression.Surprised : Expression.Annoyed, 1f, true, true,
                        HandPose.CoverFace, BodyMotion.Recoil);
                    look.Delta = first ? Startled : Indignant;
                    return look;
                case SplashPhase.ShakeOff:
                    look = MoodLook.Of(Expression.Annoyed, 1f, true, true, HandPose.Flick, BodyMotion.ShakeOff);
                    look.Delta = Indignant;
                    return look;
                default:
                    return null;
            }
        }

        /// <summary>
        /// On top of the surprised face when the water hits (#3609): the eyes wide open with small
        /// pupils, the brows up, the mouth a wide open O instead of a small one.
        /// </summary>
        public static FaceParams Startled => new()
        {
            EyeScale = 0.2f, Pupil = -0.15f, BrowY = -6f, MouthWidth = 14f, MouthRound = -0.3f,
        };

        /// <summary>
        /// On top of the annoyed face of a squirted voter (#3609): the lids up - wide-eyed
        /// instead of half-shut - the mouth open in protest with the teeth showing, red in the face.
        /// </summary>
        public static FaceParams Indignant => new()
        {
            LidTop = -0.36f, EyeScale = 0.12f, MouthOpen = 0.8f, MouthWidth = 18f, MouthCurve = -0.35f,
            MouthSkew = 0.3f, Teeth = 0.8f, Flush = 0.5f,
        };

        /// <summary>The longest a calm change waits (s), so a crowd doesn't change faces in unison.</summary>
        public const float MaxDelay = 1.5f;

        /// <summary>
        /// The reactions that stay as they are for everybody and come at once: the fright, fear,
        /// attack, dizziness, knock-out. Variation is for the calm faces only.
        /// </summary>
        public static bool IsHard(Expression expression)
        {
            return expression == Expression.Surprised || expression == Expression.Scared || expression == Expression.Attack ||
                   expression == Expression.Dizzy || expression == Expression.KnockedOut;
        }

        /// <summary>
        /// How long a change from <paramref name="from"/> to <paramref name="to"/> waits:
        /// 0 for a hard reaction (and coming out of one), up to MaxDelay (by
        /// <paramref name="roll"/> 0..1) for a calm one.
        /// </summary>
        public static float DelayFor(Expression from, Expression to, float roll)
        {
            return IsHard(to) || IsHard(from) ? 0f : Mathf.Clamp01(roll) * MaxDelay;
        }

        /// <summary>
        /// The variant of <paramref name="expression"/> a voter of <paramref name="temperament"/>
        /// shows, rolled from <paramref name="random"/> (the voter's own stream). Leaving with
        /// its vote, one voter beams and waves, the next looks content, relieved, smug or just
        /// bored; in the queue and in the booth it is the same. Hard reactions stay as they are.
        /// </summary>
        public static MoodLook LookFor(Expression expression, in VoterTemperament temperament, System.Random random)
        {
            float e = temperament.Expressiveness;
            float c = temperament.Cheer;
            float lively = temperament.Liveliness;
            if (IsHard(expression))
            {
                return MoodLook.Of(expression, Mathf.Max(e, 0.95f));
            }

            bool moves = random.NextDouble() < lively;
            switch (expression)
            {
                case Expression.Happy:
                    // Leaving with the vote: glad in one way or another - never bored or sad (#3516 test).
                    switch (Pick(random, 1f + 2f * c, 2f, 1f, 1f))
                    {
                        case 0:
                            return MoodLook.Of(Expression.Happy, e, temperament.SpecialEyes, true,
                                moves ? HandPose.Wave : HandPose.Relaxed, random.NextDouble() < lively ? BodyMotion.Hop : BodyMotion.Breathe);
                        case 1:
                            // Content: a small smile.
                            return MoodLook.Of(Expression.Happy, Mathf.Lerp(0.3f, 0.5f, (float)random.NextDouble()), false, false, HandPose.Relaxed, BodyMotion.Breathe);
                        case 2:
                            // Relieved: done, phew - a soft smile, the lids half down, the brows a little up
                            // (both evenly: inner ends up would read as sad).
                            MoodLook relieved = MoodLook.Of(Expression.Happy, 0.45f, false, false, HandPose.Relaxed, BodyMotion.Breathe);
                            relieved.Delta = new FaceParams { BrowY = -3f, LidTop = 0.25f };
                            return relieved;
                        default:
                            // Smug: a triumph, toned down.
                            return MoodLook.Of(Expression.Triumph, 0.6f, false, false,
                                moves && random.NextDouble() < 0.5 ? HandPose.ThumbUp : HandPose.Relaxed, BodyMotion.Puff);
                    }

                case Expression.Neutral:
                    // Walking to the booth, a short wait: calm - boredom comes in the queue only.
                    switch (Pick(random, 2f, 1f + c, 0.5f))
                    {
                        case 0:
                            // Each one's resting face: a little up or down at the corners.
                            MoodLook neutral = MoodLook.Of(Expression.Neutral, 1f);
                            neutral.Delta = new FaceParams { MouthCurve = (c - 0.5f) * 0.35f, LidTop = (0.5f - temperament.Patience) * 0.15f };
                            return neutral;
                        case 1:
                            return MoodLook.Of(Expression.Happy, 0.25f, false, false, HandPose.Relaxed, BodyMotion.Breathe);
                        default:
                            return MoodLook.Of(Expression.Suspicious, 0.25f, false, false, HandPose.Relaxed, BodyMotion.Breathe);
                    }

                case Expression.Bored:
                    switch (Pick(random, 1f, 1f, 2f * (1f - temperament.Patience)))
                    {
                        case 0:
                            return MoodLook.Of(Expression.Bored, e, true, true, moves ? HandPose.Hanging : HandPose.Relaxed, BodyMotion.Slump);
                        case 1:
                            return MoodLook.Of(Expression.Bored, 0.6f, true, true, moves ? HandPose.OnHips : HandPose.Relaxed, BodyMotion.Breathe);
                        default:
                            // Impatient rather than bored.
                            return MoodLook.Of(Expression.Annoyed, 0.55f, true, false, HandPose.OnHips, moves ? BodyMotion.Tap : BodyMotion.Breathe);
                    }

                case Expression.Focused:
                    switch (Pick(random, 2f, 1.5f, 0.5f))
                    {
                        case 0:
                            return MoodLook.Of(Expression.Focused, e);
                        case 1:
                            MoodLook calm = MoodLook.Of(Expression.Focused, 0.55f, true, false);
                            calm.Delta = new FaceParams { Tongue = -0.4f };
                            return calm;
                        default:
                            return MoodLook.Of(Expression.Confused, 0.4f, false, false, HandPose.Write, BodyMotion.Lean);
                    }

                case Expression.Annoyed:
                    return random.NextDouble() < 0.6
                        ? MoodLook.Of(Expression.Annoyed, e, true, true, moves ? HandPose.OnHips : HandPose.Relaxed)
                        : MoodLook.Of(Expression.Annoyed, 0.6f, true, false, HandPose.Relaxed, BodyMotion.Breathe);

                case Expression.Sad:
                    return random.NextDouble() < 0.6
                        ? MoodLook.Of(Expression.Sad, e, true, true, moves ? HandPose.WipeTears : HandPose.Relaxed)
                        : MoodLook.Of(Expression.Sad, 0.55f, false, false, HandPose.Relaxed, BodyMotion.Slump);

                case Expression.Triumph:
                    return random.NextDouble() < 0.4 + 0.3f * c
                        ? MoodLook.Of(Expression.Triumph, e, true, true, moves ? HandPose.ThumbUp : HandPose.Relaxed)
                        : MoodLook.Of(Expression.Happy, 0.8f, temperament.SpecialEyes, true,
                            moves ? HandPose.Wave : HandPose.Relaxed, random.NextDouble() < lively ? BodyMotion.Hop : BodyMotion.Breathe);

                default:
                    // Suspicious, confused: the same face, as strong as the voter plays it.
                    return MoodLook.Of(expression, e, true, true, moves ? (HandPose?)null : HandPose.Relaxed);
            }
        }

        /// <summary>
        /// A short glance or smirk on top of a calm <paramref name="face"/>: kind 0 looks to
        /// <paramref name="side"/> (-1 / +1), kind 1 smirks to that side.
        /// </summary>
        public static FaceParams Fidget(FaceParams face, int kind, float side)
        {
            if (kind == 0)
            {
                face.LookX = side * 0.8f;
                face.LookY = Mathf.Min(face.LookY, 0f) - 0.15f;
            }
            else
            {
                face.MouthCurve += 0.35f;
                face.MouthSkew = side * 0.5f;
                face.LidBottom += 0.1f;
            }

            return face;
        }

        /// <summary>An index into <paramref name="weights"/>, each as likely as its weight (negative = 0).</summary>
        public static int Pick(System.Random random, params float[] weights)
        {
            float total = 0f;
            foreach (float weight in weights)
            {
                total += Mathf.Max(0f, weight);
            }

            float roll = (float)random.NextDouble() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= Mathf.Max(0f, weights[i]);
                if (roll < 0f)
                {
                    return i;
                }
            }

            return weights.Length - 1;
        }

        /// <summary>The priorities of the concept (ExpressionDefaults), indexed by Expression.</summary>
        public static int[] DefaultPriorities()
        {
            s_DefaultPriorities ??= ReadDefaultPriorities();
            return (int[])s_DefaultPriorities.Clone();
        }

        private static int[] s_DefaultPriorities;

        private static int[] ReadDefaultPriorities()
        {
            var values = (Expression[])System.Enum.GetValues(typeof(Expression));
            var priorities = new int[values.Length];
            ExpressionPreset preset = UnityEngine.ScriptableObject.CreateInstance<ExpressionPreset>();
            try
            {
                foreach (Expression expression in values)
                {
                    ExpressionDefaults.Apply(preset, expression);
                    priorities[(int)expression] = preset.Priority;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
            }

            return priorities;
        }

        /// <summary>True for the reactions to a hit that wait until the fright is over.</summary>
        private static bool IsHitReaction(Expression expression)
        {
            return expression == Expression.Scared || expression == Expression.Attack || expression == Expression.Dizzy;
        }

        private static void Consider(ref Expression best, bool applies, Expression candidate, IReadOnlyList<int> priorities)
        {
            if (applies && Priority(candidate, priorities) >= Priority(best, priorities))
            {
                best = candidate;
            }
        }

        private static int Priority(Expression expression, IReadOnlyList<int> priorities)
        {
            int index = (int)expression;
            return priorities != null && index < priorities.Count ? priorities[index] : 0;
        }
    }
}
