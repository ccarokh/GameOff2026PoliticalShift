using Interaction;
using Player;
using UnityEngine;
using UnityEngine.Localization;

namespace PoliticalShift.Shifts
{
    /**
     * The player's time card on the whiteboard in the management office (#3669): on the first
     * day of a campaign it hangs there under a yellow arrow, and the punch clock only takes
     * the player once he has picked it up with E. Then it is gone from the board for the rest
     * of the campaign - a restart of the day keeps it, a new campaign hangs it up again
     * (CampaignState.HasTimeCard, PunchClock.NeedsTimeCard).
     *
     * The card and its arrow (Visual) show only while the card is needed; the colliders to aim
     * at live on the Visual, so a taken card can't be looked at either. The hint reads
     * "[E] Take time card"; the clock and the yellow line at the bottom send the player here
     * as long as he has not got it.
     */
    public class TimeCard : Interactable
    {
        [Tooltip("The card, its magnet and the arrow over it: shown while the player still needs the card.")]
        [SerializeField]
        private GameObject m_Visual;

        [Tooltip("The hint while looking at the card (string table \"Interaction\").")]
        [SerializeField]
        private LocalizedString m_TakePrompt = new(DefaultTable, "time_card_take");

        private void Awake()
        {
            SetPrompt(m_TakePrompt);
            Show(PunchClock.NeedsTimeCard);
        }

        private void Update()
        {
            Show(PunchClock.NeedsTimeCard);
        }

        public override bool CanInteract(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            return base.CanInteract(player) && manager != null && !manager.IsPaused && PunchClock.NeedsTimeCard;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            manager.Campaign.TakeTimeCard();
            PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.PaperTake, transform.position);
            Show(false);
        }

        private void Show(bool on)
        {
            if (m_Visual != null && m_Visual.activeSelf != on)
            {
                m_Visual.SetActive(on);
            }
        }
    }
}
