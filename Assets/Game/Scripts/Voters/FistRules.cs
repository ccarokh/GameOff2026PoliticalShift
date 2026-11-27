using System;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>
    /// What the player's fists do (#3552) - a proposal, not confirmed yet, so every value is a
    /// setting (ToolModels.Fists): reach, aim, rhythm, how far a punch shoves and how long the
    /// voter staggers, whether a defiant one hits back.
    /// </summary>
    [Serializable]
    public class FistSettings
    {
        [Tooltip("How far a fist reaches from the camera (m) - shorter than the hammer.")]
        [Min(0.1f)]
        public float Range = 1.5f;

        [Tooltip("Radius of the sphere cast (m) - how forgiving the aim is.")]
        [Min(0.01f)]
        public float Radius = 0.25f;

        [Tooltip("Seconds between two punches - no endless hammering away.")]
        [Min(0f)]
        public float Cooldown = 0.55f;

        [Tooltip("Seconds of one punch (out and back).")]
        [Min(0.05f)]
        public float PunchSeconds = 0.25f;

        [Tooltip("How fast the punch clips play (#3552: the mocap of Punch_Jab / Punch_Cross; 1 = as recorded).")]
        [Min(0.1f)]
        public float ClipSpeed = 1.6f;

        [Tooltip("Where in the jab (0..1 of the clip) the fist is out all the way: the hit lands then.")]
        [Range(0f, 1f)]
        public float JabHitAt = 0.27f;

        [Tooltip("Where in the cross (0..1 of the clip) the fist is out all the way: the hit lands then.")]
        [Range(0f, 1f)]
        public float CrossHitAt = 0.28f;

        [Tooltip("How far a punch shoves the voter back along the NavMesh (m).")]
        [Min(0f)]
        public float ShoveDistance = 0.45f;

        [Tooltip("Seconds the shove takes.")]
        [Min(0.01f)]
        public float ShoveSeconds = 0.15f;

        [Tooltip("Seconds the voter staggers after a punch (at most the hammer's stagger).")]
        [Min(0f)]
        public float StaggerSeconds = 0.45f;

        [Tooltip("The short-tempered voters (the stayers of #3484) hit back, like after a hammer blow.")]
        public bool DefiantHitsBack = true;
    }

    /**
     * The rules of the fists (#3552) as pure functions, testable in EditMode. Weaker than the
     * hammer: a punch does no damage at all, it shoves and staggers, never knocks anybody out
     * and never sends anybody home. Only the short-tempered hit back (VoterFight) - since
     * #3484 those are the stayers, the ones who also keep fighting when they are nearly done.
     */
    public static class FistRules
    {
        /// <summary>
        /// The reaction to a punch: Ignored while down; a short-tempered voter that is not
        /// already fighting hits back (if <paramref name="stayersHitBack"/>); everybody else
        /// carries on. A fist does no damage, so what is left of the voter has no say here -
        /// only who it is. Since #3484 the short-tempered ones are the
        /// <paramref name="stayer"/>s, and a fearful voter never picks a fight.
        /// </summary>
        public static HitReaction ReactionTo(VoterType type, bool stayer, VoterState state, bool stayersHitBack)
        {
            if (state == VoterState.KnockedOut)
            {
                return HitReaction.Ignored;
            }

            bool canFight = state != VoterState.Fighting && !VoterStateMachine.IsHeadingOut(state);
            return stayersHitBack && stayer && type != VoterType.Fearful && canFight
                ? HitReaction.FightBack
                : HitReaction.CarryOn;
        }

        /// <summary>The hand of the next punch: the other one than last time.</summary>
        public static bool NextIsLeft(bool lastWasLeft) => !lastWasLeft;

        /// <summary>
        /// Seconds from the press until the punch lands (#3552): the fist is out all the way at
        /// <paramref name="hitAt"/> (0..1) of the clip of <paramref name="clipLength"/> seconds,
        /// played <paramref name="speed"/> times as fast.
        /// </summary>
        public static float HitDelay(float clipLength, float hitAt, float speed)
        {
            return Mathf.Max(0f, clipLength) * Mathf.Clamp01(hitAt) / Mathf.Max(0.1f, speed);
        }

        /// <summary>
        /// How far out the fist is (0 = in guard, 1 = all the way) at <paramref name="t"/>
        /// (0..1) of a punch: fast out in the first third, slower back.
        /// </summary>
        public static float Extension(float t)
        {
            t = Mathf.Clamp01(t);
            const float Out = 0.35f;
            if (t < Out)
            {
                float u = t / Out;
                return 1f - (1f - u) * (1f - u);
            }

            return 1f - Mathf.SmoothStep(0f, 1f, (t - Out) / (1f - Out));
        }
    }
}
