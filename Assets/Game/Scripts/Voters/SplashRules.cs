using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>What a squirted voter shows at one moment (#3609, SplashRules.PhaseAt).</summary>
    public enum SplashPhase
    {
        None,

        /// <summary>Arms up in front of the face, leaning back, a frightened face.</summary>
        Flinch,

        /// <summary>Shaking the water off, an indignant face.</summary>
        ShakeOff,
    }

    /**
     * What a squirt of the water pistol shows on a voter (#3548, #3609), as pure functions
     * for EditMode tests: the flinch, the shaking off and the step back. What it does to the
     * voter is damage on the scale of every weapon since #3678 (BonkRules, WeaponDamage) -
     * a wet voter no longer walks home at once. It gets wet once; wet already, it only
     * flinches at more water.
     */
    public static class SplashRules
    {
        /// <summary>Seconds a voter flinches when the water hits it first (#3609): arms up in front of its face, it stands.</summary>
        public const float FlinchSeconds = 0.8f;

        /// <summary>Seconds it shakes the water off after the flinch (#3609), still standing, before it carries on.</summary>
        public const float ShakeSeconds = 0.75f;

        /// <summary>Seconds an already wet voter flinches at another squirt (#3609) - only the arms, no second effect.</summary>
        public const float AgainSeconds = 0.45f;

        /// <summary>
        /// Seconds after a flinch before a wet voter flinches again (#3609): the stream runs for as
        /// long as the button is held, and every new press is a new stream.
        /// </summary>
        public const float FlinchCooldown = 1.5f;

        /// <summary>How far a voter steps back from the water the first time (m, #3609) - with the jolt of its flinch.</summary>
        public const float RecoilDistance = 0.4f;

        /// <summary>How far it steps back at more water once it is wet (m, #3609).</summary>
        public const float RecoilAgainDistance = 0.15f;

        /// <summary>Seconds the step back takes (#3609): as long as the jolt.</summary>
        public const float RecoilSeconds = 0.3f;

        /// <summary>How far a voter steps back at a squirt (#3609, RecoilDistance / RecoilAgainDistance).</summary>
        public static float RecoilFor(bool first) => first ? RecoilDistance : RecoilAgainDistance;

        /// <summary>
        /// Which way a voter at <paramref name="voter"/> steps back from water out of
        /// <paramref name="from"/> (#3609): away from it, on the floor. Straight from above or
        /// without a source: back from where it faces (<paramref name="forward"/>).
        /// </summary>
        public static Vector3 RecoilDirection(Vector3 voter, Vector3? from, Vector3 forward)
        {
            Vector3 away = from.HasValue ? voter - from.Value : -forward;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f)
            {
                away = -forward;
                away.y = 0f;
            }

            return away.sqrMagnitude < 1e-8f ? Vector3.zero : away.normalized;
        }

        /// <summary>Seconds the voter stands still for its reaction (#3609): the first time flinch and shake, after that the short flinch.</summary>
        public static float StandSeconds(bool first) => first ? FlinchSeconds + ShakeSeconds : AgainSeconds;

        /// <summary>
        /// Whether an already wet voter flinches at another squirt (#3609): not lying knocked out,
        /// and not within FlinchCooldown of its last flinch (<paramref name="sinceLast"/> s ago).
        /// Its vote and its way home don't change - that was the first squirt.
        /// </summary>
        public static bool FlinchesAgain(bool wet, VoterState state, float sinceLast)
        {
            return wet && state != VoterState.KnockedOut && sinceLast >= FlinchCooldown;
        }

        /// <summary>
        /// What the reaction shows <paramref name="since"/> s after the squirt (#3609): the flinch,
        /// then - the first time only - the shaking off, then nothing (back to the mood).
        /// </summary>
        public static SplashPhase PhaseAt(float since, bool first)
        {
            if (since < 0f)
            {
                return SplashPhase.None;
            }

            if (!first)
            {
                return since < AgainSeconds ? SplashPhase.Flinch : SplashPhase.None;
            }

            if (since < FlinchSeconds)
            {
                return SplashPhase.Flinch;
            }

            return since < FlinchSeconds + ShakeSeconds ? SplashPhase.ShakeOff : SplashPhase.None;
        }
    }
}
