using System;
using UnityEngine;

namespace PoliticalShift
{
    /**
     * The noises of a fight that someone nearby can hear (#3577): a hit of the player's
     * weapons on a voter or a guard, the squeak of the hammer, a voter going down. Whoever
     * makes one reports it here (Make) with where it is and how loud; the guards on duty
     * listen (GuardHearing) and turn to look.
     *
     * Loudness is a factor on a listener's hearing range: 1 = an ordinary hit, heard as far
     * as the range goes. The bus itself knows nothing about who listens or what a wall does.
     */
    public static class GameNoise
    {
        /// <summary>A hit of the player's weapons that counted (a blow, a punch, a dart, the stream).</summary>
        public const float Hit = 1f;

        /// <summary>
        /// A hit on somebody who is already wet, nerfed or lying on the floor (#3658): no cry, only
        /// the hit itself - heard half as far.
        /// </summary>
        public const float RepeatHit = 0.5f;

        /// <summary>The squeak of the squeaky hammer - shrill, it carries a bit farther.</summary>
        public const float Squeak = 1.25f;

        /// <summary>A voter falling to the floor, knocked out.</summary>
        public const float Fall = 1f;

        /// <summary>A noise was made: where, and how loud (a factor on the hearing range).</summary>
        public static event Action<Vector3, float> Made;

        /// <summary>Reports a noise at <paramref name="point"/>. A loudness of 0 or less is no noise.</summary>
        public static void Make(Vector3 point, float loudness)
        {
            if (loudness > 0f)
            {
                Made?.Invoke(point, loudness);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetListeners()
        {
            Made = null;
        }
    }
}
