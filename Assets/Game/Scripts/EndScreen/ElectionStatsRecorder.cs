using PoliticalShift.BallotMiniGame;
using PoliticalShift.Health;
using PoliticalShift.Shop;
using PoliticalShift.Voters;
using TimeSystem;
using UnityEngine;

namespace PoliticalShift.EndScreen
{
    /**
     * Writes what happens in a level into the GameManager's ElectionStats (#3486):
     * booth visits (VotingBooth.VisitEnded), purchases (ShopState.Purchased), hits on
     * voters (PlayerBat.HitVoter), knock-outs (PlayerHealth.KnockedOut) and the vote
     * counters at every full game hour (GameClock.HourChanged, GameManager.RecordHour).
     *
     * The GameManager creates it with every level; it lives and dies with the level.
     */
    public class ElectionStatsRecorder : MonoBehaviour
    {
        private GameManager m_Manager;
        private ShopState m_Shop;
        private GameClock m_Clock;
        private PlayerBat m_Bat;
        private PlayerHealth m_Health;

        #region Unity Event Functions

        private void OnEnable()
        {
            m_Manager = GameManager.Instance;
            if (m_Manager == null)
            {
                return;
            }

            m_Shop = m_Manager.Shop;
            m_Clock = m_Manager.Clock;
            VotingBooth.VisitEnded += OnVisitEnded;
            m_Shop.Purchased += OnPurchased;
            m_Clock.HourChanged += OnHourChanged;
        }

        private void OnDisable()
        {
            VotingBooth.VisitEnded -= OnVisitEnded;
            if (m_Shop != null)
            {
                m_Shop.Purchased -= OnPurchased;
            }

            if (m_Clock != null)
            {
                m_Clock.HourChanged -= OnHourChanged;
            }

            SetPlayer(null, null);
        }

        private void Update()
        {
            // The bat is added by the player's tools on their own start - pick it up once it is there.
            if (m_Manager == null || m_Manager.Player == null)
            {
                return;
            }

            if (m_Bat == null || m_Health == null)
            {
                GameObject player = m_Manager.Player.gameObject;
                SetPlayer(player.GetComponent<PlayerBat>(), player.GetComponent<PlayerHealth>());
            }
        }

        #endregion

        #region Private Methods

        private void SetPlayer(PlayerBat bat, PlayerHealth health)
        {
            if (bat != m_Bat)
            {
                if (m_Bat != null)
                {
                    m_Bat.HitVoter -= OnHitVoter;
                }

                m_Bat = bat;
                if (m_Bat != null)
                {
                    m_Bat.HitVoter += OnHitVoter;
                }
            }

            if (health != m_Health)
            {
                if (m_Health != null)
                {
                    m_Health.KnockedOut -= OnKnockedOut;
                }

                m_Health = health;
                if (m_Health != null)
                {
                    m_Health.KnockedOut += OnKnockedOut;
                }
            }
        }

        private void OnVisitEnded(VotingBooth booth, BallotSessionSummary summary)
        {
            m_Manager.Stats.RecordBoothVisit(summary, m_Manager.PlayerParty, m_Manager.RewardPerVote, m_Manager.PenaltyPerWrongBallot);
        }

        private void OnPurchased(ShopItem item, int count)
        {
            m_Manager.Stats.RecordPurchase(item, item != null ? item.Price : 0);
        }

        private void OnHitVoter(VoterNpc voter, HitReaction reaction)
        {
            m_Manager.Stats.RecordBonk();
        }

        private void OnKnockedOut()
        {
            m_Manager.Stats.RecordKnockOut(m_Clock.ElapsedMinutes / ClockTime.MinutesPerHour);
        }

        private void OnHourChanged(int hourOfDay)
        {
            m_Manager.RecordHour();
        }

        #endregion
    }
}
