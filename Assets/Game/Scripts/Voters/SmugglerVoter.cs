using PoliticalShift.Automation;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * One of the opponent's smugglers (#3581): an ordinary voter who puts several of the
     * opponent's ballots into the box at once.
     *
     * A role on the VoterNpc, not an NPC of its own - that was the point of doing it this way.
     * The queue, the booth reservation, the hammer, the ragdoll, the mood and the walk all go
     * on working without knowing he exists; the only two things that change are how many
     * ballots he hands in (VoterNpc.Ballots) and that he glances about with a yellow "?" over
     * his head while he is at it.
     *
     * **He wears no marker.** That is the deliberate asymmetry with the player's own people,
     * who wear his colours so he can count them: the opponent's man looks like any other
     * voter, and the only way to find him is to watch the booths. Outside the booth there is
     * nothing to see at all.
     *
     * Two ways to stop him, both already in the game:
     * - Reporting him (VoterReport, E while he is in the booth): the guard at his post takes
     *   him out and the smuggled ballots never count.
     * - Hitting him. Any voter that flees casts no vote (VoterRules.CountsVote), so the hammer
     *   works too - the loud way, with the guard's view to think about, instead of the quiet one.
     */
    public class SmugglerVoter : MonoBehaviour
    {
        private VoterNpc m_Voter;
        private VoterMood m_Mood;
        private CharacterTell m_Tell;
        private int m_Smuggled;

        /// <summary>Ballots he smuggles on top of his own vote.</summary>
        public int Smuggled => m_Smuggled;

        /// <summary>He was reported or taken out - the bundle never goes in.</summary>
        public bool IsStopped { get; private set; }

        /// <summary>The player has already reported this voter, right or wrong (once per voter).</summary>
        public bool IsReported { get; private set; }

        /// <summary>
        /// He is putting the bundle in at this very moment - the only state in which reporting
        /// him is a hit, and the only one in which he shows the yellow "?".
        /// </summary>
        public bool IsSmugglingNow => m_Voter != null
                                      && SmugglerRules.IsSmugglingNow(m_Voter.State == VoterState.Voting, m_Voter.HasVoted, IsStopped);

        /// <summary>
        /// Makes this voter one of the opponent's smugglers, with <paramref name="smuggled"/>
        /// ballots on top of his own vote.
        /// </summary>
        public void Setup(int smuggled)
        {
            m_Smuggled = Mathf.Max(0, smuggled);
            if (m_Voter != null)
            {
                m_Voter.Ballots = SmugglerRules.Ballots(m_Smuggled);
            }
        }

        /// <summary>
        /// Reported, or stopped some other way: the bundle is taken off him and he casts the one
        /// vote he came with at most. Returns the opponent votes this kept out of the count.
        /// </summary>
        public int Stop()
        {
            if (IsStopped)
            {
                return 0;
            }

            IsStopped = true;
            int prevented = SmugglerRules.VotesPrevented(m_Smuggled);
            if (m_Voter != null)
            {
                m_Voter.Ballots = 1;
            }

            return prevented;
        }

        /// <summary>The player reported this voter - once per voter, whatever came of it.</summary>
        public void MarkReported()
        {
            IsReported = true;
        }

        private void Awake()
        {
            m_Voter = GetComponent<VoterNpc>();
            m_Mood = GetComponent<VoterMood>();
            if (m_Voter != null && m_Smuggled > 0)
            {
                m_Voter.Ballots = SmugglerRules.Ballots(m_Smuggled);
            }
        }

        private void Update()
        {
            // The mood owns the face, so the tell is only held here and folded in there (#3580).
            m_Tell ??= m_Mood != null ? m_Mood.Tell : null;
            if (m_Tell == null)
            {
                return;
            }

            bool smuggling = IsSmugglingNow;
            m_Tell.Show(smuggling ? TellSign.Doubt : TellSign.None, smuggling);
        }
    }
}
