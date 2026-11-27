using UnityEngine;

namespace PoliticalShift.Tools
{
    /// <summary>What the player attacked with (#3561).</summary>
    public enum PlayerAttack
    {
        Punch,
        Hammer,
        Water,
        Dart,
    }

    /**
     * Something besides the voters that the player's weapons can hit (#3561): the guards -
     * the election supervisor and the guard at his post. The weapons look for it on the
     * first thing they hit (PlayerWeapons.AttackTarget): a punch, a hammer blow, the water
     * stream (once per stream) or a foam dart the player shot. During a truce nothing is
     * passed on.
     */
    public interface IPlayerAttackTarget
    {
        /// <param name="attack">What hit it.</param>
        /// <param name="playerEye">The player's eye when the attack went off.</param>
        /// <param name="point">Where it was hit (world).</param>
        void TakePlayerAttack(PlayerAttack attack, Vector3 playerEye, Vector3 point);
    }
}
