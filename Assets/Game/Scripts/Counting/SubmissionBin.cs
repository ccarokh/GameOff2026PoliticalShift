using Player;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * The collection bin of the counting room: a signed box handed in here goes into the
     * official result. The poll workers hand in their boxes here as well.
     */
    public class SubmissionBin : CountingStation
    {
        [Tooltip("Where a poll worker stands to hand in a box.")]
        [SerializeField]
        private Transform m_StandPoint;

        public Transform StandPoint => m_StandPoint != null ? m_StandPoint : transform;

        protected override bool CanUse(UrnCarrier carrier)
        {
            return carrier != null && carrier.Urn != null && carrier.Urn.IsClosed;
        }

        protected override string ActionText(UrnCarrier carrier)
        {
            return carrier != null && carrier.Urn != null ? T("prompt_submit", carrier.Urn.Id) : string.Empty;
        }

        protected override string ReasonText(UrnCarrier carrier)
        {
            return carrier != null && carrier.Urn != null && !carrier.Urn.IsClosed ? T("submit_not_signed") : string.Empty;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            Urn urn = CarrierOf(player).Release();
            Centre.SubmitByPlayer(urn);
        }
    }
}
