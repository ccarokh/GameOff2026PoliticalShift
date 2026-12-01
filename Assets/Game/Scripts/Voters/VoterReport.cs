using Interaction;
using Player;
using PoliticalShift.Automation;
using PoliticalShift.Characters;
using PoliticalShift.Hud;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * Reporting a voter to the guard at his post (#3581): E while he stands in a voting booth.
     * Added by VoterNpc.Create to every voter, so the figure itself is the station and the
     * collider the interaction ray hits is the one around the body - the same shape
     * HelperReport has at the counting tables (#3543).
     *
     * **The prompt is the same over every voter in a booth**, honest or not: "Report voter".
     * That is the rule the poll workers already follow, and the reason is the same one
     * HelperReport gives for them - a prompt that said what somebody is would be a stronger
     * tell than the sign over his head, and looking would stop being worth anything. The
     * yellow "?" is the whole tell.
     *
     * So being wrong is possible, and it costs: CountingSettings.FalseReportSuspicion (+10)
     * for accusing somebody who was voting honestly, once per voter whatever came of it, so the
     * booth row cannot be tried out until something sticks.
     *
     * Outside the booth there is no prompt at all. Not because it would give anything away -
     * every voter would have one - but because there is nothing to catch anybody at: a voter in
     * the queue has done nothing yet, and one on his way out is past it.
     */
    public class VoterReport : Interactable
    {
        private VoterNpc m_Voter;
        private SmugglerVoter m_Smuggler;
        private bool m_Reported;

        /// <summary>The figure this station reports. Set by the VoterNpc that added it.</summary>
        public void Bind(VoterNpc voter)
        {
            m_Voter = voter;
        }

        /// <summary>This voter has been reported once already, right or wrong.</summary>
        public bool IsReported => m_Reported || (m_Smuggler != null && m_Smuggler.IsReported);

        private bool InBooth => m_Voter != null && m_Voter.State == VoterState.Voting && !m_Voter.HasVoted;

        public override string Prompt => CanReportNow ? Texts("prompt_report_voter") : string.Empty;

        public override string BlockedReason => InBooth && IsReported ? Texts("report_voter_done") : string.Empty;

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && CanReportNow;
        }

        /// <summary>Pressing E would do something: in a booth, during the election, not reported yet.</summary>
        private bool CanReportNow
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && !manager.IsElectionOver
                       && SmugglerRules.CanReport(InBooth, IsReported);
            }
        }

        protected virtual void Reset()
        {
            Button = InteractionButton.Use;
        }

        private void Awake()
        {
            Button = InteractionButton.Use;
            m_Voter ??= GetComponent<VoterNpc>();
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            if (!CanReportNow || manager == null)
            {
                return;
            }

            m_Reported = true;
            m_Smuggler ??= GetComponent<SmugglerVoter>();
            m_Smuggler?.MarkReported();

            bool hit = m_Smuggler != null && SmugglerRules.IsHit(m_Smuggler.IsSmugglingNow);
            if (hit)
            {
                int prevented = m_Smuggler.Stop();
                int reward = manager.CountingSettings.SmugglerReportReward;
                manager.Wallet.Add(reward);

                // Booked as a bounty like the forger's, or the end screen's day accounting
                // (ElectionStats.EndMoney) would no longer match the wallet - and counted (#3622).
                manager.Stats?.RecordSmugglerReport(reward);
                Stamp(ReportVerdict.Smuggler(prevented, reward));

                // Out of the booth, so the bundle cannot go in after all. Leave() puts him on the
                // way out, and the state change frees the booth on its own (VoterNpc).
                m_Voter?.Leave();
                return;
            }

            // Wrong: the voter was honest, and the supervisor notes the accusation.
            int penalty = manager.CountingSettings.FalseReportSuspicion;
            manager.Suspicion.Add(penalty);
            Stamp(ReportVerdict.Innocent(penalty));

            // He is not pleased about it - the face VoterMood already has for being blocked.
            if (m_Voter != null && m_Voter.TryGetComponent(out VoterMood mood))
            {
                mood.Annoy();
            }
        }

        /// <summary>The answer: the CAUGHT or INNOCENT stamp with its sound (#3641) - no verdict card.</summary>
        private static void Stamp(ReportVerdict verdict)
        {
            ElectionHud hud = ElectionHud.Instance;
            hud?.ReportStamp(verdict);
        }

        private static string Texts(string key)
        {
            ElectionHud hud = ElectionHud.Instance;
            return hud != null ? hud.Texts.Get(key) : string.Empty;
        }
    }
}
