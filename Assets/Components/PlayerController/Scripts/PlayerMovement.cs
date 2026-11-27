using UnityEngine;

namespace Player
{
    /**
     * Moves the player: walking and sprinting, no jumping on purpose. Gravity is
     * still applied so the player stays on the ground and falls off ledges, but
     * there is no way to leave the ground voluntarily.
     *
     * The component reads no input itself - PlayerController calls Move once per
     * frame with the current move input. Looking around (and so the facing the
     * movement is relative to) is handled by PlayerCamera.
     */
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        private float m_WalkSpeed = 3.5f;

        [SerializeField, Min(0f)]
        private float m_SprintSpeed = 6.5f;

        /// <summary>
        /// How fast the horizontal velocity moves towards the target speed, in m/s².
        /// High enough to feel direct, low enough that starting and stopping is not a
        /// hard cut.
        /// </summary>
        [SerializeField, Min(0.01f)]
        private float m_Acceleration = 40f;

        [SerializeField]
        private float m_Gravity = -20f;

        /// <summary>
        /// Small constant downward velocity while grounded, so the CharacterController
        /// keeps touching the ground on slopes and stairs and isGrounded stays stable.
        /// </summary>
        [SerializeField]
        private float m_GroundedStickVelocity = -2f;

        private CharacterController m_Controller;

        private Vector3 m_HorizontalVelocity;
        private float m_VerticalVelocity;

        /// <summary>
        /// Factor on walking and sprinting speed, e.g. from an upgrade (1 = as set in the
        /// inspector, 1.15 = 15 % faster).
        /// </summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Factor of the stance on the speed (#3570): 1 standing, PlayerCrouch.SpeedFactor crouched.</summary>
        public float StanceMultiplier { get; set; } = 1f;

        /// <summary>True while the player is sprinting and actually moving.</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>Current horizontal speed in m/s, e.g. for head bob or footsteps.</summary>
        public float CurrentSpeed => m_HorizontalVelocity.magnitude;

        #region Unity Event Functions

        private void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Advances the movement by one frame. Must be called every frame - also with
        /// zero input while the player is locked - so gravity and braking keep working.
        /// </summary>
        /// <param name="input">Move input, x = strafe, y = forward, magnitude up to 1.</param>
        /// <param name="sprint">Whether the sprint button is held.</param>
        public void Move(Vector2 input, bool sprint)
        {
            input = Vector2.ClampMagnitude(input, 1f);

            IsSprinting = sprint && input.sqrMagnitude > 0.01f;
            float targetSpeed = (IsSprinting ? m_SprintSpeed : m_WalkSpeed) * Mathf.Max(0f, SpeedMultiplier) * Mathf.Max(0f, StanceMultiplier);

            Vector3 targetVelocity = (transform.right * input.x + transform.forward * input.y) * targetSpeed;
            m_HorizontalVelocity = Vector3.MoveTowards(m_HorizontalVelocity, targetVelocity, m_Acceleration * Time.deltaTime);

            if (m_Controller.isGrounded && m_VerticalVelocity < 0f)
            {
                m_VerticalVelocity = m_GroundedStickVelocity;
            }
            else
            {
                m_VerticalVelocity += m_Gravity * Time.deltaTime;
            }

            Vector3 velocity = m_HorizontalVelocity + Vector3.up * m_VerticalVelocity;
            CollisionFlags flags = m_Controller.Move(velocity * Time.deltaTime);

            // Running into a wall should not keep building up speed against it.
            if ((flags & CollisionFlags.Sides) != 0)
            {
                Vector3 actual = Vector3.ProjectOnPlane(m_Controller.velocity, Vector3.up);
                m_HorizontalVelocity = Vector3.ClampMagnitude(m_HorizontalVelocity, actual.magnitude);
            }
        }

        /// <summary>
        /// Puts the player somewhere else without the CharacterController fighting the
        /// move, and drops all momentum - e.g. while the screen is black.
        /// </summary>
        public void Teleport(Vector3 position, float yaw)
        {
            m_Controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            m_Controller.enabled = true;

            m_HorizontalVelocity = Vector3.zero;
            m_VerticalVelocity = 0f;
        }

        #endregion
    }
}
