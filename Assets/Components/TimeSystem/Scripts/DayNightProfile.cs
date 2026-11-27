using UnityEngine;

namespace TimeSystem
{
    /**
     * The look of a day for the DayNightCycle: when the sun rises and sets, how high
     * it climbs, where it stands, and how light, sky and fog change with it.
     *
     * Everything except the sun's path is keyed to the sun's height ("Sun Height" in
     * the tooltips): -1 = the sun at its lowest in the middle of the night, 0 = on the
     * horizon (sunrise, sunset), 1 = at its highest at noon. So the colours follow
     * sunrise and sunset on their own when those times change. Gradients run from
     * left = -1 to right = 1.
     */
    [CreateAssetMenu(fileName = "DayNightProfile", menuName = "Time System/Day Night Profile")]
    public class DayNightProfile : ScriptableObject
    {
        [Header("Sun path")]
        [Tooltip("Time of day the sun rises (game time).")]
        [SerializeField]
        private ClockTime m_Sunrise = new(7, 45);

        [Tooltip("Time of day the sun sets (game time).")]
        [SerializeField]
        private ClockTime m_Sunset = new(16, 45);

        [Tooltip("Height of the sun above the horizon at noon (degrees). The lowest point at night is as far below.")]
        [SerializeField, Range(1f, 90f)]
        private float m_MaxElevation = 25f;

        [Tooltip("Direction the sunlight shines in at noon (degrees around the world's up axis, 0 = towards +Z).")]
        [SerializeField, Range(-180f, 180f)]
        private float m_NoonHeading = 28f;

        [Tooltip("How far the sun moves to each side of its noon position between sunrise and sunset (degrees).")]
        [SerializeField, Range(0f, 180f)]
        private float m_HeadingSwing = 60f;

        [Header("Sun light")]
        [Tooltip("Sun intensity by Sun Height (x from -1 to 1). Below the horizon it should be 0.")]
        [SerializeField]
        private AnimationCurve m_SunIntensity = new(
            new Keyframe(-1f, 0f), new Keyframe(0f, 0f), new Keyframe(0.15f, 0.6f), new Keyframe(0.5f, 1.1f), new Keyframe(1f, 1.3f));

        [Tooltip("Sun colour by Sun Height (left = -1, right = 1): warm and orange low down, white high up.")]
        [SerializeField]
        private Gradient m_SunColor = MakeGradient(
            (0.5f, new Color(1f, 0.45f, 0.2f)), (0.6f, new Color(1f, 0.72f, 0.45f)), (0.8f, new Color(1f, 0.92f, 0.8f)), (1f, new Color(1f, 0.96f, 0.9f)));

        [Header("Moon light")]
        [Tooltip("Moon intensity by Sun Height (x from -1 to 1). The moon only shines while the sun is down.")]
        [SerializeField]
        private AnimationCurve m_MoonIntensity = new(
            new Keyframe(-1f, 0.25f), new Keyframe(-0.2f, 0.2f), new Keyframe(0f, 0f), new Keyframe(1f, 0f));

        [Tooltip("Colour of the moonlight.")]
        [SerializeField]
        private Color m_MoonColor = new(0.55f, 0.65f, 0.95f);

        [Tooltip("Height of the moon above the horizon (degrees). It stands opposite the sun.")]
        [SerializeField, Range(1f, 90f)]
        private float m_MoonElevation = 35f;

        [Header("Ambient light (gradient: sky, horizon, ground)")]
        [Tooltip("Ambient light from above by Sun Height (left = -1, right = 1).")]
        [SerializeField]
        private Gradient m_AmbientSky = MakeGradient(
            (0f, new Color(0.08f, 0.09f, 0.15f)), (0.45f, new Color(0.1f, 0.11f, 0.18f)), (0.55f, new Color(0.32f, 0.27f, 0.32f)), (0.7f, new Color(0.38f, 0.42f, 0.5f)), (1f, new Color(0.42f, 0.47f, 0.56f)));

        [Tooltip("Ambient light from the side by Sun Height (left = -1, right = 1).")]
        [SerializeField]
        private Gradient m_AmbientEquator = MakeGradient(
            (0f, new Color(0.07f, 0.07f, 0.11f)), (0.45f, new Color(0.09f, 0.09f, 0.13f)), (0.55f, new Color(0.35f, 0.24f, 0.2f)), (0.7f, new Color(0.33f, 0.33f, 0.35f)), (1f, new Color(0.36f, 0.37f, 0.38f)));

        [Tooltip("Ambient light from below by Sun Height (left = -1, right = 1).")]
        [SerializeField]
        private Gradient m_AmbientGround = MakeGradient(
            (0f, new Color(0.05f, 0.05f, 0.06f)), (0.45f, new Color(0.06f, 0.06f, 0.07f)), (0.6f, new Color(0.17f, 0.15f, 0.13f)), (1f, new Color(0.2f, 0.19f, 0.17f)));

