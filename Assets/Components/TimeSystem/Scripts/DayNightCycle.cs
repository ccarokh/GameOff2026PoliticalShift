using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

namespace TimeSystem
{
    /**
     * Day and night: moves the sun with the game clock and lets the light of the
     * scene follow it (DayNightProfile) - sun and moon (direction, colour, intensity),
     * the ambient light (gradient: sky, horizon, ground), the skybox exposure and,
     * if wanted, the fog colour.
     *
     * The sun is a directional light set to Realtime (baked light can't move). It is
     * made RenderSettings.sun, so the procedural skybox draws its sun where the light
     * comes from. Below the horizon the sun is switched off and the moon - an optional
     * second directional light, without shadows - takes over.
     *
     * The time comes from the GameClock (the assigned one, else the first found - also
     * one that lives across scenes). Without a clock, and in edit mode, Preview Time is
     * shown instead. Applying the light in edit mode is off by default, because it
     * changes the scene's lighting settings that get saved with the scene; switch it on
     * to look at a time of day without entering play mode. The skybox exposure is only
     * set in play mode, on a copy of the skybox material, so the material asset stays
     * untouched.
     *
     * Costs a handful of property writes per frame; nothing is baked or re-rendered
     * (no DynamicGI.UpdateEnvironment, no reflection probe updates).
     */
    [ExecuteAlways]
    public class DayNightCycle : MonoBehaviour
    {
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        /// <summary>Seconds between two searches for a clock while none is found.</summary>
        private const float ClockSearchInterval = 1f;

        [SerializeField]
        private DayNightProfile m_Profile;

        [Tooltip("The clock to follow. Empty = the first GameClock found.")]
        [SerializeField]
        private GameClock m_Clock;

        [Tooltip("The sun: a directional light, Realtime.")]
        [SerializeField]
        private Light m_Sun;

        [Tooltip("The moon: a second directional light, Realtime, without shadows. Optional.")]
        [SerializeField]
        private Light m_Moon;

        [Header("What the cycle controls")]
        [Tooltip("Sets the ambient light (switches the scene to gradient ambient).")]
        [SerializeField]
        private bool m_ControlAmbient = true;

        [Tooltip("Sets the exposure of the skybox (play mode only, on a copy of the material).")]
        [SerializeField]
        private bool m_ControlSkybox = true;

        [Tooltip("Sets the fog colour (only if the scene uses fog).")]
        [SerializeField]
        private bool m_ControlFog;

        [Header("Preview")]
        [Tooltip("Time of day (hours) shown without a clock and in edit mode.")]
        [SerializeField, Range(0f, 24f)]
        private float m_PreviewTime = 12f;

        [Tooltip("Applies the light in edit mode too. Changes the scene's lighting settings, which are saved with the scene.")]
        [SerializeField]
        private bool m_PreviewInEditMode;

        [Header("Events (play mode)")]
        [SerializeField]
        private UnityEvent m_OnNightBegan = new();

        [SerializeField]
        private UnityEvent m_OnDayBegan = new();

        private Material m_SkyboxCopy;
        private Material m_SkyboxOriginal;
        private float m_NextClockSearch;
        private bool m_HasState;

        public DayNightProfile Profile
        {
            get => m_Profile;
            set => m_Profile = value;
        }

        /// <summary>The sun is below the horizon.</summary>
        public bool IsNight { get; private set; }

        /// <summary>Time of day shown right now (hours).</summary>
        public float CurrentHours { get; private set; }

        /// <summary>The sun went down.</summary>
        public event Action NightBegan;

        /// <summary>The sun came up.</summary>
        public event Action DayBegan;

        #region Unity Event Functions

        private void OnEnable()
        {
            m_HasState = false;
        }

        private void OnDisable()
        {
            if (m_SkyboxCopy != null)
            {
                if (RenderSettings.skybox == m_SkyboxCopy)
                {
                    RenderSettings.skybox = m_SkyboxOriginal;
                }

                Destroy(m_SkyboxCopy);
                m_SkyboxCopy = null;
            }
        }

