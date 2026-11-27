using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>
    /// When a voter in the queue chats (#3556), as pure functions: only while it stands in
    /// the queue (not walking, not held in a dart battle), now and then for a few seconds -
    /// or, now and then instead, glances at its watch.
    /// </summary>
    public static class VoterChatRules
    {
        public static readonly Vector2 ChatSeconds = new(3f, 7f);
        public static readonly Vector2 PauseSeconds = new(6f, 18f);

        /// <summary>The share of pauses that end in a glance at the watch instead of a chat.</summary>
        public const float WatchShare = 0.35f;

        /// <summary>Free to chat: waiting in the queue, standing at its place, not held.</summary>
        public static bool CanChat(VoterState state, bool walking, bool held)
        {
            return state == VoterState.Waiting && !walking && !held;
        }

        /// <summary>Seconds of a chat, by <paramref name="roll"/> (0..1).</summary>
        public static float ChatFor(float roll) => Mathf.Lerp(ChatSeconds.x, ChatSeconds.y, Mathf.Clamp01(roll));

        /// <summary>Seconds until the next chat, by <paramref name="roll"/> (0..1).</summary>
        public static float PauseFor(float roll) => Mathf.Lerp(PauseSeconds.x, PauseSeconds.y, Mathf.Clamp01(roll));

        /// <summary>A pause ends in a glance at the watch (true) or in a chat, by <paramref name="roll"/> (0..1).</summary>
        public static bool LooksAtWatch(float roll) => roll < WatchShare;
    }

    /**
     * Lets a voter in the queue chat now and then (#3556): the talking loop of the UAL
     * (HumanActions.TalkState) on its upper body for a few seconds, then a pause
     * (VoterChatRules); some pauses end in a glance at the watch (CMU mocap) instead. Its face and gestures stay with its mood. Stops at once when the
     * voter moves on, leaves or is held. Added by the VoterSpawner.
     */
    [RequireComponent(typeof(VoterNpc))]
    public class VoterChatter : MonoBehaviour
    {
        private VoterNpc m_Voter;
        private float m_Left;
        private bool m_Chatting;
        private System.Random m_Random;

        /// <summary>The voter chats right now.</summary>
        public bool IsChatting => m_Chatting;

        private void Start()
        {
            m_Voter = GetComponent<VoterNpc>();
            m_Random = new System.Random(m_Voter != null ? m_Voter.Seed : 0);
            // The first pause anywhere in its range: a queue doesn't start chatting all at once.
            m_Left = (float)m_Random.NextDouble() * VoterChatRules.PauseSeconds.y;
        }

        private void Update()
        {
            HumanActions actions = m_Voter != null ? m_Voter.Actions : null;
            if (actions == null)
            {
                return;
            }

            bool can = VoterChatRules.CanChat(m_Voter.State, m_Voter.IsWalking, m_Voter.IsHeld);
            if (!can)
            {
                if (m_Chatting)
                {
                    Stop(actions);
                }

                return;
            }

            m_Left -= Time.deltaTime;
            if (m_Left > 0f)
            {
                return;
            }

            if (m_Chatting)
            {
                Stop(actions);
            }
            else if (VoterChatRules.LooksAtWatch((float)m_Random.NextDouble()))
            {
                // A glance at the watch (an action over the loop), then the next pause.
                actions.PlayAction(HumanActions.LookAtWatchState, HumanActions.LookAtWatchSeconds, 0.3f);
                m_Left = HumanActions.LookAtWatchSeconds + VoterChatRules.PauseFor((float)m_Random.NextDouble());
            }
            else
            {
                m_Chatting = true;
                m_Left = VoterChatRules.ChatFor((float)m_Random.NextDouble());
                actions.SetLoop(HumanActions.TalkState);
            }
        }

        private void OnDisable()
        {
            HumanActions actions = m_Voter != null ? m_Voter.Actions : null;
            if (m_Chatting && actions != null)
            {
                Stop(actions);
            }
        }

        private void Stop(HumanActions actions)
        {
            m_Chatting = false;
            m_Left = VoterChatRules.PauseFor((float)m_Random.NextDouble());
            if (actions.Loop == HumanActions.TalkState)
            {
                actions.SetLoop(null);
            }
        }
    }
}
