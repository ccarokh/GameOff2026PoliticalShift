using Player;
using UnityEngine;

namespace PoliticalShift.Sounds
{
    /// <summary>When the player's next footstep falls (#3594), as pure functions.</summary>
    public static class FootstepRules
    {
        /// <summary>Metres between two footsteps.</summary>
        public const float Stride = 0.75f;

        /// <summary>Slower than this (m/s) is standing still: no steps.</summary>
        public const float MinSpeed = 0.4f;

        /// <summary>
        /// Whether a step sounds after <paramref name="travelled"/> metres since the last one, at
        /// <paramref name="speed"/>, on the ground or not, crouching or not: only walking upright on
        /// the ground - sneaking crouched is silent, so it is worth doing.
        /// </summary>
        public static bool Steps(float travelled, float speed, bool grounded, bool crouching) =>
            grounded && !crouching && speed >= MinSpeed && travelled >= Stride;
    }

    /**
     * The player's footsteps (#3594): a step every Stride metres walked on the ground, at the
     * feet (SfxSound.Footstep, a CC0 recording of a step on stone, by turns in three pitches).
     * Crouched the player sneaks and makes none. Added to the player by the GameManager.
     */
    [RequireComponent(typeof(CharacterController))]
    public class PlayerFootsteps : MonoBehaviour
    {
        private CharacterController m_Controller;
        private PlayerController m_Player;
        private float m_Travelled;

        private void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Player = GetComponent<PlayerController>();
        }

        private void Update()
        {
            if (m_Controller == null || !m_Controller.enabled || Time.deltaTime <= 0f)
            {
                return;
            }

            Vector3 velocity = m_Controller.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            bool crouching = m_Player != null && m_Player.Crouch != null && m_Player.Crouch.IsCrouching;
            if (speed < FootstepRules.MinSpeed || !m_Controller.isGrounded)
            {
                // Standing still: the first step comes soon after setting off.
                m_Travelled = Mathf.Min(m_Travelled, FootstepRules.Stride * 0.5f);
                return;
            }

            m_Travelled += speed * Time.deltaTime;
            if (FootstepRules.Steps(m_Travelled, speed, true, crouching))
            {
                m_Travelled = 0f;
                Sfx.Play(SfxSound.Footstep, transform.position);
            }
            else if (crouching)
            {
                m_Travelled = Mathf.Min(m_Travelled, FootstepRules.Stride);
            }
        }
    }
}
