using Player;
using UnityEngine;

namespace PoliticalShift.Cola
{
    /// <summary>How the view sways after a spiked can (#3571), as pure functions. Tested in ColaRulesTests.</summary>
    public static class ColaSwayRules
    {
        /// <summary>
        /// The tilt of the view <paramref name="time"/> seconds in, with <paramref name="degrees"/>
        /// of sway: a slow roll to the sides and a little drift of the gaze, on two clocks that
        /// never meet - a lurch, no metronome. Never more than <paramref name="degrees"/> each way.
        /// </summary>
        public static Vector3 Sway(float time, float degrees)
        {
            if (degrees <= 0f)
            {
                return Vector3.zero;
            }

            float roll = degrees * (0.7f * Mathf.Sin(time * 1.3f) + 0.3f * Mathf.Sin(time * 2.9f + 1f));
            float yaw = degrees * 0.6f * Mathf.Sin(time * 0.8f + 2f);
            float pitch = degrees * 0.25f * Mathf.Sin(time * 1.9f + 0.5f);
            return new Vector3(pitch, yaw, roll);
        }

        /// <summary>The dip of the view at a hiccup <paramref name="since"/> seconds ago (degrees, down = positive).</summary>
        public static float Jolt(float since)
        {
            return since < 0f || since > 0.35f ? 0f : 2.5f * Mathf.Sin(since / 0.35f * Mathf.PI);
        }
    }

    /**
     * Lays the sway of a spiked can (and the dip of a hiccup) over the player's view (#3571). It
     * runs after the camera has taken its look input (PlayerCamera.Look writes the tilt every
     * frame) and takes its own offset back out in a frame without one, so it never piles up -
     * and it leaves the view alone while the camera is focused on something (a booth).
     * No steering is taken away: only the view lurches.
     */
    [DefaultExecutionOrder(10000)]
    public class ColaSway : MonoBehaviour
    {
        private PlayerCamera m_Camera;
        private Quaternion m_Written;
        private Quaternion m_Base;
        private bool m_HasWritten;
        private float m_Time;
        private float m_JoltAt = float.NegativeInfinity;

        /// <summary>How far (degrees) the view sways; 0 = only the hiccups' dips.</summary>
        public float Degrees { get; set; }

        /// <summary>A hiccup: the view dips for a moment.</summary>
        public void Jolt()
        {
            m_JoltAt = Time.time;
        }

        private void Awake()
        {
            TryGetComponent(out m_Camera);
        }

        private void LateUpdate()
        {
            // The camera did not write this frame: take our last offset out first.
            if (m_HasWritten && transform.localRotation == m_Written)
            {
                transform.localRotation = m_Base;
            }

            m_HasWritten = false;
            if (m_Camera != null && m_Camera.IsFocused)
            {
                return;
            }

            m_Time += Time.deltaTime;
            Vector3 sway = ColaSwayRules.Sway(m_Time, Degrees) + new Vector3(ColaSwayRules.Jolt(Time.time - m_JoltAt), 0f, 0f);
            if (sway == Vector3.zero)
            {
                return;
            }

            m_Base = transform.localRotation;
            transform.localRotation = m_Base * Quaternion.Euler(sway);
            m_Written = transform.localRotation;
            m_HasWritten = true;
        }

        private void OnDestroy()
        {
            if (m_HasWritten && transform.localRotation == m_Written)
            {
                transform.localRotation = m_Base;
            }
        }
    }
}
