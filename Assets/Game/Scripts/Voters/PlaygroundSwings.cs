using Ambience;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>How the swings of the playground move with and without the kid (#3566), as pure functions.</summary>
    public static class PlaygroundRules
    {
        /// <summary>
        /// How far of its amplitude a swing moves after <paramref name="deltaTime"/>: with somebody
        /// on the playground it swings up to its full amplitude within <paramref name="startSeconds"/>;
        /// without, it swings out - a little less with every swing, down to rest - within about
        /// <paramref name="settleSeconds"/>. Out of the player's sight with nobody there it is at
        /// rest at once (nobody sees it stop).
        /// </summary>
        public static float NextScale(float current, bool occupied, bool seen, float deltaTime, float startSeconds, float settleSeconds)
        {
            current = Mathf.Clamp01(current);
            deltaTime = Mathf.Max(0f, deltaTime);
            if (occupied)
            {
                return startSeconds <= 0f ? 1f : Mathf.MoveTowards(current, 1f, deltaTime / startSeconds);
            }

            if (!seen || settleSeconds <= 0f)
            {
                return 0f;
            }

            // A damped swing: the amplitude falls off exponentially; settleSeconds brings it under 2 %.
            float next = current * Mathf.Exp(-deltaTime * 4f / settleSeconds);
            return next < 0.02f ? 0f : next;
        }
    }

    /**
     * The swings of the playground and the kid on one of them (#3566). By day the kid swings and
     * so do the swings; at dusk the kid goes home (DuskLights switches the figure off) - and the
     * swings swing out with nobody on them, a little less each time, until they hang still
     * (PlaygroundRules). In the morning the kid is back and they swing again.
     *
     * Sits on the playground; finds its swings (SimpleMotion in Swing mode) and the kid (a
     * CharacterAppearance) among its children itself.
     */
    public class PlaygroundSwings : MonoBehaviour
    {
        [Tooltip("Seconds the swings take to swing out to rest once nobody is on the playground.")]
        [SerializeField, Min(0f)]
        private float m_SettleSeconds = 12f;

        [Tooltip("Seconds the swings take to swing up again when the kid is back.")]
        [SerializeField, Min(0f)]
        private float m_StartSeconds = 3f;

        private SimpleMotion[] m_Swings = new SimpleMotion[0];
        private Renderer[] m_SwingRenderers = new Renderer[0];
        private CharacterAppearance[] m_Kids = new CharacterAppearance[0];
        private float m_Scale = 1f;

        /// <summary>How far of their amplitude the swings move right now (0 = at rest).</summary>
        public float Scale => m_Scale;

        /// <summary>Somebody is on the playground.</summary>
        public bool Occupied
        {
            get
            {
                foreach (CharacterAppearance kid in m_Kids)
                {
                    if (kid != null && kid.gameObject.activeInHierarchy)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private void Awake()
        {
            var swings = new System.Collections.Generic.List<SimpleMotion>();
            foreach (SimpleMotion motion in GetComponentsInChildren<SimpleMotion>(true))
            {
                if (motion.Motion == SimpleMotion.Mode.Swing)
                {
                    swings.Add(motion);
                }
            }

            m_Swings = swings.ToArray();
            m_SwingRenderers = new Renderer[m_Swings.Length];
            for (int i = 0; i < m_Swings.Length; i++)
            {
                m_SwingRenderers[i] = m_Swings[i].GetComponent<Renderer>();
            }

            m_Kids = GetComponentsInChildren<CharacterAppearance>(true);
            m_Scale = Occupied ? 1f : 0f;
            Apply();
        }

        private void Update()
        {
            m_Scale = PlaygroundRules.NextScale(m_Scale, Occupied, Seen(), Time.deltaTime, m_StartSeconds, m_SettleSeconds);
            Apply();
        }

        /// <summary>Any swing is seen by a camera right now.</summary>
        private bool Seen()
        {
            foreach (Renderer swing in m_SwingRenderers)
            {
                if (swing != null && swing.isVisible)
                {
                    return true;
                }
            }

            return false;
        }

        private void Apply()
        {
            foreach (SimpleMotion swing in m_Swings)
            {
                if (swing != null)
                {
                    swing.AmplitudeScale = m_Scale;
                }
            }
        }
    }
}
