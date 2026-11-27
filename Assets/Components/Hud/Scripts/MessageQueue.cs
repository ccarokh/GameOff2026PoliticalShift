using System.Collections.Generic;

namespace Hud
{
    /**
     * One message line on screen at a time: messages wait in order and each is shown for
     * Duration seconds. Urgent ones go to the front of the queue (never cutting off the
     * one on screen). Tick only while the line can be seen, so nothing is missed while
     * the HUD is hidden.
     */
    public class MessageQueue<T>
    {
        private readonly List<T> m_Waiting = new();
        private float m_Left;

        /// <summary>Seconds each message stays.</summary>
        public float Duration { get; set; } = 4f;

        public bool HasCurrent { get; private set; }

        public T Current { get; private set; }

        /// <summary>Goes up by one with every message that comes on screen - tells a new message from the old one.</summary>
        public int Version { get; private set; }

        public int Waiting => m_Waiting.Count;

        public void Enqueue(T message, bool urgent = false)
        {
            if (urgent)
            {
                m_Waiting.Insert(0, message);
            }
            else
            {
                m_Waiting.Add(message);
            }
        }

        public void Tick(float deltaTime)
        {
            if (HasCurrent)
            {
                m_Left -= deltaTime;
                if (m_Left > 0f)
                {
                    return;
                }

                HasCurrent = false;
                Current = default;
            }

            if (m_Waiting.Count == 0)
            {
                return;
            }

            Current = m_Waiting[0];
            m_Waiting.RemoveAt(0);
            HasCurrent = true;
            Version++;
            m_Left = Duration;
        }

        public void Clear()
        {
            m_Waiting.Clear();
            HasCurrent = false;
            Current = default;
        }
    }
}
