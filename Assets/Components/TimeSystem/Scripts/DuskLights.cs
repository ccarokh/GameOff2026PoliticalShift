using System;
using UnityEngine;

namespace TimeSystem
{
    /**
     * Switches evening lights with the DayNightCycle: on around sunset, off around sunrise.
     *
     * Every target gets its own delay inside a spread, so street lamps, windows and signs
     * come on one after another instead of all at once - and in the same order every day
     * (the delays come from the seed, not from chance at runtime).
     *
     * Targets:
     * - Lights are enabled and disabled.
     * - Renderers swap between an off and an on material. Both are shared, so static
     *   batching and the SRP Batcher keep working. Without materials the renderer itself
     *   is enabled and disabled.
     * - GameObjects are activated and deactivated (e.g. figures that only come at night).
     *
     * Invert turns it round for things that only belong to the day.
     *
     * Checks four times per second and only touches a target when its state changes.
     */
    public class DuskLights : MonoBehaviour
    {
        #region Constants

        private const float CheckInterval = 0.25f;
        private const float CycleSearchInterval = 1f;

        #endregion

        #region Serialized Fields

        [Tooltip("The day-night cycle the times come from. Empty = the first one in the scene.")]
        [SerializeField]
        private DayNightCycle m_Cycle;

        [Tooltip("Hours after sunset the first target comes on (negative = before sunset).")]
        [SerializeField]
        private float m_OnOffset = -0.25f;

        [Tooltip("Hours before sunrise the first target goes off.")]
        [SerializeField]
        private float m_OffOffset = 0.25f;

        [Tooltip("Hours over which the targets are spread, in the evening and in the morning.")]
        [SerializeField, Min(0f)]
        private float m_Spread = 0.75f;

        [Tooltip("On by day and off at night, for things that only belong to the day.")]
        [SerializeField]
        private bool m_Invert;

        [Tooltip("Gives the targets their delays. Change it to get another order.")]
        [SerializeField]
        private int m_Seed = 1;

        [SerializeField]
        private Light[] m_Lights = Array.Empty<Light>();

        [SerializeField]
        private Renderer[] m_Renderers = Array.Empty<Renderer>();

        [Tooltip("Material of the renderers while off. Empty = renderers are disabled instead.")]
        [SerializeField]
        private Material m_OffMaterial;

        [Tooltip("Material of the renderers while on.")]
        [SerializeField]
        private Material m_OnMaterial;

        [SerializeField]
        private GameObject[] m_Objects = Array.Empty<GameObject>();

        #endregion

        #region Private Fields

        private bool[] m_States = Array.Empty<bool>();
        private bool m_Initialized;
        private float m_NextCheck;
        private float m_NextCycleSearch;

        #endregion

        #region Properties

        /// <summary>Number of lights, renderers and objects together.</summary>
        public int TargetCount => m_Lights.Length + m_Renderers.Length + m_Objects.Length;

        #endregion

        #region Unity Lifecycle

        private void OnEnable()
        {
            m_Initialized = false;
            m_NextCheck = 0f;
        }

        private void Update()
        {
            if (Time.unscaledTime < m_NextCheck)
                return;
            m_NextCheck = Time.unscaledTime + CheckInterval;

            if (!FindCycle())
                return;

            Apply(m_Cycle.CurrentHours);
        }

        #endregion

        #region Public Methods

        /// <summary>Sets every target to its state at <paramref name="hours"/> (time of day).</summary>
        public void Apply(float hours)
        {
            if (m_Cycle == null || m_Cycle.Profile == null)
                return;

            int count = TargetCount;
            if (m_States.Length != count)
            {
                m_States = new bool[count];
                m_Initialized = false;
            }

            float sunset = m_Cycle.Profile.Sunset.TotalHours;
            float sunrise = m_Cycle.Profile.Sunrise.TotalHours;
            for (int index = 0; index < count; index++)
            {
                float delay = Delay01(m_Seed, index);
                bool lit = IsOn(hours, OnTime(sunset, m_OnOffset, m_Spread, delay), OffTime(sunrise, m_OffOffset, m_Spread, delay));
                bool on = lit != m_Invert;
                if (m_Initialized && m_States[index] == on)
                    continue;

                m_States[index] = on;
                SetTarget(index, on);
            }

            m_Initialized = true;
        }

        /// <summary>
        /// Whether a light that comes on at <paramref name="onAt"/> and goes off at
        /// <paramref name="offAt"/> is on at <paramref name="hours"/>; wraps over midnight.
        /// </summary>
        public static bool IsOn(float hours, float onAt, float offAt)
        {
            hours = Mathf.Repeat(hours, 24f);
            onAt = Mathf.Repeat(onAt, 24f);
            offAt = Mathf.Repeat(offAt, 24f);
            return onAt <= offAt
                ? hours >= onAt && hours < offAt
                : hours >= onAt || hours < offAt;
        }

        /// <summary>When a target with <paramref name="delay01"/> comes on in the evening.</summary>
        public static float OnTime(float sunset, float onOffset, float spread, float delay01)
        {
            return sunset + onOffset + spread * Mathf.Clamp01(delay01);
        }

        /// <summary>When a target with <paramref name="delay01"/> goes off in the morning (the first on is the last off).</summary>
        public static float OffTime(float sunrise, float offOffset, float spread, float delay01)
        {
            return sunrise - offOffset - spread * Mathf.Clamp01(delay01);
        }

        /// <summary>A fixed pseudo-random delay between 0 and 1 for target <paramref name="index"/>.</summary>
        public static float Delay01(int seed, int index)
        {
            unchecked
            {
                uint hash = (uint)seed * 747796405u + (uint)index * 2891336453u + 12345u;
                hash ^= hash >> 16;
                hash *= 2246822519u;
                hash ^= hash >> 13;
                hash *= 3266489917u;
                hash ^= hash >> 16;
                return (hash & 0xFFFFFF) / (float)0x1000000;
            }
        }

        #endregion

        #region Private Methods

        private bool FindCycle()
        {
            if (m_Cycle != null)
                return true;

            if (Time.unscaledTime < m_NextCycleSearch)
                return false;
            m_NextCycleSearch = Time.unscaledTime + CycleSearchInterval;
            m_Cycle = FindAnyObjectByType<DayNightCycle>();
            return m_Cycle != null;
        }

        private void SetTarget(int index, bool on)
        {
            if (index < m_Lights.Length)
            {
                Light target = m_Lights[index];
                if (target != null)
                    target.enabled = on;
                return;
            }

            index -= m_Lights.Length;
            if (index < m_Renderers.Length)
            {
                Renderer target = m_Renderers[index];
                if (target == null)
                    return;

                if (m_OnMaterial != null && m_OffMaterial != null)
                    target.sharedMaterial = on ? m_OnMaterial : m_OffMaterial;
                else
                    target.enabled = on;
                return;
            }

            index -= m_Renderers.Length;
            if (index < m_Objects.Length && m_Objects[index] != null)
                m_Objects[index].SetActive(on);
        }

        #endregion
    }
}
