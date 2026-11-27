using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>
    /// How far and how wide a guard sees, and how his view is drawn on the floor (#3530).
    /// What GuardSight draws is exactly what gets the player caught.
    /// </summary>
    [CreateAssetMenu(fileName = "GuardSightSettings", menuName = "Political Shift/Guard Sight Settings")]
    public class GuardSightSettings : ScriptableObject
    {
        [Tooltip("How far (m) he sees. Walls end his view earlier.")]
        [Min(0.5f)]
        [SerializeField]
        private float m_Range = 12f;

        [Tooltip("Half the width of his view (degrees), to each side of where he looks.")]
        [Range(5f, 179f)]
        [SerializeField]
        private float m_HalfAngle = 55f;

        [Tooltip("Rays of the fan. More = the edge along walls is finer.")]
        [Range(3, 181)]
        [SerializeField]
        private int m_RayCount = 61;

        [Tooltip("Height (m) of his eyes above his feet: the rays run at this height, so counters and tables don't block them, walls do.")]
        [Min(0f)]
        [SerializeField]
        private float m_EyeHeight = 1.55f;

        [Tooltip("Height (m) of the drawn fan above his feet.")]
        [Min(0f)]
        [SerializeField]
        private float m_FloorOffset = 0.03f;

        [Tooltip("The fan while the player is outside of it.")]
        [SerializeField]
        private Color m_IdleColor = new(1f, 0.85f, 0.25f, 0.12f);

        [Tooltip("The fan while the player stands in it - it pulses towards this colour.")]
        [SerializeField]
        private Color m_AlertColor = new(1f, 0.15f, 0.1f, 0.38f);

        [Tooltip("Pulses per second while the player stands in the fan.")]
        [Min(0f)]
        [SerializeField]
        private float m_PulseSpeed = 2.5f;

        [Tooltip("How far (in face units) the \"!\" over his head is lifted while he sees the player - above the peaked cap.")]
        [Min(0f)]
        [SerializeField]
        private float m_ExclaimLift = 0.35f;

        [Tooltip("Transparent, unlit, both faces. Empty = the fan is not drawn (it still counts).")]
        [SerializeField]
        private Material m_Material;

        public float Range => m_Range;

        public float HalfAngle => m_HalfAngle;

        public int RayCount => Mathf.Max(3, m_RayCount);

        public float EyeHeight => m_EyeHeight;

        public float FloorOffset => m_FloorOffset;

        public Color IdleColor => m_IdleColor;

        public Color AlertColor => m_AlertColor;

        public float PulseSpeed => m_PulseSpeed;

        public float ExclaimLift => m_ExclaimLift;

        public Material Material => m_Material;

        /// <summary>The built-in values, for a guard without an asset (and for tests).</summary>
        public static GuardSightSettings CreateDefault()
        {
            var settings = CreateInstance<GuardSightSettings>();
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }
    }
}
