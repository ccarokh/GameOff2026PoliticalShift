using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>When a voter shoves the player out of its way (#3499); set on the VoterSpawner, handed to every voter.</summary>
    [Serializable]
    public class VoterShoveSettings
    {
        [Tooltip("Shove after the player got in the way this many times within the window below. 0 = only the time rule.")]
        [Min(0)]
        public int BlocksToShove = 2;

        [Tooltip("Seconds the blocks above are counted in.")]
        [Min(0.1f)]
        public float BlockWindowSeconds = 5f;

        [Tooltip("Shove after the player stood in the way this long without a break. 0 = only the count rule.")]
        [Min(0f)]
        public float BlockedSecondsToShove = 1f;

        [Tooltip("A block only counts after it lasted this long (s) - brushing past is no block.")]
        [Min(0f)]
        public float MinBlockSeconds = 0.3f;

        [Tooltip("A free moment shorter than this (s) does not end a block.")]
        [Min(0f)]
        public float GapSeconds = 0.5f;

        [Tooltip("Free space (m) between voter and player below which the player counts as in the way.")]
        [Min(0f)]
        public float BlockDistance = 0.45f;

        [Tooltip("Free space (m) at which voter and player touch: contact on the way counts as a block even if the voter does not slow down.")]
        [Min(0f)]
        public float ContactDistance = 0.08f;

        [Tooltip("How far ahead (m, centre to centre) a voter on its way looks for the player standing on its path, to step round.")]
        [Min(0f)]
        public float LookAhead = 2.2f;

        [Tooltip("Free space (m) a voter keeps to the player when walking past.")]
        [Min(0f)]
        public float PassClearance = 0.2f;

        [Tooltip("Sideways speed of stepping round the player, as a share of the voter's walk speed. 0 = no stepping round.")]
        [Min(0f)]
        public float SidestepShare = 0.9f;

        [Tooltip("How far (m) the shove moves the player sideways - never through walls or off the NavMesh.")]
        [Min(0f)]
        public float ShoveDistance = 1f;

        [Tooltip("Seconds the shove takes.")]
        [Min(0.01f)]
        public float ShoveSeconds = 0.25f;

        [Tooltip("Seconds after a shove before the same voter counts blocks again.")]
        [Min(0f)]
        public float CooldownSeconds = 2f;
    }

    /**
     * The rule "the player is in this voter's way too often" (#3499), fed every frame with
     * whether the player blocks the voter right now. It answers true once the player was in
     * the way BlocksToShove times within BlockWindowSeconds, or BlockedSecondsToShove in one
     * go. A block counts once it lasted MinBlockSeconds, and gaps shorter than GapSeconds
     * don't end it - so the jitter of the crowd avoidance neither inflates nor resets it.
     * Pure C#, no Unity objects: tested in VoterShoveRulesTests.
     */
    public sealed class PlayerBlockTracker
    {
        private readonly Queue<float> m_CountedAt = new();
        private bool m_InBlock;
        private bool m_Counted;
        private float m_BlockStart;
        private float m_LastBlocked;

        /// <summary>Number of blocks currently in the window.</summary>
        public int Blocks => m_CountedAt.Count;

        /// <summary>Feeds one frame: <paramref name="blocked"/> at time <paramref name="now"/> (s). True = shove now.</summary>
        public bool Update(bool blocked, float now, VoterShoveSettings settings)
        {
            if (blocked)
            {
                if (!m_InBlock)
                {
                    m_InBlock = true;
                    m_Counted = false;
                    m_BlockStart = now;
                }

                m_LastBlocked = now;
            }
            else if (m_InBlock && now - m_LastBlocked >= settings.GapSeconds)
            {
                m_InBlock = false;
            }

            if (m_InBlock && !m_Counted && m_LastBlocked - m_BlockStart >= settings.MinBlockSeconds)
            {
                m_Counted = true;
                m_CountedAt.Enqueue(m_LastBlocked);
            }

            while (m_CountedAt.Count > 0 && now - m_CountedAt.Peek() > settings.BlockWindowSeconds)
            {
                m_CountedAt.Dequeue();
            }

            bool tooOften = settings.BlocksToShove > 0 && m_CountedAt.Count >= settings.BlocksToShove;
            bool tooLong = settings.BlockedSecondsToShove > 0f && m_InBlock && blocked
                           && now - m_BlockStart >= settings.BlockedSecondsToShove;
            return tooOften || tooLong;
        }

        /// <summary>Forgets all blocks, e.g. after a shove.</summary>
        public void Reset()
        {
            m_CountedAt.Clear();
            m_InBlock = false;
            m_Counted = false;
        }
    }

    /// <summary>The geometry and the conditions of a shove (#3499).</summary>
    public static class VoterShoveRules
    {
        /// <summary>
        /// Whether a voter may shove the player at all: not while knocked out, not in focus
        /// mode (booth, shop, counting table), not in the pause and not while the player has
        /// no control (end screen, fades).
        /// </summary>
        public static bool CanShove(bool knockedOut, bool cameraFocused, bool paused, bool inputEnabled)
        {
            return !knockedOut && !cameraFocused && !paused && inputEnabled;
        }

        /// <summary>
        /// The free space between two bodies on the floor: the flat distance of the centres
        /// minus both radii (negative = overlapping).
        /// </summary>
        public static float Gap(Vector3 a, float radiusA, Vector3 b, float radiusB)
        {
            Vector3 flat = b - a;
            flat.y = 0f;
            return flat.magnitude - radiusA - radiusB;
        }

        /// <summary>
        /// Whether the player blocks the voter: the voter wants to walk (<paramref name="wantsToWalk"/>),
        /// the player stands close (gap below blockDistance) in front of it (within about 70° of
        /// the walking direction), and the voter either hardly moves or touches the player
        /// (gap at most contactDistance) - a voter pressing on past the player need not slow
        /// down for that to count.
        /// </summary>
        public static bool IsBlocking(bool wantsToWalk, float speed, float walkSpeed, Vector3 walkDirection,
            Vector3 voterToPlayer, float gap, float blockDistance, float contactDistance)
        {
            if (!wantsToWalk || gap > blockDistance || !InFront(walkDirection, voterToPlayer))
            {
                return false;
            }

            return gap <= contactDistance || speed <= walkSpeed * 0.4f;
        }

        /// <summary>Whether <paramref name="voterToPlayer"/> lies within about 70° of the walking direction.</summary>
        public static bool InFront(Vector3 walkDirection, Vector3 voterToPlayer)
        {
            Vector3 walk = Flat(walkDirection);
            Vector3 toPlayer = Flat(voterToPlayer);
            if (walk.sqrMagnitude < 1e-6f || toPlayer.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            return Vector3.Dot(walk.normalized, toPlayer.normalized) > 0.35f;
        }

        /// <summary>
        /// The step round the player for a voter on its way: zero unless the player stands on
        /// the voter's path - ahead within <paramref name="lookAhead"/> and closer to the walking
        /// line than <paramref name="clearance"/> (both radii plus the free space to keep).
        /// Otherwise flat and across the walking direction, away from the player (to
        /// <paramref name="preferredSide"/>, +1 = right, if it stands dead ahead), and the
        /// longer the closer the player stands to the line and to the voter - at most 1.
        /// </summary>
        public static Vector3 Sidestep(Vector3 walkDirection, Vector3 voterToPlayer, float lookAhead, float clearance,
            float preferredSide)
        {
            Vector3 walk = Flat(walkDirection);
            if (walk.sqrMagnitude < 1e-6f || clearance <= 0f || lookAhead <= 0f)
            {
                return Vector3.zero;
            }

            walk.Normalize();
            Vector3 toPlayer = Flat(voterToPlayer);
            float ahead = Vector3.Dot(toPlayer, walk);
            if (ahead <= 0f || ahead > lookAhead)
            {
                return Vector3.zero;
            }

            Vector3 right = new Vector3(walk.z, 0f, -walk.x);
            float lateral = Vector3.Dot(toPlayer, right);
            if (Mathf.Abs(lateral) >= clearance)
            {
                return Vector3.zero;
            }

            const float DeadAhead = 0.05f;
            float side = Mathf.Abs(lateral) > DeadAhead ? -Mathf.Sign(lateral) : (preferredSide < 0f ? -1f : 1f);
            float offLine = 1f - Mathf.Abs(lateral) / clearance;
            float near = Mathf.Clamp01(1.25f - ahead / lookAhead);
            return right * (side * Mathf.Clamp01(offLine * near * 1.5f));
        }

        /// <summary>
        /// How far (m) a voter has to move back out of the player: the overlap of the two
        /// bodies on the floor, 0 if they don't overlap.
        /// </summary>
        public static float Overlap(float gap)
        {
            return gap < 0f ? -gap : 0f;
        }

        /// <summary>
        /// The direction of the shove: across the voter's walking direction, to the side the
        /// player already stands on (right if it stands right in front). Flat and normalized.
        /// </summary>
        public static Vector3 ShoveDirection(Vector3 walkDirection, Vector3 voterToPlayer)
        {
            Vector3 walk = Flat(walkDirection);
            if (walk.sqrMagnitude < 1e-6f)
            {
                walk = Flat(voterToPlayer);
            }

            if (walk.sqrMagnitude < 1e-6f)
            {
                return Vector3.right;
            }

            walk.Normalize();
            Vector3 right = new Vector3(walk.z, 0f, -walk.x);
            float side = Vector3.Dot(Flat(voterToPlayer), right);
            return side < 0f ? -right : right;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
