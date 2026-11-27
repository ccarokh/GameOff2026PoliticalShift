using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The rules of the voter with the blaster and his dart battle, as pure functions for
     * EditMode tests (Flashmob runs them):
     *
     * - Once the player owns a dart blaster, every new voter may be the voter with the blaster
     *   (Chance) - never two at a time, never while a battle runs.
     * - Hit by the player's dart, he starts the battle: every voter within Radius that is free
     *   to (in the queue or on its way to a booth) joins in.
     * - It is over once nobody is armed any more - the supervisor takes one blaster after the
     *   other, the player's last of all or whenever he gets to him.
     * - The player's blaster stays taken for the rest of that day.
     */
    public static class FlashmobRules
    {
        public const float DefaultChance = 0.01f;

        public const float DefaultRadius = 12f;

        /// <summary>
        /// Whether a new voter is the voter with the blaster: the player owns one, there is no
        /// such voter around and no battle running, and <paramref name="roll"/> (0..1) is below
        /// <paramref name="chance"/>.
        /// </summary>
        public static bool IsBlasterVoter(bool playerOwnsBlaster, bool oneAround, bool battleRunning, float roll, float chance)
        {
            return playerOwnsBlaster && !oneAround && !battleRunning && roll < chance;
        }

        /// <summary>A voter at <paramref name="voter"/> is close enough to <paramref name="origin"/> to join in (flat distance).</summary>
        public static bool InRadius(Vector3 origin, Vector3 voter, float radius)
        {
            Vector3 d = voter - origin;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        /// <summary>Free to join the battle: in the queue or on its way to a booth (not voting, leaving, fighting or down).</summary>
        public static bool CanJoin(VoterState state, bool nerfedOrWet)
        {
            return !nerfedOrWet && (state == VoterState.Waiting || state == VoterState.WalkingToBooth);
        }

        /// <summary>The battle is over once nobody is armed any more.</summary>
        public static bool IsOver(int stillArmed)
        {
            return stillArmed <= 0;
        }

        /// <summary>Seconds until a shooter's next dart: between <paramref name="min"/> and <paramref name="max"/> by <paramref name="roll"/>.</summary>
        public static float NextShotSeconds(float roll, float min, float max)
        {
            return Mathf.Lerp(Mathf.Min(min, max), Mathf.Max(min, max), Mathf.Clamp01(roll));
        }

        /// <summary>
        /// Where to aim to hit <paramref name="target"/> from <paramref name="from"/> with a dart
        /// of <paramref name="speed"/> m/s that falls with <paramref name="gravity"/> m/s²: a
        /// little above it, by as much as the dart drops on the way.
        /// </summary>
        public static Vector3 AimPoint(Vector3 from, Vector3 target, float speed, float gravity)
        {
            float seconds = Vector3.Distance(from, target) / Mathf.Max(0.1f, speed);
            return target + Vector3.up * (0.5f * Mathf.Abs(gravity) * seconds * seconds);
        }

        /// <summary>The index of the point nearest to <paramref name="from"/> (flat), -1 if there is none.</summary>
        public static int Nearest(Vector3 from, System.Collections.Generic.IReadOnlyList<Vector3> points)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 d = points[i] - from;
                d.y = 0f;
                if (d.sqrMagnitude < bestDistance)
                {
                    bestDistance = d.sqrMagnitude;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>The player's blaster is taken on <paramref name="today"/>: it was taken that same day (election).</summary>
        public static bool IsBlasterTaken(int? takenOn, int today)
        {
            return takenOn.HasValue && takenOn.Value == today;
        }
    }
}