        [Header("Sky and fog")]
        [Tooltip("Exposure of the skybox by Sun Height (x from -1 to 1). Only in play mode, on a copy of the skybox material.")]
        [SerializeField]
        private AnimationCurve m_SkyboxExposure = new(
            new Keyframe(-1f, 0.05f), new Keyframe(-0.25f, 0.08f), new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1.2f), new Keyframe(1f, 1.3f));

        [Tooltip("Fog colour by Sun Height (left = -1, right = 1). Only used if the cycle controls the fog.")]
        [SerializeField]
        private Gradient m_FogColor = MakeGradient(
            (0f, new Color(0.04f, 0.05f, 0.08f)), (0.5f, new Color(0.45f, 0.35f, 0.35f)), (1f, new Color(0.6f, 0.65f, 0.72f)));

        public ClockTime Sunrise => m_Sunrise;

        public ClockTime Sunset => m_Sunset;

        public float MaxElevation => m_MaxElevation;

        public float NoonHeading => m_NoonHeading;

        public float HeadingSwing => m_HeadingSwing;

        public float MoonElevation => m_MoonElevation;

        public Color MoonColor => m_MoonColor;

        #region Public Methods

        /// <summary>
        /// Where the sun stands at <paramref name="hours"/> (time of day in hours):
        /// x = elevation above the horizon (degrees, negative below), y = heading the light
        /// shines in (degrees). Rises at sunrise, climbs to maxElevation halfway to sunset,
        /// sets at sunset and sinks as far below the horizon in the middle of the night,
        /// moving on round in the same direction.
        /// </summary>
        public static Vector2 SunAngles(float hours, float sunriseHours, float sunsetHours, float maxElevation,
            float noonHeading, float headingSwing)
        {
            float dayLength = Mathf.Repeat(sunsetHours - sunriseHours, 24f);
            if (dayLength <= 0f)
            {
                dayLength = 12f;
            }

            float sinceSunrise = Mathf.Repeat(hours - sunriseHours, 24f);
            if (sinceSunrise <= dayLength)
            {
                float day = sinceSunrise / dayLength;
                return new Vector2(Mathf.Sin(day * Mathf.PI) * maxElevation, noonHeading + Mathf.Lerp(-headingSwing, headingSwing, day));
            }

            float night = (sinceSunrise - dayLength) / (24f - dayLength);
            return new Vector2(-Mathf.Sin(night * Mathf.PI) * maxElevation,
                noonHeading + Mathf.Lerp(headingSwing, 360f - headingSwing, night));
        }

        /// <summary>Where the sun stands at <paramref name="hours"/> with this profile (see the static SunAngles).</summary>
        public Vector2 SunAngles(float hours)
        {
            return SunAngles(hours, m_Sunrise.TotalHours, m_Sunset.TotalHours, m_MaxElevation, m_NoonHeading, m_HeadingSwing);
        }

        /// <summary>Sun Height from an elevation: -1 (lowest at night) to 1 (noon), 0 on the horizon.</summary>
        public float SunHeight(float elevation)
        {
            return Mathf.Clamp(elevation / m_MaxElevation, -1f, 1f);
        }

        public float SunIntensityAt(float sunHeight) => Mathf.Max(0f, m_SunIntensity.Evaluate(sunHeight));

        public Color SunColorAt(float sunHeight) => m_SunColor.Evaluate(ToGradient(sunHeight));

        public float MoonIntensityAt(float sunHeight) => Mathf.Max(0f, m_MoonIntensity.Evaluate(sunHeight));

        public Color AmbientSkyAt(float sunHeight) => m_AmbientSky.Evaluate(ToGradient(sunHeight));

        public Color AmbientEquatorAt(float sunHeight) => m_AmbientEquator.Evaluate(ToGradient(sunHeight));

        public Color AmbientGroundAt(float sunHeight) => m_AmbientGround.Evaluate(ToGradient(sunHeight));

        public float SkyboxExposureAt(float sunHeight) => Mathf.Max(0f, m_SkyboxExposure.Evaluate(sunHeight));

        public Color FogColorAt(float sunHeight) => m_FogColor.Evaluate(ToGradient(sunHeight));

        #endregion

        #region Private Methods

        private static float ToGradient(float sunHeight)
        {
            return (Mathf.Clamp(sunHeight, -1f, 1f) + 1f) * 0.5f;
        }

        private static Gradient MakeGradient(params (float time, Color color)[] keys)
        {
            var colorKeys = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                colorKeys[i] = new GradientColorKey(keys[i].color, keys[i].time);
            }

            var gradient = new Gradient();
            gradient.SetKeys(colorKeys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }

        #endregion
    }
}
