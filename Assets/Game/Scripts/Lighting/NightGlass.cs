using System;
using System.Collections.Generic;
using TimeSystem;
using UnityEngine;

namespace PoliticalShift.Lighting
{
    /// <summary>How much the windows mirror the room (#3551), as pure functions.</summary>
    public static class NightGlassRules
    {
        /// <summary>
        /// 0 by day, 1 at night: rising over <paramref name="fadeHours"/> from sunset on and
        /// falling over the same before sunrise (hours of the day, 0-24; the night runs over midnight).
        /// </summary>
        public static float NightFactor(float hours, float sunrise, float sunset, float fadeHours)
        {
            hours = Mathf.Repeat(hours, 24f);
            fadeHours = Mathf.Max(0.01f, fadeHours);
            float afterSunset = Mathf.Repeat(hours - sunset, 24f);
            float beforeSunrise = Mathf.Repeat(sunrise - hours, 24f);
            float night = Mathf.Repeat(sunrise - sunset, 24f);
            if (afterSunset > night)
            {
                return 0f; // between sunrise and sunset: day
            }

            return Mathf.Clamp01(Mathf.Min(afterSunset, beforeSunrise) / fadeHours);
        }
    }

    /**
     * Window glass at night (#3551). By day the glass mirrors the sky faintly, as the
     * environment reflection gives it - left exactly as it is. At night that sky reflection
     * turned into a milky grey veil (the baked day sky on dark windows); a real window at night
     * mirrors the lit room instead. So from sunset on, a reflection probe per room fades in
     * (Probes: baked cubemaps of the rooms, box projected), and the window glass mirrors more
     * of it (Night Metallic - plain glass mirrors 4 %, which only reads against a truly black
     * night) and shows less of its own pale colour, so the room reads instead of the haze. Before
     * sunrise it fades back. Specular highlights stay off: no lamp spots on the glass.
     *
     * Only the glass of the windows and doors changes (renderers named Glass with the glass
     * material): they get a runtime copy of the material; everything else keeps the shared one.
     * Follows the DayNightCycle, checks a few times a second.
     */
    public class NightGlass : MonoBehaviour
    {
        private const float CheckInterval = 0.2f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        [Tooltip("The rooms' reflection probes; off by day, faded in at night.")]
        [SerializeField]
        private ReflectionProbe[] m_Probes = Array.Empty<ReflectionProbe>();

        [Tooltip("The window glass material (renderers named Glass with it change at night).")]
        [SerializeField]
        private Material m_Glass;

        [Tooltip("How strongly the room shows in the glass at night.")]
        [SerializeField, Range(0f, 2f)]
        private float m_NightIntensity = 1f;

        [Tooltip("Hours over which the reflection fades in after sunset and out before sunrise.")]
        [SerializeField, Min(0.05f)]
        private float m_FadeHours = 1f;

        [Tooltip("The glass's own colour at night (alpha = how much of it shows), instead of the material's.")]
        [SerializeField]
        private Color m_NightColor = new(0.55f, 0.65f, 0.72f, 0.11f);

        [Tooltip("How much of the light the glass mirrors at night (metallic: plain glass mirrors only 4 % head on - at night the dark outside behind it makes it a mirror, which this stands in for).")]
        [SerializeField, Range(0f, 1f)]
        private float m_NightMetallic = 0.7f;

        [SerializeField, Range(0f, 1f)]
        private float m_NightSmoothness = 0.95f;

        [SerializeField]
        private DayNightCycle m_Cycle;

        private readonly List<Renderer> m_Windows = new();
        private Material m_Instance;
        private Color m_DayColor;
        private float m_DayMetallic;
        private float m_DaySmoothness;
        private float m_NextCheck;
        private float m_Factor = -1f;

        public float Factor => Mathf.Max(0f, m_Factor);

        public IReadOnlyList<ReflectionProbe> Probes => m_Probes;

        public int WindowCount => m_Windows.Count;

        private void Start()
        {
            if (m_Cycle == null)
            {
                m_Cycle = FindFirstObjectByType<DayNightCycle>();
            }

            if (m_Glass != null)
            {
                m_DayColor = m_Glass.GetColor(BaseColorId);
                m_DayMetallic = m_Glass.GetFloat(MetallicId);
                m_DaySmoothness = m_Glass.GetFloat(SmoothnessId);
                m_Instance = new Material(m_Glass) { name = m_Glass.name + " (night)" };
                foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.name == "Glass" && r.sharedMaterial == m_Glass)
                    {
                        r.sharedMaterial = m_Instance;
                        m_Windows.Add(r);
                    }
                }
            }

            Apply(0f);
        }

        private void OnDestroy()
        {
            if (m_Instance != null)
            {
                Destroy(m_Instance);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < m_NextCheck || m_Cycle == null || m_Cycle.Profile == null)
            {
                return;
            }

            m_NextCheck = Time.unscaledTime + CheckInterval;
            DayNightProfile profile = m_Cycle.Profile;
            float factor = NightGlassRules.NightFactor(m_Cycle.CurrentHours, profile.Sunrise.TotalHours, profile.Sunset.TotalHours, m_FadeHours);
            if (Mathf.Abs(factor - m_Factor) > 0.005f)
            {
                Apply(factor);
            }
        }

        private void Apply(float factor)
        {
            m_Factor = factor;
            foreach (ReflectionProbe probe in m_Probes)
            {
                if (probe == null)
                {
                    continue;
                }

                // Off by day: the glass mirrors the sky as before.
                probe.enabled = factor > 0f;
                probe.intensity = factor * m_NightIntensity;
            }

            if (m_Instance != null)
            {
                m_Instance.SetColor(BaseColorId, Color.Lerp(m_DayColor, m_NightColor, factor));
                m_Instance.SetFloat(MetallicId, Mathf.Lerp(m_DayMetallic, m_NightMetallic, factor));
                m_Instance.SetFloat(SmoothnessId, Mathf.Lerp(m_DaySmoothness, m_NightSmoothness, factor));
            }
        }
    }
}
