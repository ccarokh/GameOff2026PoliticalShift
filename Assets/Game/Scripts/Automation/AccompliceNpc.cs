using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Automation
{
    /**
     * One of the player's complices (#3504): a voter on his payroll who queues, votes for his
     * party, changes at the mirror in the storage room and queues again - all by himself, all
     * day, without a single order.
     *
     * A role on a VoterNpc, like the opponent's smuggler (#3581), so the queue, the booth
     * reservation, the hammer, the ragdoll, the mood and the walk go on working untouched. What
     * this adds is the loop and the one thing the player can do about him:
     *
     *   queue -> booth (one vote) -> mirror (next costume) -> queue -> ... -> costumes gone, home
     *
     * **He wears the player's colours** - the sash and the pin of the voters (#3506), the same
     * markers the bought counter of the night wears (HelperLook). The player paid for these
     * people and has to be able to pick them out of the hall at a glance. That is the deliberate
     * opposite of the opponent's smuggler, who wears nothing at all.
     *
     * The only input: the **check**. One to two times a day a guard takes a closer look at him;
     * a red "!" stands over his head for a few seconds and E warns him. Warned, he does
     * something harmless for a moment and stays. Missed, he may not vote again today and the
     * player pays suspicion. Nothing else about him can be steered, and that is the design: a
     * fixed yield, bought in the shop, with attention as the only thing asked on top.
     *
     * He is nervous while he votes, like every automated figure of the concept who is faking -
     * eyes wandering, glancing about (CharacterTell, #3580). That is flavour, not a tell the
     * player acts on: his own people being nervous costs him nothing.
     */
    public class AccompliceNpc : MonoBehaviour
    {
        private enum Step { Queueing, ToMirror, AtMirror, GoingHome }

        /// <summary>Real seconds he needs at the mirror to change - and longer while the player is there.</summary>
        private const float MirrorSeconds = 3f;

        private AccompliceCrew m_Crew;
        private VoterNpc m_Voter;
        private VoterMood m_Mood;
        private CharacterTell m_Tell;
        private Step m_Step = Step.Queueing;
        private float m_Timer;
        private int m_RunsLeft;
        private float m_CheckStarted = -1f;
        private bool m_Warned;

        /// <summary>Booth visits he still has in him today - one vote each.</summary>
        public int RunsLeft => m_RunsLeft;

        /// <summary>Votes he has brought in today.</summary>
        public int Votes { get; private set; }

        /// <summary>
        /// On his way back to the queue (#3588): walking to the mirror or changing there - and
        /// really doing so, not already heading for the door.
        /// </summary>
        public bool IsComingBack => (m_Step == Step.ToMirror || m_Step == Step.AtMirror)
                                    && m_Voter != null && !VoterStateMachine.IsHeadingOut(m_Voter.State);

        /// <summary>He was caught at a check and may not vote again today.</summary>
        public bool IsOutForToday { get; private set; }

        /// <summary>A guard is looking at him right now - the window in which E saves him.</summary>
        public bool IsBeingChecked => m_CheckStarted >= 0f
                                      && AccompliceRules.InWindow(Time.time - m_CheckStarted, m_Crew != null ? m_Crew.ControlSeconds : AccompliceRules.DefaultControlSeconds);

        /// <summary>Seconds left of the check, 0 while none is running.</summary>
        public float CheckSecondsLeft
        {
            get
            {
                if (!IsBeingChecked)
                {
                    return 0f;
                }

                float seconds = m_Crew != null ? m_Crew.ControlSeconds : AccompliceRules.DefaultControlSeconds;
                return Mathf.Max(0f, seconds - (Time.time - m_CheckStarted));
            }
        }

        /// <summary>Pressing E on him would do something.</summary>
        public bool CanBeWarned => AccompliceRules.CanWarn(IsBeingChecked, m_Warned, IsOutForToday);

        /// <summary>The voter this role sits on.</summary>
        public VoterNpc Voter => m_Voter;

        /// <summary>Puts this voter on the player's payroll with <paramref name="runs"/> booth visits for today.</summary>
        public void Setup(AccompliceCrew crew, int runs)
        {
            m_Crew = crew;
            m_RunsLeft = Mathf.Max(0, runs);
        }

        /// <summary>A guard starts looking at him: the red "!" goes up and the window runs.</summary>
        public void BeginCheck()
        {
            if (IsOutForToday || IsBeingChecked)
            {
                return;
            }

            m_CheckStarted = Time.time;
            m_Warned = false;
        }

        /// <summary>
        /// The player warned him in time: he does something harmless for a moment and keeps his
        /// day. Returns the votes that stays worth, so the report can name them.
        /// </summary>
        public int Warn()
        {
            if (!CanBeWarned)
            {
                return 0;
            }

            m_Warned = true;
            m_CheckStarted = -1f;
            return AccompliceRules.VotesLeft(m_RunsLeft);
        }

        /// <summary>
        /// Nobody warned him: he is out for the rest of the day. Returns the votes it cost, for
        /// the report. His day ends here, so he walks home rather than standing about.
        /// </summary>
        public int Expose()
        {
            if (IsOutForToday)
            {
                return 0;
            }

            IsOutForToday = true;
            m_CheckStarted = -1f;
            int lost = AccompliceRules.VotesLeft(m_RunsLeft);
            m_RunsLeft = 0;
            GoHome();
            return lost;
        }

        private void Awake()
        {
            m_Voter = GetComponent<VoterNpc>();
            m_Mood = GetComponent<VoterMood>();
            if (m_Voter != null)
            {
                m_Voter.Voted += OnVoted;
                m_Voter.ReachedDestination += OnArrived;
            }
        }

        private void OnDestroy()
        {
            if (m_Voter != null)
            {
                m_Voter.Voted -= OnVoted;
                m_Voter.ReachedDestination -= OnArrived;
            }
        }

        private void Update()
        {
            ShowTell();
            MissedCheck();
            if (m_Step == Step.AtMirror)
            {
                // The player at the mirror comes first: the complice waits in front of it, which
                // is what the concept asks for - he never pushes in.
                if (m_Crew != null && m_Crew.IsMirrorBusy)
                {
                    return;
                }

                m_Timer -= Time.deltaTime;
                if (m_Timer <= 0f)
                {
                    Rejoin();
                }
            }
        }

        /// <summary>The red "!" while he is checked, and the nerves while he votes.</summary>
        private void ShowTell()
        {
            m_Tell ??= m_Mood != null ? m_Mood.Tell : null;
            if (m_Tell == null)
            {
                return;
            }

            bool sign = AccompliceRules.ShowsSign(IsBeingChecked, m_Warned, IsOutForToday);
            bool faking = m_Voter != null && m_Voter.State == VoterState.Voting && !m_Voter.HasVoted;
            m_Tell.Show(sign ? TellSign.Alert : TellSign.None, sign || faking);
        }

        /// <summary>The window ran out without a warning - he is out, and the crew reports it.</summary>
        private void MissedCheck()
        {
            if (m_CheckStarted < 0f || IsBeingChecked)
            {
                return;
            }

            if (AccompliceRules.IsMissed(true, m_Warned, IsOutForToday))
            {
                m_Crew?.OnCheckMissed(this);
            }
            else
            {
                m_CheckStarted = -1f;
            }
        }

        private void OnVoted(VoterNpc voter, Party party)
        {
            Votes++;
            m_RunsLeft = Mathf.Max(0, m_RunsLeft - 1);
            m_Crew?.OnVoted(this);

            // His vote is in; the booth lets go of him by itself. Off to the mirror, or home
            // when the costumes are used up.
            if (IsOutForToday || m_RunsLeft <= 0 || m_Crew == null || !m_Crew.IsOpen)
            {
                GoHome();
                return;
            }

            Vector3 mirror = m_Crew.MirrorPoint;
            m_Step = Step.ToMirror;
            if (m_Voter == null || !m_Voter.GoTo(mirror))
            {
                // No way there (no NavMesh under the mirror): he changes where he stands rather
                // than standing still for the rest of the day.
                m_Step = Step.AtMirror;
                m_Timer = MirrorSeconds;
            }
        }

        private void OnArrived(VoterNpc voter)
        {
            if (m_Step != Step.ToMirror)
            {
                return;
            }

            m_Step = Step.AtMirror;
            m_Timer = MirrorSeconds;
        }

        /// <summary>Changed and back in the queue - or home, if the queue has no room for him.</summary>
        private void Rejoin()
        {
            m_Step = Step.Queueing;
            if (m_Crew == null || !m_Crew.TryRejoin(m_Voter))
            {
                GoHome();
            }
        }

        private void GoHome()
        {
            m_Step = Step.GoingHome;
            m_Voter?.Leave();
        }
    }
}
