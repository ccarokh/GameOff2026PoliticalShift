using System;
using UnityEngine;

namespace SecurityCameras
{
    /**
     * Updates the pictures of a group of SecurityCameras, one camera at a time: each
     * update renders the next camera in turn, so a frame never costs more than one small
     * extra render. With 6 cameras and 30 updates per second every picture refreshes
     * 5 times per second, which reads as CCTV.
     *
     * Runs on unscaled time, so the monitors keep running in the pause.
     */
    public class SecurityCameraNetwork : MonoBehaviour
    {
        [SerializeField]
        private SecurityCamera[] m_Cameras = Array.Empty<SecurityCamera>();

        [Tooltip("Pictures rendered per second, for all cameras together (at most one per frame).")]
        [SerializeField, Min(1f)]
        private float m_UpdatesPerSecond = 30f;

        private int m_Last = -1;
        private SecurityCamera m_Rendering;
        private float m_NextUpdate;

        private void OnDisable()
        {
            if (m_Rendering != null)
                m_Rendering.SetRendering(false);
            m_Rendering = null;
        }

        private void Update()
        {
            // The camera switched on last frame has rendered by now.
            if (m_Rendering != null)
            {
                m_Rendering.SetRendering(false);
                m_Rendering = null;
            }

            float now = Time.unscaledTime;
            if (now < m_NextUpdate)
                return;
            m_NextUpdate = Mathf.Max(m_NextUpdate + 1f / m_UpdatesPerSecond, now);

            int next = NextIndex(m_Last, m_Cameras.Length, IsUsable);
            if (next < 0)
                return;

            m_Last = next;
            m_Rendering = m_Cameras[next];
            m_Rendering.SetRendering(true);
        }

        private bool IsUsable(int index)
        {
            SecurityCamera securityCamera = m_Cameras[index];
            return securityCamera != null && securityCamera.isActiveAndEnabled;
        }

        /// <summary>
        /// The first usable index after <paramref name="last"/>, wrapping around (last
        /// itself comes last), or -1 if none is usable.
        /// </summary>
        public static int NextIndex(int last, int count, Func<int, bool> usable)
        {
            if (count <= 0)
                return -1;

            int start = last < 0 || last >= count ? count - 1 : last;
            for (int step = 1; step <= count; step++)
            {
                int index = (start + step) % count;
                if (usable(index))
                    return index;
            }

            return -1;
        }
    }
}
