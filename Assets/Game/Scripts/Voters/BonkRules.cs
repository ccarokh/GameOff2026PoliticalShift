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

        /// <summary>
        /// Squirted with the water pistol (#3548) and hardly hurt yet: wet and annoyed, the voter
        /// carries on (#3678 - it used to walk home at once). The Push of the water.
        /// </summary>
        Soaked,

        /// <summary>
        /// Hit by a foam dart (#3550) and hardly hurt yet: annoyed, the voter carries on (#3678 -
        /// it used to walk home at once). The Push of the blaster.
        /// </summary>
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
     * - Every weapon carries its own damage (WeaponDamage, #3678: the fists 24, the hammer 16,
     *   a squirt of water 16, a foam dart 24), so the same hit goes much further on a small
     *   voter than on a big one. Every weapon goes over the same scale; water and darts no
     *   longer send a voter home at once.
     * - The scale is the damage TAKEN, as a share of the voter's health (#3678): under
     *   FightFrom (30 %) it is only annoyed - it shoves the player back (Push; Soaked or Nerfed
     *   at a distance) and carries on. From FightFrom it fights back (VoterFight), from
     *   FleeFrom (80 %) it runs - unless it is a stayer, and those fight to the end - and at
     *   100 % it is knocked out.
     * - Fearful voters (a fixed share of them) flee at the first hit whatever is left - they
     *   are the ones who make a crowd scatter.
     * - How a voter runs depends on what drove it off (FleeStyleRules).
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

        /// <summary>Damage of one blow of the squeaky hammer (#3678: three blows send a small voter running, four floor it).</summary>
        public const int DefaultBatDamage = 16;

        /// <summary>Damage of one punch (#3678): the player has to get close, so two send a small voter running.</summary>
        public const int DefaultFistDamage = 24;

        /// <summary>Damage of one squirt of the water pistol - one stream on one voter (#3678): three send a small voter running.</summary>
        public const int DefaultSplashDamage = 16;

        /// <summary>Damage of one foam dart (#3678): two send a small voter running.</summary>
        public const int DefaultDartDamage = 24;

        /// <summary>Share of voters who flee at the first hit, whatever is left of them.</summary>
        public const float DefaultFearfulShare = 0.18f;

        /// <summary>Share of the others who keep fighting from <see cref="DefaultFleeFrom"/> on instead of running.</summary>
        public const float DefaultStayerShare = 0.3f;

        /// <summary>From this share of its health taken, a voter fights back (#3678); below it a hit only annoys.</summary>
        public const float DefaultFightFrom = 0.3f;

        /// <summary>From this share of its health taken, a voter runs (#3678) - unless it is a stayer.</summary>
        public const float DefaultFleeFrom = 0.8f;

        /// <summary>Slack for the shares: 48 of 60 is 80 % taken, however the float rounds.</summary>
        private const float Slack = 1e-4f;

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

        /// <summary>The share of its health a voter has taken (0..1): <paramref name="taken"/> of <paramref name="max"/>.</summary>
        public static float Taken(int taken, int max) => max > 0 ? Mathf.Clamp01((float)taken / max) : 1f;

        /// <summary>
        /// The reaction to a hit after which the voter has <paramref name="taken"/> of its
        /// health (0..1, the share of damage taken, measured AFTER the hit, #3678).
        ///
        /// Down already: ignored. All of it taken: knocked out, whoever it is. A fearful voter
        /// runs at any hit (already running: it carries on). A normal voter is only annoyed
        /// under <paramref name="fightFrom"/> (Push: it shoves the player back), fights back
        /// from there, and from <paramref name="fleeFrom"/> runs - unless it is a
        /// <paramref name="stayer"/>, who fights on to the last point.
        ///
        /// A voter that is already doing what the reaction asks for just carries on, so a
        /// fight does not restart itself with every blow.
        /// </summary>
        public static HitReaction ReactionTo(VoterType type, float taken, VoterState state, bool stayer,
            float fightFrom = DefaultFightFrom, float fleeFrom = DefaultFleeFrom)
        {
            if (state == VoterState.KnockedOut)
            {
                return HitReaction.Ignored;
            }

            if (taken >= 1f - Slack)
            {
                return HitReaction.KnockOut;
            }

            if (type == VoterType.Fearful)
            {
                return state == VoterState.Fleeing ? HitReaction.CarryOn : HitReaction.Flee;
            }

            if (taken < Mathf.Clamp01(fightFrom) - Slack)
            {
                // Hardly hurt - and a voter that is already running or fighting does not stop
                // for a tap to shove back.
                return state == VoterState.Fleeing || state == VoterState.Fighting
                    ? HitReaction.CarryOn
                    : HitReaction.Push;
            }

            if (taken >= Mathf.Clamp01(fleeFrom) - Slack && !stayer)
            {
                return state == VoterState.Fleeing ? HitReaction.CarryOn : HitReaction.Flee;
            }

            return state == VoterState.Fighting || state == VoterState.Fleeing
                ? HitReaction.CarryOn
                : HitReaction.FightBack;
        }

        /// <summary>
        /// The reaction as the weapon of the hit shows it (#3678): a voter hardly hurt by water
        /// or a dart can't shove a player who stands metres away - it is Soaked or Nerfed and
        /// carries on. Everything else is the same for every weapon.
        /// </summary>
        public static HitReaction ForWeapon(HitReaction reaction, PoliticalShift.Tools.PlayerAttack weapon)
        {
            if (reaction != HitReaction.Push)
            {
                return reaction;
            }

            return weapon switch
            {
                PoliticalShift.Tools.PlayerAttack.Water => HitReaction.Soaked,
                PoliticalShift.Tools.PlayerAttack.Dart => HitReaction.Nerfed,
                _ => HitReaction.Push,
            };
        }

        /// <summary>
        /// How many hits of <paramref name="damage"/> a voter of <paramref name="maxHp"/> takes
        /// until it has taken <paramref name="share"/> of its health (#3678) - for the settings'
        /// tooltips and the tests: from 30 % it fights, from 80 % it runs, at 100 % it is down.
        /// </summary>
        public static int HitsUntil(float share, int damage, int maxHp)
        {
            if (damage <= 0)
            {
                return int.MaxValue;
            }

            int hits = 0;
            int taken = 0;
            while (Taken(taken, maxHp) < Mathf.Clamp01(share) - Slack)
            {
                taken += damage;
                hits++;
            }

            return hits;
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
