using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /**
     * The guards' walk (#3556): Quaternius' formal walk instead of the voters' walk, for the
     * election supervisor and the guards at their posts. The clip comes from
     * Resources/GuardWalk (it lives with the other clips of the character generator), and
     * Apply swaps it in on the figure's HumanLocomotion. Everything else of their animation
     * stays as the voters' (idle, stumbling, actions).
     */
    [CreateAssetMenu(fileName = ResourceName, menuName = "Political Shift/Guard Walk")]
    public class GuardWalk : ScriptableObject
    {
        public const string ResourceName = "GuardWalk";

        [Tooltip("The walk of the guards, a humanoid loop.")]
        [SerializeField]
        private AnimationClip m_Walk;

        private static GuardWalk s_Instance;

        public AnimationClip Walk => m_Walk;

        public static GuardWalk Instance => s_Instance != null ? s_Instance : s_Instance = Resources.Load<GuardWalk>(ResourceName);

        /// <summary>Puts the formal walk on the humanoid figure under <paramref name="guard"/>; false if there is none (yet).</summary>
        public static bool Apply(Component guard)
        {
            GuardWalk settings = Instance;
            HumanLocomotion locomotion = guard != null ? guard.GetComponentInChildren<HumanLocomotion>() : null;
            if (settings == null || settings.Walk == null || locomotion == null)
            {
                return false;
            }

            locomotion.UseWalk(settings.Walk);
            return true;
        }
    }
}
