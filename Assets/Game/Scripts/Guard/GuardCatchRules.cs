using System;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>Where the election supervisor is while the polling station is open (#3526).</summary>
    public enum GuardPhase
    {
        /// <summary>At his check-in post: he stands in the corridor and watches the hall.</summary>
        AtPost,

        /// <summary>On his way between the post and the break room - on duty, but only looking where he goes.</summary>
        Walking,

        /// <summary>In the break room, out of the corridor: he notices nothing that happens in the hall.</summary>
        OnBreak,
    }

    /// <summary>
    /// What the supervisor notices of a brawl in the corridor by day (#3526) and what being
    /// caught costs in time. A section of the <see cref="GuardDaySettings"/> asset.
    /// </summary>
    [Serializable]
    public class GuardWatchSettings
    {
        [Tooltip("How far (m) he makes out somebody swinging a bat. Farther down the corridor he sees nothing.")]
        [Min(0f)]
        public float SightRange = 18f;

        [Tooltip("Half his view while he walks (degrees). At his post he watches the whole hall, so this does not apply there.")]
        [Range(0f, 180f)]
        public float WalkHalfAngle = 80f;

        [Tooltip("This close (m) he notices an attack even behind his back - but never through a wall.")]
        [Min(0f)]
        public float Earshot = 4f;

        [Tooltip("Seconds after his break in which he is still putting his mug down: a beat to stop swinging.")]
        [Min(0f)]
        public float GraceSeconds = 1f;

        [Tooltip("Seconds he has to have had the player in sight before a swing counts: nobody is convicted the moment he peeks round the corner. Independent of the grace after his break.")]
        [Min(0f)]
        public float SightBufferSeconds = 1f;

        [Tooltip("Seconds after a catch before the same brawl can get the player caught again.")]
        [Min(0f)]
        public float CatchCooldownSeconds = 12f;

        [Tooltip("Seconds he stands still and stares at the player after catching them.")]
        [Min(0f)]
        public float StareSeconds = 2.5f;
    }

    /**
     * When the election supervisor catches the player hitting somebody in the corridor
     * during the voting day (#3526) - the bat's only risk.
     *
     * The rule, in the terms the player can read off the HUD and the room:
     * - On his break (GuardPhase.OnBreak) he notices nothing at all, however close it
     *   happens: the break room is behind a wall and the corridor is the player's.
     * - Right after the break (GraceSeconds) he is still looking at his coffee.
     * - Nothing is ever noticed through a wall (clearLine): a free line from his eyes to
     *   what happened is the first condition, at any distance. Other people never block
     *   that line - only the building does (ElectionSupervisor.HasClearLineTo).
     * - At his post he watches the whole hall: everything he has a line to within
     *   SightRange gets the player caught, whichever way he happens to face.
     * - While he walks he only sees what lies within WalkHalfAngle of his way; behind his
     *   back it has to happen within Earshot - then he hears it.
     * - He needs a moment to take in what he is looking at: nothing counts until he has had
     *   the player in sight for SightBufferSeconds without a break in the line, so a swing
     *   while he is only just peeking round the corner is free. This buffer and the grace
     *   after his break are independent - one is "he just got up from his coffee", the other
     *   "he has only just come into view".
     * - One catch per incident: nothing for CatchCooldownSeconds afterwards, so a brawl in
     *   front of him is one catch, not five.
     *
     * Pure C#, no scene objects: tested in GuardCatchRulesTests.
     */
    public static class GuardCatchRules
    {
        /// <summary>Half the angle he covers while standing at his post: everything around him.</summary>
        public const float PostHalfAngle = 180f;

        /// <summary>
        /// Whether he is on duty in the corridor right now: not on his break, and the grace
        /// after it is over. <paramref name="sinceBreakEnded"/> is in seconds (large at his post).
        /// </summary>
        public static bool IsWatching(GuardPhase phase, float sinceBreakEnded, float graceSeconds)
        {
            return phase != GuardPhase.OnBreak && sinceBreakEnded >= graceSeconds;
        }

        /// <summary>Half the angle he covers in <paramref name="phase"/>: the whole hall at his post, his way while walking.</summary>
        public static float ScanHalfAngle(GuardPhase phase, float walkHalfAngle)
        {
            return phase == GuardPhase.AtPost ? PostHalfAngle : Mathf.Clamp(walkHalfAngle, 0f, PostHalfAngle);
        }

        /// <summary>
        /// Whether he notices an attack <paramref name="distance"/> m away, <paramref name="angle"/>
        /// degrees off his facing, with (<paramref name="clearLine"/>) or without a free line to it.
        /// </summary>
        public static bool Notices(GuardPhase phase, float sinceBreakEnded, bool clearLine, float distance, float angle,
            GuardWatchSettings settings)
        {
            if (settings == null || !clearLine || !IsWatching(phase, sinceBreakEnded, settings.GraceSeconds))
            {
                return false;
            }

            // Where he looks he makes it out as far as he can see; behind his back he only hears it.
            bool inView = angle <= ScanHalfAngle(phase, settings.WalkHalfAngle);
            float reach = Mathf.Max(0f, inView ? settings.SightRange : settings.Earshot);
            return distance <= reach;
        }

        /// <summary>
        /// He has been looking at the player long enough for a swing to count:
        /// <paramref name="sightSeconds"/> is how long he has been able to make them out
        /// without the line breaking (ElectionSupervisor counts it per frame).
        /// </summary>
        public static bool HasSightBuffer(float sightSeconds, float bufferSeconds)
        {
            return sightSeconds >= bufferSeconds;
        }

        /// <summary>
        /// As <see cref="Notices"/>, plus the two timers: no second catch within
        /// CatchCooldownSeconds of the last one (<paramref name="sinceLastCatch"/>), and
        /// nothing at all until he has had the player in sight for SightBufferSeconds
        /// (<paramref name="sightSeconds"/>; left out = he has been looking all along).
        /// </summary>
        public static bool IsCatch(GuardPhase phase, float sinceBreakEnded, bool clearLine, float distance, float angle,
            float sinceLastCatch, GuardWatchSettings settings, float sightSeconds = float.PositiveInfinity)
        {
            if (settings == null || sinceLastCatch < settings.CatchCooldownSeconds
                || !HasSightBuffer(sightSeconds, settings.SightBufferSeconds))
            {
                return false;
            }

            return Notices(phase, sinceBreakEnded, clearLine, distance, angle, settings);
        }
    }
}
