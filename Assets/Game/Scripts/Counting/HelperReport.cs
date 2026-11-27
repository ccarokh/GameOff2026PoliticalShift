using Player;

namespace PoliticalShift.Counting
{
    /// <summary>What came of reporting a poll worker (CountingCentre.ReportHelper).</summary>
    public enum HelperReportResult
    {
        /// <summary>Nothing happened - no night, or that poll worker is already off the table.</summary>
        None,

        /// <summary>He really was forging: his box is recounted, the player is paid and suspicion drops.</summary>
        Forger,

        /// <summary>He was counting honestly: suspicion rises.</summary>
        False,
    }

    /**
     * Reporting a poll worker (#3543): E while standing at his table. Added by the
     * CountingHelper itself, so it sits on the same object as the figure and uses the figure's
     * own collider - the station behaves like every other one in the room (CountingStation:
     * night only, a prompt that is read every frame, a reason instead of the prompt when
     * pressing would do nothing).
     *
     * The prompt never says what he is. It is the same "Report poll worker" over the honest
     * one, the bought one and the forger: the pen in the forger's hand is the whole tell, and a
     * prompt that gave the answer away would make walking past the tables pointless. A report
     * can be made once per poll worker and election, right or wrong - otherwise the +10
     * suspicion of a wrong one could simply be paid again until it was a hit.
     */
    public class HelperReport : CountingStation
    {
        private CountingHelper m_Helper;

        /// <summary>The figure this station reports. Set by the CountingHelper that added it.</summary>
        public void Bind(CountingHelper helper)
        {
            m_Helper = helper;
        }

        protected override bool CanUse(UrnCarrier carrier)
        {
            return Centre != null && m_Helper != null && Centre.CanReportHelper(m_Helper);
        }

        protected override string ActionText(UrnCarrier carrier)
        {
            return T("prompt_report_helper");
        }

        /// <summary>
        /// Once reported or caught there is nothing left to report: the station stays in view
        /// and says which of the two it is, rather than silently disappearing from a figure
        /// that is still sitting right there.
        /// </summary>
        protected override string ReasonText(UrnCarrier carrier)
        {
            if (m_Helper == null)
            {
                return string.Empty;
            }

            if (m_Helper.IsReported)
            {
                return T("report_helper_done");
            }

            return m_Helper.IsOut ? T("report_helper_out") : string.Empty;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            if (Centre != null)
            {
                Centre.ReportHelper(m_Helper);
            }
        }
    }
}