        private void OnValidate()
        {
            if (!Application.isPlaying && m_PreviewInEditMode && isActiveAndEnabled)
            {
                Apply(m_PreviewTime);
            }
        }

        private void Update()
        {
            if (m_Profile == null)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                if (m_PreviewInEditMode)
                {
                    Apply(m_PreviewTime);
                }

                return;
            }

            GameClock clock = FindClock();
            Apply(clock != null ? clock.TimeOfDayHours : m_PreviewTime);
        }

        #endregion

        #region Public Methods

        /// <summary>Sets sun, moon and the scene's light for <paramref name="hours"/> (time of day).</summary>
        public void Apply(float hours)
        {
            if (m_Profile == null)
            {
                return;
            }

            CurrentHours = Mathf.Repeat(hours, 24f);
            Vector2 sun = m_Profile.SunAngles(CurrentHours);
            float height = m_Profile.SunHeight(sun.x);

            if (m_Sun != null)
            {
                float intensity = m_Profile.SunIntensityAt(height);
                m_Sun.transform.rotation = Quaternion.Euler(sun.x, sun.y, 0f);
                m_Sun.color = m_Profile.SunColorAt(height);
                m_Sun.intensity = intensity;
                m_Sun.enabled = intensity > 0.001f;
                RenderSettings.sun = m_Sun;
            }

            if (m_Moon != null)
            {
                float intensity = m_Profile.MoonIntensityAt(height);
                m_Moon.transform.rotation = Quaternion.Euler(m_Profile.MoonElevation, sun.y + 180f, 0f);
                m_Moon.color = m_Profile.MoonColor;
                m_Moon.intensity = intensity;
                m_Moon.enabled = intensity > 0.001f;
            }

            if (m_ControlAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = m_Profile.AmbientSkyAt(height);
                RenderSettings.ambientEquatorColor = m_Profile.AmbientEquatorAt(height);
                RenderSettings.ambientGroundColor = m_Profile.AmbientGroundAt(height);
            }

            if (m_ControlFog)
            {
                RenderSettings.fogColor = m_Profile.FogColorAt(height);
            }

            if (m_ControlSkybox && Application.isPlaying)
            {
                Material skybox = SkyboxCopy();
                if (skybox != null && skybox.HasProperty(ExposureId))
                {
                    skybox.SetFloat(ExposureId, m_Profile.SkyboxExposureAt(height));
                }
            }

            UpdateNight(sun.x < 0f);
        }

        #endregion

        #region Private Methods

        private GameClock FindClock()
        {
            if (m_Clock == null && Time.unscaledTime >= m_NextClockSearch)
            {
                m_NextClockSearch = Time.unscaledTime + ClockSearchInterval;
                m_Clock = FindAnyObjectByType<GameClock>();
            }

            return m_Clock;
        }

        private Material SkyboxCopy()
        {
            Material current = RenderSettings.skybox;
            if (current == null)
            {
                return null;
            }

            if (current != m_SkyboxCopy)
            {
                if (m_SkyboxCopy != null)
                {
                    Destroy(m_SkyboxCopy);
                }

                m_SkyboxOriginal = current;
                m_SkyboxCopy = new Material(current) { name = current.name + " (Day Night)" };
                RenderSettings.skybox = m_SkyboxCopy;
            }

            return m_SkyboxCopy;
        }

        private void UpdateNight(bool night)
        {
            if (m_HasState && night == IsNight)
            {
                return;
            }

            bool announce = m_HasState && Application.isPlaying;
            m_HasState = true;
            IsNight = night;

            if (!announce)
            {
                return;
            }

            if (night)
            {
                NightBegan?.Invoke();
                m_OnNightBegan.Invoke();
            }
            else
            {
                DayBegan?.Invoke();
                m_OnDayBegan.Invoke();
            }
        }

        #endregion
    }
}
