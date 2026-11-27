using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * Drives the walk of a humanoid capsule character (#3494): feeds the animator's
     * "Speed" with the speed the character actually moves, measured in its own leg
     * lengths (metres divided by Animator.humanScale - the hips height). The blend tree
     * (idle - walk - run) has its thresholds in the same unit, at the speed each clip's
     * steps travel, so the feet don't slide whatever the size of the character. Faster
     * than the fastest clip, the animator plays faster.
     *
     * The speed comes from a source set from outside (Velocity) or, without one, from how
     * far the transform moved since the last frame. UseWalk swaps the walk clip for another
     * one (#3556, e.g. the guards' formal walk); everything else of the controller stays. Sits next to the Animator on "Visual";
     * CharacterAppearance.BuildAvatar adds it when the catalog has a controller.
     */
    [RequireComponent(typeof(Animator))]
    public class HumanLocomotion : MonoBehaviour
    {
        public static readonly int SpeedId = Animator.StringToHash("Speed");

        [Tooltip("Speed (in leg lengths per second) of the fastest clip of the blend tree; above it the animator plays faster.")]
        [SerializeField]
        float m_TopClipSpeed = 3.2f;

        [Tooltip("How quickly the speed follows changes (higher = snappier).")]
        [SerializeField]
        float m_Smoothing = 8f;

        Animator m_Animator;
        Vector3 m_LastPosition;
        float m_Speed;
        bool m_HasLast;

        /// <summary>
        /// The character's velocity from its mover (e.g. NavMeshAgent.velocity). Null = measure
        /// it from the movement of the transform.
        /// </summary>
        public System.Func<Vector3> Velocity { get; set; }

        /// <summary>The speed of the fastest clip in leg lengths per second (set from the controller's blend tree).</summary>
        public float TopClipSpeed
        {
            get => m_TopClipSpeed;
            set => m_TopClipSpeed = Mathf.Max(0.01f, value);
        }

        /// <summary>The name of the walk clip of the controller that UseWalk replaces.</summary>
        public const string WalkClipName = "UAL_Walk";

        /// <summary>
        /// Walks with <paramref name="walk"/> instead of the controller's walk (#3556): an
        /// override of the controller with only that clip swapped - idle, jog, sprint and the
        /// actions stay. Null goes back to the controller as it is. Call it before the
        /// character moves: a new controller starts the animator from its default state.
        /// </summary>
        public void UseWalk(AnimationClip walk)
        {
            Animator animator = m_Animator != null ? m_Animator : GetComponent<Animator>();
            RuntimeAnimatorController current = animator.runtimeAnimatorController;
            RuntimeAnimatorController baseController = current is AnimatorOverrideController over ? over.runtimeAnimatorController : current;
            if (baseController == null)
                return;
            if (walk == null)
            {
                animator.runtimeAnimatorController = baseController;
                return;
            }

            var replaced = new AnimatorOverrideController(baseController) { name = baseController.name + " (" + walk.name + ")" };
            var overrides = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>(replaced.overridesCount);
            replaced.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
            {
                if (overrides[i].Key != null && overrides[i].Key.name == WalkClipName)
                    overrides[i] = new System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, walk);
            }

            replaced.ApplyOverrides(overrides);
            animator.runtimeAnimatorController = replaced;
        }

        /// <summary>Speed in leg lengths per second for the blend tree, from metres per second.</summary>
        public static float NormalizedSpeed(float metresPerSecond, float humanScale)
        {
            return humanScale > 1e-4f ? metresPerSecond / humanScale : 0f;
        }

        /// <summary>How fast the animator plays: 1 up to the fastest clip, faster above it.</summary>
        public static float PlaybackSpeed(float normalizedSpeed, float topClipSpeed)
        {
            return topClipSpeed > 0f && normalizedSpeed > topClipSpeed ? normalizedSpeed / topClipSpeed : 1f;
        }

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
        }

        void Update()
        {
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null || Time.deltaTime <= 0f)
                return;

            Vector3 velocity;
            if (Velocity != null)
            {
                velocity = Velocity();
            }
            else
            {
                Vector3 position = transform.position;
                velocity = m_HasLast ? (position - m_LastPosition) / Time.deltaTime : Vector3.zero;
                m_LastPosition = position;
                m_HasLast = true;
            }

            velocity.y = 0f;
            float target = NormalizedSpeed(velocity.magnitude, m_Animator.humanScale);
            m_Speed = Mathf.Lerp(m_Speed, target, 1f - Mathf.Exp(-m_Smoothing * Time.deltaTime));
            m_Animator.SetFloat(SpeedId, m_Speed);
            m_Animator.speed = PlaybackSpeed(m_Speed, m_TopClipSpeed);
        }
    }
}
