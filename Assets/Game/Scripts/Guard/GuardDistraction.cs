using System;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /**
     * The election supervisor following a distraction (#3567, Distraction): when one that draws
     * him is raised and he is free for it (DistractionRules.Follows: on day duty, not after the
     * player, not on another errand, not dealing with one already), he leaves his patrol as an
     * errand, walks to its spot, and deals with it for its game minutes - looking at it, hands
     * on his hips and scratching his head. His view on the floor stays with him, so it lies on
     * the mess, not on the corridor: he sees nothing out there meanwhile, and hears nothing either
     * (on an errand he does not listen, #3577). Then he goes back to his post.
     *
     * He catches the player at it only with his own eyes: a player in his drawn view with a free
     * line to the head, close to the mess (CatchRadius), costs the suspicion of a catch - once per
     * distraction. The pop itself is anonymous.
     *
     * At night his errand is taken over by the night (BeginNight): the distraction simply ends.
     * Added by the supervisor himself (Apply).
     */
    public class GuardDistraction : MonoBehaviour
    {
        private enum Phase { None, Going, Busy }

        /// <summary>He stops this far from the spot (m).</summary>
        private const float StopDistance = 0.35f;

        /// <summary>Seconds between the two gestures while he deals with it.</summary>
        private const float GestureSeconds = 2.5f;

        private ElectionSupervisor m_Supervisor;
        private GuardSight m_Sight;
        private HumanEmote m_Emote;
        private Phase m_Phase;
        private Distraction m_Current;
        private float m_EndMinute;
        private float m_Gesture;
        private bool m_Caught;

        /// <summary>A distraction he dealt with is done (he leaves for his post) - or ended unfinished (the night took him).</summary>
        public static event Action<Distraction> Finished;

        /// <summary>He is on his way to a distraction or dealing with it.</summary>
        public bool IsActive => m_Phase != Phase.None;

        /// <summary>He is at it (not on his way any more).</summary>
        public bool IsBusy => m_Phase == Phase.Busy;

        /// <summary>The distraction he follows right now (default if none).</summary>
        public Distraction Current => m_Current;

        /// <summary>The player was caught at the current one.</summary>
        public bool CaughtPlayer => m_Caught;

        /// <summary>The game minute he is done (while busy).</summary>
        public float EndMinute => m_EndMinute;

        public static GuardDistraction Apply(ElectionSupervisor supervisor)
        {
            if (!supervisor.TryGetComponent(out GuardDistraction distraction))
            {
                distraction = supervisor.gameObject.AddComponent<GuardDistraction>();
            }

            return distraction;
        }

        private void Awake()
        {
            m_Supervisor = GetComponent<ElectionSupervisor>();
        }

        private void OnEnable()
        {
            Distractions.Raised += OnRaised;
        }

        private void OnDisable()
        {
            Distractions.Raised -= OnRaised;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Finished = null;
        }

        private void OnRaised(Distraction distraction)
        {
            if (m_Supervisor == null || !DistractionRules.DrawsSupervisor(distraction.Guards))
            {
                return;
            }

            bool busyElsewhere = m_Supervisor.IsOnErrand || (m_Supervisor.Chaser != null && m_Supervisor.Chaser.IsBusy);
            if (!DistractionRules.Follows(m_Supervisor.IsOnDayDuty, busyElsewhere, IsActive) || !m_Supervisor.BeginErrand())
            {
                return;
            }

            m_Current = distraction;
            m_Phase = Phase.Going;
            m_Caught = false;
            m_Sight = m_Supervisor.Sight;
            m_Emote = GetComponentInChildren<HumanEmote>();
        }

        private void Update()
        {
            if (m_Phase == Phase.None)
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsElectionOver || !m_Supervisor.IsOnErrand
                || (m_Supervisor.Chaser != null && m_Supervisor.Chaser.IsBusy))
            {
                // The night (or the end) took him over, or he went after the player (#3612): the errand is not ours any more.
                End(false);
                return;
            }

            CheckCaught(manager);
            switch (m_Phase)
            {
                case Phase.Going:
                    if (m_Supervisor.ErrandWalk(m_Current.Spot, StopDistance))
                    {
                        m_Phase = Phase.Busy;
                        m_EndMinute = DistractionRules.EndMinute(manager.Clock.ElapsedMinutes, m_Current.GameMinutes);
                        m_Gesture = 0f;
                    }

                    break;

                case Phase.Busy:
                    m_Supervisor.ErrandFace(m_Current.LookAt);
                    Gesture();
                    if (DistractionRules.IsOver(manager.Clock.ElapsedMinutes, m_EndMinute))
                    {
                        End(true);
                    }

                    break;
            }
        }

        /// <summary>Done (or taken over): back on his patrol, and the place knows it.</summary>
        private void End(bool finished)
        {
            Distraction done = m_Current;
            m_Phase = Phase.None;
            if (m_Emote != null)
            {
                m_Emote.Show(HandPose.Relaxed, BodyMotion.Breathe);
            }

            if (finished && m_Supervisor.IsOnErrand)
            {
                m_Supervisor.EndErrand();
            }

            Finished?.Invoke(done);
        }

        /// <summary>Hands on his hips, then scratching his head - by turns, while he looks at the mess.</summary>
        private void Gesture()
        {
            if (m_Emote == null)
            {
                return;
            }

            m_Gesture -= Time.deltaTime;
            if (m_Gesture > 0f)
            {
                return;
            }

            m_Gesture = GestureSeconds;
            bool hips = m_Emote.Hands != HandPose.OnHips;
            m_Emote.Show(hips ? HandPose.OnHips : HandPose.ScratchHead, hips ? BodyMotion.Tap : BodyMotion.Lean);
        }

        /// <summary>The player in his view close to the mess: caught at it, once (#3567).</summary>
        private void CheckCaught(GameManager manager)
        {
            if (m_Caught || m_Sight == null || m_Current.CatchRadius <= 0f || manager.Player == null)
            {
                return;
            }

            Vector3 player = manager.Player.transform.position;
            bool near = Vector3.Distance(Flat(player), Flat(m_Current.LookAt)) <= m_Current.CatchRadius;
            if (!near || !DistractionRules.CatchesPlayer(m_Sight.Active, m_Sight.Contains(player), m_Sight.HasLineToPlayer(), m_Caught))
            {
                return;
            }

            m_Caught = true;
            m_Sight.Alarm(GuardHitRules.AlarmSeconds);
            manager.Suspicion.Add(SuspicionFor(m_Current.SeenSuspicion, manager));
        }

        /// <summary>What being caught at a distraction costs: its own value, else what any catch costs.</summary>
        public static int SuspicionFor(int seenSuspicion, GameManager manager)
        {
            if (seenSuspicion > 0)
            {
                return seenSuspicion;
            }

            CountingSettings settings = manager != null ? manager.CountingSettings : null;
            return settings != null ? settings.SuspicionPerCatch : CountingSettings.DefaultSuspicionPerCatch;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
