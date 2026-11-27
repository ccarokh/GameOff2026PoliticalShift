using UnityEngine;

namespace PoliticalShift.Sounds
{
    /// <summary>On the source of a looping sound effect (#3593): checks the walls between it and the ear every SfxOcclusion.LoopCheckSeconds.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class SfxOcclusionLoop : MonoBehaviour
    {
        /// <summary>The loop's level in the open.</summary>
        public float Volume = 1f;

        private AudioSource m_Source;
        private float m_Next;

        /// <summary>Checks at once, then again every LoopCheckSeconds.</summary>
        public void CheckNow()
        {
            if (m_Source == null)
            {
                m_Source = GetComponent<AudioSource>();
            }

            SfxOcclusion.Apply(m_Source, Volume, SfxOcclusion.BehindWall(transform.position));
            m_Next = Time.unscaledTime + SfxOcclusion.LoopCheckSeconds;
        }

        private void Update()
        {
            if (m_Source == null || !m_Source.isPlaying || Time.unscaledTime < m_Next)
            {
                return;
            }

            CheckNow();
        }
    }
}
