using UnityEngine;
using UnityEngine.InputSystem;

namespace Player
{
    /**
     * Crouching (#3570): Ctrl held, or C to toggle (gamepad: the right stick pressed or B).
     * In the browser (WebGL) only C: Ctrl together with W would close the tab.
     * PlayerController runs it once per frame (Tick) before the movement, and only lets the
     * input count where the other movement input counts - not in a booth, on a seat, in the
     * pause or while the screen fades.
     *
     * Crouched, the camera sinks smoothly to EyeShare of its eye height and the
     * CharacterController shrinks with it (the feet stay where they are); the player walks at
     * SpeedFactor and can't sprint. He only stands up again where there is room above his
     * head (HasRoomToStand) - under a counter he stays down until he is out.
     *
     * The guards measure their view to the player's head (the camera, GuardSight): crouched
     * behind a counter or a hedge he is out of sight.
     */
    [RequireComponent(typeof(CharacterController))]
    public class PlayerCrouch : MonoBehaviour
    {
        /// <summary>Crouched, the eye is at this share of its standing height.</summary>
        public const float EyeShare = 0.6f;

        /// <summary>Walking speed crouched, as a share of walking.</summary>
        public const float SpeedFactor = 0.5f;

        /// <summary>The top of the crouched capsule above the eye (m).</summary>
        public const float HeadRoom = 0.15f;

        /// <summary>Seconds to go down or up.</summary>
        public const float BlendSeconds = 0.2f;

        private readonly Collider[] m_Overlaps = new Collider[8];

        private CharacterController m_Controller;
        private PlayerCamera m_Camera;
        private float m_StandHeight;
        private float m_StandCenterY;
        private float m_StandEye;
        private float m_Blend;
        private bool m_Toggled;
        private InputAction m_HoldAction;
        private InputAction m_ToggleAction;

        /// <summary>Down (or going down) right now.</summary>
        public bool IsCrouching { get; private set; }

        /// <summary>0 standing .. 1 all the way down.</summary>
        public float Blend => m_Blend;

        /// <summary>The camera's height above the feet when standing (m).</summary>
        public float StandingEyeHeight => m_StandEye;

        /// <summary>The height of the capsule crouched (m).</summary>
        public float CrouchedHeight => CrouchedHeightFor(m_StandEye, m_Controller != null ? m_Controller.radius : 0.35f);

        #region Unity Event Functions

        private void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_StandHeight = m_Controller.height;
            m_StandCenterY = m_Controller.center.y;
            m_StandEye = m_StandHeight * 0.9f;

            m_HoldAction = new InputAction("CrouchHold", InputActionType.Button);
#if !UNITY_WEBGL || UNITY_EDITOR
            // Not in the browser: Ctrl held while walking with W closes the tab (Ctrl+W).
            m_HoldAction.AddBinding("<Keyboard>/leftCtrl");
            m_HoldAction.AddBinding("<Keyboard>/rightCtrl");
#endif

            m_ToggleAction = new InputAction("CrouchToggle", InputActionType.Button);
            m_ToggleAction.AddBinding("<Keyboard>/c");
            m_ToggleAction.AddBinding("<Gamepad>/rightStickPress");
            m_ToggleAction.AddBinding("<Gamepad>/buttonEast");
        }

        private void Start()
        {
            // In Start: the camera has read its home pose in its own Awake by now.
            m_Camera = GetComponentInChildren<PlayerCamera>();
            if (m_Camera != null)
            {
                m_StandEye = m_Camera.HomeEyeHeight;
            }
        }

        private void OnEnable()
        {
            m_HoldAction.Enable();
            m_ToggleAction.Enable();
        }

        private void OnDisable()
        {
            m_HoldAction.Disable();
            m_ToggleAction.Disable();
        }

        private void OnDestroy()
        {
            m_HoldAction.Dispose();
            m_ToggleAction.Dispose();
        }

        #endregion

        #region Public Methods

        /// <summary>The height of the crouched capsule for a standing <paramref name="eyeHeight"/>: just over the crouched eye, at least a ball.</summary>
        public static float CrouchedHeightFor(float eyeHeight, float radius)
        {
            return Mathf.Max(radius * 2f, eyeHeight * EyeShare + HeadRoom);
        }

        /// <summary>The toggle after a press of C (or the pad's button): flips it.</summary>
        public static bool NextToggle(bool toggled, bool pressed) => pressed ? !toggled : toggled;

        /// <summary>
        /// Down or up this frame: down while he wants to (Ctrl held or toggled); up only with
        /// room above the head - without it he stays down.
        /// </summary>
        public static bool NextCrouching(bool crouching, bool wants, bool roomToStand)
        {
            return wants || (crouching && !roomToStand);
        }

        /// <summary>How fast he walks crouched (<paramref name="blend"/> 0..1 of the way down) - a share of walking.</summary>
        public static float SpeedAt(float blend) => Mathf.Lerp(1f, SpeedFactor, Mathf.Clamp01(blend));

        /// <summary>
        /// One frame: reads the input if <paramref name="canCrouch"/> (otherwise he stays as he
        /// is), stands up only with room, and moves capsule and camera towards the stance.
        /// </summary>
        public void Tick(bool canCrouch, float deltaTime)
        {
            bool wants = IsCrouching;
            if (canCrouch)
            {
                m_Toggled = NextToggle(m_Toggled, m_ToggleAction.WasPressedThisFrame());
                // Ctrl let go after a toggle: the toggle keeps him down; Ctrl alone only while held.
                wants = m_Toggled || m_HoldAction.IsPressed();
            }

            Set(NextCrouching(IsCrouching, wants, !IsCrouching || HasRoomToStand()), deltaTime);
        }

        /// <summary>Down (true) or up (false) right away - without the input, as far as the room allows standing up.</summary>
        public void SetCrouching(bool crouching)
        {
            m_Toggled = crouching;
            Set(NextCrouching(IsCrouching, crouching, !IsCrouching || HasRoomToStand()), BlendSeconds);
        }

        /// <summary>Whether there is room above the head to stand up from here (nothing solid in the way).</summary>
        public bool HasRoomToStand()
        {
            float radius = m_Controller.radius * 0.95f;
            Vector3 feet = transform.position + Vector3.up * (m_StandCenterY - m_StandHeight * 0.5f);
            // From the top of the crouched capsule to the top of the standing one.
            Vector3 bottom = feet + Vector3.up * Mathf.Max(radius, CrouchedHeight - radius);
            Vector3 top = feet + Vector3.up * (m_StandHeight - radius);
            if (top.y <= bottom.y)
                return true;

            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, m_Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = m_Overlaps[i];
                if (other != m_Controller && !other.transform.IsChildOf(transform))
                    return false;
            }

            return true;
        }

        #endregion

        #region Private Methods

        private void Set(bool crouching, float deltaTime)
        {
            IsCrouching = crouching;
            m_Blend = Mathf.MoveTowards(m_Blend, crouching ? 1f : 0f, deltaTime / BlendSeconds);
            float eased = Mathf.SmoothStep(0f, 1f, m_Blend);

            float height = Mathf.Lerp(m_StandHeight, CrouchedHeight, eased);
            if (!Mathf.Approximately(height, m_Controller.height))
            {
                m_Controller.height = height;
                // The feet stay: the centre goes down by half of what the capsule lost.
                Vector3 center = m_Controller.center;
                center.y = m_StandCenterY - (m_StandHeight - height) * 0.5f;
                m_Controller.center = center;
            }

            if (m_Camera != null)
            {
                m_Camera.EyeDrop = (1f - EyeShare) * m_StandEye * eased;
            }
        }

        #endregion
    }
}
