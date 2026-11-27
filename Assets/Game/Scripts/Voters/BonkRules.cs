using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>How a voter reacts to being hit. The player can't tell from the outside.</summary>
    public enum VoterType
    {
        /// <summary>Reacts to how much of its health is left (BonkRules.ReactionTo).</summary>
        Normal,

        /// <summary>Runs out of the building after the first hit, however much health is left.</summary>
        Fearful,
    }

    /// <summary>What a hit does to a voter.</summary>
    public enum HitReaction
    {
        /// <summary>The hit doesn't count (the voter is already down).</summary>
        Ignored,

        /// <summary>Counted, but the voter carries on.</summary>
        CarryOn,

        /// <summary>The voter runs out of the building.</summary>
        Flee,

        /// <summary>The voter falls over, lies still for a moment and flees afterwards.</summary>
        KnockOut,

        /// <summary>The voter draws a bat and goes for the player (VoterFight).</summary>
        FightBack,

        /// <summary>Squirted with the water pistol (#3548): wet, the voter quietly walks home (SplashRules).</summary>
        Soaked,

        /// <summary>Hit by a foam dart (#3550): annoyed, the voter walks home (NerfRules).</summary>
        Nerfed,

        /// <summary>
        /// Barely scratched (#3484): the voter shoves the player back once and carries on with
        /// whatever it was doing. The answer of somebody big to a tap with a light weapon.
        /// </summary>
        Push,
    }

    /**
     * The rules of hitting a voter as pure functions, testable in EditMode (#3484).
     *
     * A voter has hit points instead of a fixed number of hits, and how it reacts follows the
     * PERCENTAGE it has left after the hit. That ties the two things the player can see - how
     * big somebody is, and what he is swinging - into one answer:
     *
     * - Health comes from the body (HpFor): the narrowest, shortest voter of the catalog has
     *   MinHp, the widest and tallest MaxHp, width and height counting the same. The numbers
     *   are never shown; the player reads them off the body.
     * - Every weapon carries its own damage (the hammer 25), so the same swing goes much
     *   further on a small voter than on a big one.
     * - Fearful voters (a fixed share of them) flee at the first hit whatever is left - they
     *   are the ones who make a crowd scatter.
     * - A normal voter with nearly all of its health left (PushFrom) is not hurt, it is
     *   annoyed: it shoves the player back and carries on. Below that it fights back, and
     *   under FleeBelow it runs - unless it is a stayer, and those fight to the end.
     *
     * The thresholds, the shares and the damage are all settings, because the whole point of
     * the ticket is that they can be tuned: BonkRules only says what follows from them.
     */
    public static class BonkRules
    {
        /// <summary>Health of the smallest voter in the room.</summary>
        public const int DefaultMinHp = 60;

        /// <summary>Health of the biggest voter in the room.</summary>
        public const int DefaultMaxHp = 140;

        /// <summary>Damage of the wooden bat - the hammer since #3547.</summary>
        public const int DefaultBatDamage = 25;

        /// <summary>Share of voters who flee at the first hit, whatever is left of them.</summary>
        public const float DefaultFearfulShare = 0.18f;

        /// <summary>Share of the others who keep fighting below <see cref="DefaultFleeBelow"/> instead of running.</summary>
        public const float DefaultStayerShare = 0.3f;

        /// <summary>From this much health left, a hit only pushes the player back.</summary>
        public const float DefaultPushFrom = 0.8f;

        /// <summary>Below this much health left, a voter runs - unless it is a stayer.</summary>
        public const float DefaultFleeBelow = 0.2f;

        /// <summary>How far (m) a push shoves the player back.</summary>
        public const float DefaultPushDistance = 1.5f;

        /// <summary>Seconds the push takes.</summary>
        public const float DefaultPushSeconds = 0.18f;

        /// <summary>
        /// The health of a voter whose body is <paramref name="size"/> (width and height in m)
        /// in a room of bodies from <paramref name="smallest"/> to <paramref name="biggest"/>:
        /// <paramref name="minHp"/> for the smallest, <paramref name="maxHp"/> for the biggest,
        /// width and height counting the same. Outside the range it clamps, so a body the
        /// catalog never makes cannot break the scale.
        /// </summary>
        public static int HpFor(Vector2 size, Vector2 smallest, Vector2 biggest, int minHp, int maxHp)
        {
            float width = Fraction(size.x, smallest.x, biggest.x);
            float height = Fraction(size.y, smallest.y, biggest.y);
            int low = Mathf.Max(1, Mathf.Min(minHp, maxHp));
            int high = Mathf.Max(low, Mathf.Max(minHp, maxHp));
            return Mathf.RoundToInt(Mathf.Lerp(low, high, 0.5f * (width + height)));
        }

        /// <summary>
        /// The type of a new voter: <paramref name="fearfulShare"/> of them are fearful,
        /// everybody else is normal. <paramref name="roll"/> is a random number in [0, 1).
        /// </summary>
        public static VoterType RollType(float fearfulShare, float roll)
        {
            return roll < Mathf.Clamp01(fearfulShare) ? VoterType.Fearful : VoterType.Normal;
        }

        /// <summary>
        /// Whether this voter is one of the <paramref name="stayerShare"/> who keep fighting
        /// below the flee threshold instead of running. Rolled once per voter, so the same one
        /// behaves the same way all the way down.
        /// </summary>
        public static bool RollStayer(float stayerShare, float roll)
        {
            return roll < Mathf.Clamp01(stayerShare);
        }

        /// <summary>
        /// The reaction to a hit that left <paramref name="remaining"/> of the voter's health
        /// (0..1, measured AFTER the damage).
        ///
        /// Down already: ignored. Nothing left: knocked out, whoever it is. A fearful voter
        /// runs at any hit (already running: it carries on). A normal voter is pushed back
        /// while it still has <paramref name="pushFrom"/> of its health, fights back below
        /// that, and under <paramref name="fleeBelow"/> runs - unless it is a
        /// <paramref name="stayer"/>, who fights on to the last point.
        ///
        /// A voter that is already doing what the reaction asks for just carries on, so a
        /// fight does not restart itself with every blow.
        /// </summary>
        public static HitReaction ReactionTo(VoterType type, float remaining, VoterState state, bool stayer,
            float pushFrom = DefaultPushFrom, float fleeBelow = DefaultFleeBelow)
        {
            if (state == VoterState.KnockedOut)
            {
                return HitReaction.Ignored;
            }

            if (remaining <= 0f)
            {
                return HitReaction.KnockOut;
            }

            if (type == VoterType.Fearful)
            {
                return state == VoterState.Fleeing ? HitReaction.CarryOn : HitReaction.Flee;
            }

            if (remaining >= Mathf.Clamp01(pushFrom))
            {
                // Hardly hurt - and a voter that is already running or fighting does not stop
                // for a tap to shove back.
                return state == VoterState.Fleeing || state == VoterState.Fighting
                    ? HitReaction.CarryOn
                    : HitReaction.Push;
            }

            if (remaining < Mathf.Clamp01(fleeBelow) && !stayer)
            {
                return state == VoterState.Fleeing ? HitReaction.CarryOn : HitReaction.Flee;
            }

            return state == VoterState.Fighting || state == VoterState.Fleeing
                ? HitReaction.CarryOn
                : HitReaction.FightBack;
        }

        /// <summary>
        /// Whether the player may swing the bat now: the bat is in hand (tool slot), input on,
        /// not in a booth (camera handed away), not during a fade, not paused, not looking at
        /// something usable (the button belongs to that), and the cooldown since the last swing
        /// is over.
        /// </summary>
        public static bool CanSwing(bool inHand, bool inputEnabled, bool cameraFocused, bool fading, bool paused,
            bool lookingAtUsable, float sinceLastSwing, float cooldown)
        {
            return inHand && inputEnabled && !cameraFocused && !fading && !paused
                   && !lookingAtUsable && sinceLastSwing >= cooldown;
        }

        private static float Fraction(float value, float from, float to)
        {
            return Mathf.Approximately(from, to) ? 0.5f : Mathf.Clamp01((value - from) / (to - from));
        }
    }
}
