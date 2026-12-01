using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * How voters keep out of each other's way (#3587), as pure functions. Local avoidance of the
     * NavMeshAgents gives way by priority: an agent steers round the ones at least as important
     * as itself and walks on through the others - a standing agent too, even stopped, is shoved
     * aside by whoever does not count it. With the random priorities voters used to have, two
     * of them walking past pushed one waiting in the queue or at a booth out of its place.
     *
     * So a voter standing - waiting at its place, voting, held, flinching - is the most important
     * of all (StandingPriority): everybody walking steers round it, and it gives way to nobody.
     * A voter on its way keeps its own priority (WalkingPriorities), so two walking towards each
     * other still settle who steps aside. Their agents are Margin wider than their bodies, so
     * they pass with room to spare.
     */
    public static class VoterAvoidance
    {
        /// <summary>The priority of a standing voter: the most important (0) - nobody walks through it.</summary>
        public const int StandingPriority = 0;

        /// <summary>The range of priorities a voter walks with, rolled once (min inclusive, max exclusive).</summary>
        public static readonly Vector2Int WalkingPriorities = new(30, 70);

        /// <summary>How much wider (m) a voter's agent is than its body: the room it keeps from the others.</summary>
        public const float Margin = 0.1f;

        /// <summary>A voter stands when it has nowhere to go or is held where it is.</summary>
        public static bool IsStanding(bool hasDestination, bool stopped)
        {
            return !hasDestination || stopped;
        }

        /// <summary>The avoidance priority of a voter that stands (StandingPriority) or walks with <paramref name="walkingPriority"/>.</summary>
        public static int PriorityFor(bool standing, int walkingPriority)
        {
            return standing ? StandingPriority : Mathf.Clamp(walkingPriority, WalkingPriorities.x, WalkingPriorities.y - 1);
        }

        /// <summary>A walking priority by <paramref name="roll"/> (0..1).</summary>
        public static int RollWalkingPriority(float roll)
        {
            return Mathf.Clamp(WalkingPriorities.x + Mathf.FloorToInt(Mathf.Clamp01(roll) * (WalkingPriorities.y - WalkingPriorities.x)),
                WalkingPriorities.x, WalkingPriorities.y - 1);
        }
    }
}
