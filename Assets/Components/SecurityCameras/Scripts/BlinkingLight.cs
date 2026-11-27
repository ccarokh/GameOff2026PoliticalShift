using System;
using UnityEngine;

namespace SecurityCameras
{
    /**
     * Switches renderers on and off in a fixed rhythm, e.g. the red recording dot of a
     * monitor or the LED of a camera. Runs on unscaled time.
     */
    public class BlinkingLight : MonoBehaviour
    {
        [SerializeField]
        private Renderer[] m_Renderers = Array.Empty<Renderer>();

        [Tooltip("Seconds of one on/off cycle.")]
        [SerializeField, Min(0.05f)]
        private float m_Period = 1.2f;

        [Tooltip("Part of the cycle the renderers are on (0..1).")]
        [SerializeField, Range(0f, 1f)]
        private float m_OnFraction = 0.6f;

        [Tooltip("Shifts the cycle, so several lights do not blink in sync (0..1).")]
        [SerializeField, Range(0f, 1f)]
        private float m_Phase;

        private bool m_On = true;

        private void OnDisable()
        {
            Apply(true);
        }

        private void Update()
        {
            Apply(IsOn(Time.unscaledTime, m_Period, m_OnFraction, m_Phase));
        }

        private void Apply(bool on)
        {
            if (on == m_On)
                return;
            m_On = on;
            foreach (Renderer target in m_Renderers)
            {
                if (target != null)
                    target.enabled = on;
            }
        }

        /// <summary>Whether the light is on at <paramref name="time"/>.</summary>
        public static bool IsOn(float time, float period, float onFraction, float phase)
        {
            if (period <= 0f)
                return true;
            float t = Mathf.Repeat(time / period + phase, 1f);
            return t < onFraction;
        }
    }
}
