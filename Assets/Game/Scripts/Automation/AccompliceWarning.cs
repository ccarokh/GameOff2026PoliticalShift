using Interaction;
using Player;
using PoliticalShift.Hud;
using UnityEngine;

namespace PoliticalShift.Automation
{
    /**
     * Warning one of the player's complices (#3504): E at the figure while a guard is checking
     * him and the red "!" stands over his head. Added by the AccompliceCrew to the complice
     * itself, so the figure is the station and the collider the ray hits is the one around his
     * body - the shape HelperReport and VoterReport both have.
     *
     * **E at the figure, not a key from anywhere** - and that is on purpose, where the counting
     * night's warning is a key (WarnKey, #3582). By day the running over IS the content: this
     * whole feature exists because the measured day leaves the skilled player 50-110 s with
     * nothing to do but wait for the guard's break (#3488). At night the player sits in the
     * counting table's mini game and standing up would cost him the box he is faking himself,
     * which is why that half gets a key instead.
     *
     * Outside a check there is no prompt at all. Unlike the voters (#3581), where every figure
     * in a booth carries the same prompt so that being wrong stays possible, there is nothing to
     * hide here: these are the player's own people, they wear his colours, and the "!" over the
     * head already says which of them needs him. A prompt on a complice nobody is checking would
     * only be noise.
     */
    [RequireComponent(typeof(AccompliceNpc))]
    public class AccompliceWarning : Interactable
    {
        private AccompliceNpc m_Accomplice;
        private AccompliceCrew m_Crew;

        /// <summary>The crew that gets told about the warning. Set by it when it hires him.</summary>
        public void Bind(AccompliceCrew crew)
        {
            m_Crew = crew;
        }

        public override string Prompt => CanWarnNow ? Texts("prompt_warn_accomplice") : string.Empty;

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && CanWarnNow;
        }

        private bool CanWarnNow
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && !manager.IsElectionOver
                       && m_Accomplice != null && m_Accomplice.CanBeWarned;
            }
        }

        private void Awake()
        {
            Button = InteractionButton.Use;
            m_Accomplice = GetComponent<AccompliceNpc>();
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            if (!CanWarnNow)
            {
                return;
            }

            m_Crew?.Warn(m_Accomplice);
        }

        private static string Texts(string key)
        {
            ElectionHud hud = ElectionHud.Instance;
            return hud != null ? hud.Texts.Get(key) : string.Empty;
        }
    }
}
