using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The rules of AgentWallGuard (#3587), as plain C# so they can be tested in EditMode: how far
     * a body that sticks in a wall is pushed out per frame, where the guard leaves an agent alone,
     * which way a detour goes, and when an agent counts as stuck (StuckWatch).
     */
    public static class AgentWallGuardRules
    {
        /// <summary>Feet to the lowest point of the body that can touch a wall (m): skirting boards and steps stay below.</summary>
        public const float BodyBottom = 0.35f;

        /// <summary>Highest point of the body that counts (m): the head and a hat may pass under a door frame.</summary>
        public const float BodyTop = 1.7f;

        /// <summary>
        /// The guard keeps the body this much (m) clear of a wall, not just out of it: the agent
        /// steers into the wall again every frame before it is pushed back, so the push has to end
        /// a little before the wall for the body never to touch it.
        /// </summary>
        public const float Margin = 0.03f;

        /// <summary>
        /// The fastest a body is pushed out of a wall (m/s): out within a few frames, never a jump -
        /// but always faster than the agent walks into it (PushStep).
        /// </summary>
        public const float MaxPushSpeed = 1.5f;

        /// <summary>
        /// This close to its destination (m) the guard does not push: the agent walks into that place
        /// on purpose - into a booth, up to a desk.
        /// </summary>
        public const float ArriveZone = 1.2f;

        /// <summary>An agent that has not got this far (m) ...</summary>
        public const float StuckDistance = 0.15f;

        /// <summary>... in this many seconds while it should be walking counts as stuck.</summary>
        public const float StuckSeconds = 1.5f;

        /// <summary>How far to the side (m) a detour round the obstacle goes.</summary>
        public const float DetourSide = 0.8f;

        /// <summary>The longest a detour lasts (s) before the agent heads for its destination again.</summary>
        public const float DetourSeconds = 1.5f;

        /// <summary>
        /// The step (m) that moves a body out of the walls it sticks in this frame: the horizontal
        /// part of <paramref name="push"/> (the sum of the penetrations), at most MaxPushSpeed fast,
        /// or 1.5 times <paramref name="agentSpeed"/> (m/s) - a fleeing voter must not outrun it.
        /// </summary>
        public static Vector3 PushStep(Vector3 push, float deltaTime, float agentSpeed)
        {
            push.y = 0f;
            float max = Mathf.Max(MaxPushSpeed, agentSpeed * 1.5f) * Mathf.Max(0f, deltaTime);
            return Vector3.ClampMagnitude(push, max);
        }

        /// <summary>Whether the guard may push an agent on its way, <paramref name="toGoal"/> (m) from where it is going in the end.</summary>
        public static bool MayPush(bool onTheWay, float toGoal)
        {
            return onTheWay && toGoal > ArriveZone;
        }

        /// <summary>
        /// Whether an agent wants to get somewhere: it has a path and is not there yet. Only then
        /// can it be stuck - one waiting at its place is not.
        /// </summary>
        public static bool WantsToMove(bool hasPath, bool pathPending, bool isStopped, float remainingDistance, float stoppingDistance, float speed)
        {
            return hasPath && !pathPending && !isStopped && speed > 0.05f && remainingDistance > stoppingDistance + 0.3f;
        }

        /// <summary>
        /// The side (unit, horizontal) a detour goes to for an agent heading <paramref name="heading"/>:
        /// away from the wall that pushed it last (<paramref name="lastPush"/> points away from it),
        /// else to its right on odd tries and to its left on even ones.
        /// </summary>
        public static Vector3 DetourDirection(Vector3 heading, Vector3 lastPush, int attempt)
        {
            heading.y = 0f;
            if (heading.sqrMagnitude < 1e-6f)
            {
                heading = Vector3.forward;
            }

            heading.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            lastPush.y = 0f;
            if (lastPush.sqrMagnitude > 1e-6f)
            {
                return Vector3.Dot(right, lastPush) >= 0f ? right : -right;
            }

            return attempt % 2 == 1 ? right : -right;
        }
    }

    /**
     * Notices an agent that does not get on (#3587): it should be walking (WantsToMove) but has
     * not got StuckDistance away from where it was StuckSeconds ago. Every time it is still stuck
     * the attempt count goes up, so the guard can try something else; any progress starts over.
     */
    public class StuckWatch
    {
        private Vector3 m_Anchor;
        private float m_AnchorTime;
        private bool m_HasAnchor;

        /// <summary>How often in a row the agent was found stuck (0 = it gets on).</summary>
        public int Attempts { get; private set; }

        /// <summary>
        /// Looks at the agent at <paramref name="position"/> at <paramref name="time"/> (s, scaled):
        /// true once per StuckSeconds it is stuck.
        /// </summary>
        public bool Tick(Vector3 position, float time, bool wantsToMove)
        {
            if (!wantsToMove)
            {
                m_HasAnchor = false;
                Attempts = 0;
                return false;
            }

            if (!m_HasAnchor || VoterRoute.Flat(position, m_Anchor) > AgentWallGuardRules.StuckDistance)
            {
                if (m_HasAnchor)
                {
                    Attempts = 0;
                }

                m_Anchor = position;
                m_AnchorTime = time;
                m_HasAnchor = true;
                return false;
            }

            if (time - m_AnchorTime < AgentWallGuardRules.StuckSeconds)
            {
                return false;
            }

            m_AnchorTime = time;
            Attempts++;
            return true;
        }

        public void Reset()
        {
            m_HasAnchor = false;
            Attempts = 0;
        }
    }
}
