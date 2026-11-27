using System.Collections.Generic;

namespace PoliticalShift.Tools
{
    /**
     * Who the running stream of the water pistol has hit already (#3548): a voter in the
     * stream counts once per stream - the splash on it, the event and the report to the
     * guards -, not every frame it stays in the stream. A new stream starts afresh (Clear);
     * a voter wet already ignores the water anyway (SplashRules). Plain C#, testable in EditMode.
     */
    public class StreamHits
    {
        private readonly HashSet<object> m_Hit = new();

        /// <summary>How many were hit in this stream.</summary>
        public int Count => m_Hit.Count;

        /// <summary>True the first time <paramref name="target"/> is hit in this stream, false after (and for null).</summary>
        public bool IsFirst(object target)
        {
            return target != null && m_Hit.Add(target);
        }

        /// <summary>A new stream: nobody hit yet.</summary>
        public void Clear()
        {
            m_Hit.Clear();
        }
    }
}
