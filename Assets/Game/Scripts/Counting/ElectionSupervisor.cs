using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /// <summary>Where the supervisor is, in the terms of the counting HUD's lane.</summary>
    public enum SupervisorLane
    {
        /// <summary>By day at the check-in desk, or the counting centre is not open yet.</summary>
        Day,

        /// <summary>In the guard room - he sees nothing of the counting room.</summary>
        Home,

        /// <summary>On his way to the counting room.</summary>
        Coming,

        /// <summary>Standing in the doorway, looking in.</summary>
        Door,

        /// <summary>In the counting room.</summary>
        Room,

        /// <summary>On his way back to the guard room.</summary>
        Returning,
    }

    /**
     * The election supervisor - the only one who keeps an eye on the player. By day he
     * stands at the check-in desk. When the counting centre opens he goes to the guard room
     * (Home) and from there he only checks by coming over: every now and then he steps into
     * the doorway of the counting room and looks around. In the guard room he sees nothing of it.
     *
     * His way runs over a small graph of points (Nodes, Links) through the guard room, the
     * hall and the doors; he walks without a sound - the HUD lane shows where he is. He sees
     * (CanSee) in a cone in front of him, as far as the walls let him; what he sees decides
     * the CountingCentre.
     *
     * The time until his next look shrinks with the suspicion (GameManager.Suspicion).
     *
     * By day he is not only scenery either (#3526, region Day Patrol): he walks between his
     * check-in post in the corridor and the break room and back. While he is on duty his
     * view lies on the floor (GuardSight, #3530): a weapon hit of the player inside it sends
     * him after them, and the taser comes when he grabs them (#3539). Same character, same way graph, same Walk - only the states,
     * the timers and what he notices are its own.
     */
    public class ElectionSupervisor : MonoBehaviour
    {
        private enum State { Day, GoingHome, Home, ToDoor, AtDoor, Returning, DayToBreak, DayBreak, DayToPost, DayErrand }

        [Tooltip("The points of his ways (guard room, hall, doors, platforms, voting room).")]
        [SerializeField]
        private Transform[] m_Nodes = new Transform[0];

        [Tooltip("Which points are connected (indices into Nodes).")]
        [SerializeField]
        private Vector2Int[] m_Links = new Vector2Int[0];

        [SerializeField]
        private int m_HomeNode;

        [SerializeField]
        private int m_DoorNode;

        [Tooltip("A point in the middle of the counting room - he looks at it from the doorway.")]
        [SerializeField]
        private Transform m_RoomCenter;

        [SerializeField]
        private float m_EyeHeight = 1.55f;

        private readonly List<Vector3> m_Path = new();
        private float m_PathLength;
        private float m_ApproachFrom;
        private CountingCentre m_Centre;
        private State m_State = State.Day;
        private float m_Timer;
        private float m_PatrolTimer;
        private float m_LookBase;
        private Collider[] m_OwnColliders;

        public SupervisorLane Lane => m_State switch
        {
            State.Day or State.DayToBreak or State.DayBreak or State.DayToPost => SupervisorLane.Day,
            State.GoingHome => SupervisorLane.Returning,
            State.Home => SupervisorLane.Home,
            State.ToDoor => SupervisorLane.Coming,
            State.AtDoor => SupervisorLane.Door,
            _ => SupervisorLane.Returning,
        };

        /// <summary>Approach at the door of the counting room (in it: 1).</summary>
        private const float DoorApproach = 0.86f;

        /// <summary>
        /// 0 = harmless (guard room, voting room), 1 = in the counting room: how close the danger is
        /// (for the HUD lane). On his way it follows how much of the way he has done - it only ever
        /// grows while he comes and only ever shrinks while he goes back, however the corridors
        /// wind (a straight-line distance would swing back and forth).
        /// </summary>
        public float Approach
        {
            get
            {
                switch (Lane)
                {
                    case SupervisorLane.Room: return 1f;
                    case SupervisorLane.Door: return DoorApproach;
                    case SupervisorLane.Coming: return Mathf.Lerp(m_ApproachFrom, DoorApproach, PathProgress);
                    case SupervisorLane.Returning: return Mathf.Lerp(m_ApproachFrom, 0f, PathProgress);
                    default: return 0f;
                }
            }
        }

        /// <summary>0 at the start of his current way, 1 at its end.</summary>
        private float PathProgress => m_PathLength > 0.01f ? Mathf.Clamp01(1f - RemainingPath() / m_PathLength) : 1f;

        private float RemainingPath()
        {
            if (m_Path.Count == 0)
            {
                return 0f;
            }

            float length = Vector3.Distance(Flat(transform.position), Flat(m_Path[0]));
            for (int i = 1; i < m_Path.Count; i++)
            {
                length += Vector3.Distance(Flat(m_Path[i - 1]), Flat(m_Path[i]));
            }

            return length;
        }

        /// <summary>Real seconds until he next sets off from the guard room to look through the door - roughly.</summary>
        public float NextVisitIn => Mathf.Max(0f, m_PatrolTimer);

        /// <summary>
        /// Real seconds until he reaches the door of the counting room, or -1 while he is not on
        /// his way there (#3582). What is left of his path divided by his walking speed - the
        /// path, not the straight line, because the corridors wind and the straight line would
        /// jump about as he turns a corner.
        ///
        /// This is the clock the warning window runs on: the last CountingSettings.WarnSeconds
        /// of it are when the red "!" stands over a faking poll worker's head.
        /// </summary>
        public float ArrivesAtDoorIn
        {
            get
            {
                if (m_State != State.ToDoor)
                {
                    return -1f;
                }

                float speed = m_Centre != null ? m_Centre.Settings.SupervisorWalkSpeed : DaySettings.WalkSpeed;
                return speed > 0.01f ? RemainingPath() / speed : 0f;
            }
        }

        /// <summary>
        /// He is on his way to the counting room or standing in its door (#3582) - the stretch in
        /// which a forged record on a table can cost its poll worker the election. While he walks
        /// back or sits in the guard room he sees nothing of the room, so the figures get to work
        /// again.
        /// </summary>
        public bool IsAtTheDoorOrComing => m_State == State.ToDoor || m_State == State.AtDoor;

        /// <summary>He has reached the door this frame - the moment the catch is decided (#3582).</summary>
        public event System.Action ReachedDoor;

        #region Unity Event Functions

        private void Awake()
        {
            m_OwnColliders = GetComponentsInChildren<Collider>();
            SetUpSight();
        }

        private void Update()
        {
            m_Sight.Active = IsWatchingByDay;

            // By day he walks his own patrol (#3526, region Day Patrol); BeginNight takes over at 20:00.
            if (IsDayState)
            {
                UpdateDayPatrol();
                return;
            }

            if (m_Centre == null)
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            if (manager != null && manager.IsElectionOver)
            {
                return;
            }

            float dt = Time.deltaTime;
            switch (m_State)
            {
                case State.Home:
                    FaceTowards(transform.position + Vector3.forward);
                    m_PatrolTimer -= dt;
                    if (m_PatrolTimer <= 0f)
                    {
                        SetOff(m_DoorNode, State.ToDoor);
                        m_Centre.ReportFootsteps();
                    }

                    break;

                case State.GoingHome:
                case State.Returning:
                    if (Walk(dt))
                    {
                        m_State = State.Home;
                        m_PatrolTimer = NextPatrol();
                    }

                    break;

                case State.ToDoor:
                    if (Walk(dt))
                    {
                        m_State = State.AtDoor;
                        Vector2 range = m_Centre.Settings.DoorLookSeconds;
                        m_Timer = Random.Range(range.x, range.y);
                        m_LookBase = Yaw(m_RoomCenter != null ? m_RoomCenter.position : transform.position - Vector3.forward);

                        // He is looking in: whoever is still forging unwarned is caught (#3582).
                        ReachedDoor?.Invoke();
                    }

                    break;

                case State.AtDoor:
                    m_Timer -= dt;
                    SetYaw(m_LookBase + Mathf.Sin(m_Timer * 1.4f) * 30f);
                    if (m_Timer <= 0f)
                    {
                        SetOff(m_HomeNode, State.Returning);
                    }

                    break;
            }
        }

        #endregion

        #region Public Methods

        /// <summary>The counting centre opened: off to the guard room.</summary>
        public void BeginNight(CountingCentre centre)
        {
            // A chase of the day ends with the day (#3539): the night has its own rounds.
            if (m_Chaser != null)
            {
                m_Chaser.Stop();
            }

            // ... and so does a look at a noise (#3577).
            if (m_Hearing != null)
            {
                m_Hearing.Cancel();
            }

            m_Centre = centre;
            m_PatrolTimer = NextPatrol();
            SetOff(m_HomeNode, State.GoingHome);
        }

        /// <summary>
        /// Whether he sees <paramref name="point"/> right now: not from the guard room or the
        /// voting room, within his view cone and range, with nothing in between.
        /// </summary>
        public bool CanSee(Vector3 point)
        {
            if (m_Centre == null)
            {
                return false;
            }

            switch (m_State)
            {
                case State.Day:
                case State.Home:
                // The day patrol has its own eyes (GuardSight, #3530); the night sees nothing of it.
                case State.DayToBreak:
                case State.DayBreak:
                case State.DayToPost:
                case State.DayErrand:
                    return false;
            }

            Vector3 eye = transform.position + Vector3.up * m_EyeHeight;
            Vector3 to = point - eye;
            float distance = to.magnitude;
            CountingSettings settings = m_Centre.Settings;
            if (distance > settings.ViewRange || distance < 0.01f)
            {
                return false;
            }

            Vector3 flatTo = Flat(to);
            if (flatTo.sqrMagnitude > 0.0001f && Vector3.Angle(Flat(transform.forward), flatTo) > settings.ViewHalfAngle)
            {
                return false;
            }

            RaycastHit[] hits = Physics.RaycastAll(eye, to / distance, distance - 0.3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (IsOwn(hit.collider) || IsPlayer(hit.collider))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        /// <summary>He caught the player: he'll be back sooner.</summary>
        public void OnPlayerCaught()
        {
            m_PatrolTimer = Mathf.Min(m_PatrolTimer, 12f);
        }

        #endregion

        #region Walking

        private void SetOff(int targetNode, State state)
        {
            // The lane goes on from where it is (e.g. back from the door: from 0.86 down to 0).
            m_ApproachFrom = Approach;
            m_Path.Clear();
            int from = NearestNode(transform.position);
            foreach (int node in FindPath(from, targetNode))
            {
                m_Path.Add(NodePosition(node));
            }

            m_State = state;
            m_PathLength = RemainingPath();
        }

        /// <summary>Walks along the path; true once at its end.</summary>
        private bool Walk(float dt)
        {
            if (m_Path.Count == 0)
            {
                return true;
            }

            // By day there is no counting centre yet: the day patrol has its own speed (#3526).
            float speed = m_Centre != null ? m_Centre.Settings.SupervisorWalkSpeed : DaySettings.WalkSpeed;
            Vector3 target = m_Path[0];
            target.y = transform.position.y;
            Vector3 to = target - transform.position;
            float step = speed * dt;
            if (to.magnitude <= step)
            {
                transform.position = target;
                m_Path.RemoveAt(0);
            }
            else
            {
                transform.position += to.normalized * step;
                FaceTowards(target);
            }

            return m_Path.Count == 0;
        }

        private int NearestNode(Vector3 position)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < m_Nodes.Length; i++)
            {
                if (m_Nodes[i] == null)
                {
                    continue;
                }

                float d = (Flat(m_Nodes[i].position) - Flat(position)).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>The nodes from <paramref name="from"/> to <paramref name="to"/> over the links (breadth first), both included.</summary>
        private List<int> FindPath(int from, int to)
        {
            var previous = new int[m_Nodes.Length];
            for (int i = 0; i < previous.Length; i++)
            {
                previous[i] = -2;
            }

            var queue = new Queue<int>();
            queue.Enqueue(from);
            previous[from] = -1;
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                if (node == to)
                {
                    break;
                }

                foreach (Vector2Int link in m_Links)
                {
                    int next = link.x == node ? link.y : link.y == node ? link.x : -1;
                    if (next >= 0 && next < previous.Length && previous[next] == -2)
                    {
                        previous[next] = node;
                        queue.Enqueue(next);
                    }
                }
            }

            var path = new List<int>();
            if (previous[to] == -2)
            {
                path.Add(to);
                return path;
            }

            for (int node = to; node != -1; node = previous[node])
            {
                path.Insert(0, node);
            }

            return path;
        }

        private Vector3 NodePosition(int index)
        {
            return index >= 0 && index < m_Nodes.Length && m_Nodes[index] != null ? m_Nodes[index].position : transform.position;
        }

        /// <summary>
        /// Real seconds until his next round: the tuned interval, shortened by the player's
        /// suspicion and - since #3488 - by how far up the ladder the campaign is
        /// (CampaignRules.PatrolFactor). The nights get longer with every election, so the
        /// room has to get busier with them; otherwise the counting table is the one place
        /// that only ever gets easier.
        /// </summary>
        private float NextPatrol()
        {
            Vector2 range = m_Centre.Settings.PatrolInterval;
            GameManager manager = GameManager.Instance;
            float suspicion = manager != null ? manager.Suspicion.Fraction : 0f;
            int election = manager != null ? manager.Election : 1;
            return Random.Range(range.x, range.y) * (1f - 0.5f * suspicion)
                * CampaignRules.PatrolFactor(election, m_Centre.Settings.PatrolPerElection);
        }

        private void FaceTowards(Vector3 point)
        {
            Vector3 to = Flat(point - transform.position);
            if (to.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 10f);
            }
        }

        private float Yaw(Vector3 point)
        {
            Vector3 to = Flat(point - transform.position);
            return to.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(to).eulerAngles.y : transform.eulerAngles.y;
        }

        private void SetYaw(float yaw)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, yaw, 0f), Time.deltaTime * 6f);
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private bool IsOwn(Collider c)
        {
            foreach (Collider own in m_OwnColliders)
            {
                if (own == c)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPlayer(Collider c)
        {
            GameManager manager = GameManager.Instance;
            return manager != null && manager.Player != null && c.transform.IsChildOf(manager.Player.transform);
        }

        #endregion

        #region Errands

        private readonly List<Vector3> m_ErrandPath = new();
        private Vector3 m_ErrandTarget = new(float.NaN, 0f, 0f);
        private float m_ErrandRepathIn;

        /// <summary>He is on an errand (BeginErrand): his patrol waits, somebody else tells him where to go.</summary>
        public bool IsOnErrand => m_State == State.DayErrand;

        /// <summary>
        /// Leaves his day patrol for an errand - e.g. collecting the toys of a dart battle: from
        /// now on ErrandWalk moves him, until EndErrand sends him back to his post. Only by day;
        /// false at night or without a day patrol.
        /// </summary>
        public bool BeginErrand()
        {
            if (!IsOnDayDuty)
            {
                return false;
            }

            m_State = State.DayErrand;
            if (m_Hearing != null)
            {
                m_Hearing.Cancel();   // the errand has him now, not a noise (#3577)
            }

            m_Path.Clear();
            m_ErrandPath.Clear();
            m_ErrandTarget = new Vector3(float.NaN, 0f, 0f);
            m_StareLeft = 0f;
            return true;
        }

        /// <summary>
        /// One frame of the errand: walks towards <paramref name="target"/> along the NavMesh (the
        /// way is found again now and then - the target may move) and stops
        /// <paramref name="stopDistance"/> m before it, facing it. True once there.
        /// </summary>
        public bool ErrandWalk(Vector3 target, float stopDistance)
        {
            if (!IsOnErrand)
            {
                return false;
            }

            float dt = Time.deltaTime;
            if (Flat(target - transform.position).magnitude <= stopDistance)
            {
                m_ErrandPath.Clear();
                FaceTowards(target);
                return true;
            }

            m_ErrandRepathIn -= dt;
            if (m_ErrandPath.Count == 0 || m_ErrandRepathIn <= 0f || Flat(target - m_ErrandTarget).sqrMagnitude > 0.25f)
            {
                m_ErrandRepathIn = 0.5f;
                m_ErrandTarget = target;
                m_ErrandPath.Clear();
                var path = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.CalculatePath(transform.position, target, UnityEngine.AI.NavMesh.AllAreas, path)
                    && path.corners.Length > 1)
                {
                    for (int i = 1; i < path.corners.Length; i++)
                    {
                        m_ErrandPath.Add(path.corners[i]);
                    }
                }
                else
                {
                    m_ErrandPath.Add(target);
                }
            }

            float speed = DaySettings.WalkSpeed;
            Vector3 next = m_ErrandPath[0];
            next.y = transform.position.y;
            Vector3 to = next - transform.position;
            float step = speed * dt;
            if (to.magnitude <= step)
            {
                transform.position = next;
                m_ErrandPath.RemoveAt(0);
            }
            else
            {
                transform.position += to.normalized * step;
                FaceTowards(next);
            }

            return false;
        }

        /// <summary>Turns him towards <paramref name="point"/> during an errand.</summary>
        public void ErrandFace(Vector3 point)
        {
            FaceTowards(point);
        }

        /// <summary>The errand is done: back to his post, and on with the patrol.</summary>
        public void EndErrand()
        {
            if (!IsOnErrand)
            {
                return;
            }

            m_ErrandPath.Clear();
            if (HasDayPatrol)
            {
                SetOff(m_PostNode, State.DayToPost);
            }
            else
            {
                m_State = State.Day;
            }
        }

        #endregion

        #region Day Patrol (#3526)

        [Header("Day patrol (#3526)")]
        [Tooltip("Durations and what he notices by day. Empty = the built-in defaults.")]
        [SerializeField]
        private PoliticalShift.Guard.GuardDaySettings m_DaySettings;

        [Tooltip("His check-in post in the corridor (index into Nodes). Post or break room left at -1 = no day patrol at all.")]
        [SerializeField]
        private int m_PostNode = -1;

        [Tooltip("Where he spends his break, out of the corridor (index into Nodes).")]
        [SerializeField]
        private int m_BreakNode = -1;

        [Tooltip("What he turns to during his break (the coffee counter). Empty = he keeps the way he came.")]
        [SerializeField]
        private Transform m_BreakLookAt;

        [Tooltip("Looping source for his footsteps while he walks his day patrol. The clip comes with the audio pass.")]
        [SerializeField]
        private AudioSource m_DaySteps;

        // The steps' volume as set on their source, before the slider (-1 = not read yet).
        private float m_DayStepsVolume = -1f;

        private float m_DayElapsed;
        private float m_DayRoll = 0.5f;
        private bool m_FirstPost = true;
        private float m_StareLeft;
        private Vector3 m_StareAt;
        private Quaternion m_PostFacing = Quaternion.identity;
        private bool m_PostFacingKnown;
        private float m_LookSeconds;
        private static PoliticalShift.Guard.GuardDaySettings s_DefaultDaySettings;
        private PoliticalShift.Guard.GuardSight m_Sight;

        /// <summary>The day settings asset, or the built-in defaults. Never null.</summary>
        public PoliticalShift.Guard.GuardDaySettings DaySettings
        {
            get
            {
                if (m_DaySettings != null)
                {
                    return m_DaySettings;
                }

                return s_DefaultDaySettings != null
                    ? s_DefaultDaySettings
                    : s_DefaultDaySettings = PoliticalShift.Guard.GuardDaySettings.CreateDefault();
            }
        }

        /// <summary>
        /// Post and break room are wired (two of the Nodes): only then he patrols by day and
        /// only then the bat is risky. Unwired he stands at the check-in desk as he always did.
        /// </summary>
        public bool HasDayPatrol => IsNode(m_PostNode) && IsNode(m_BreakNode) && m_PostNode != m_BreakNode;

        /// <summary>He is doing his day patrol right now (the counting night has not started).</summary>
        public bool IsOnDayDuty => IsDayState && HasDayPatrol;

        /// <summary>Where he is on his day patrol. OnBreak at night as well - the day watch is off then.</summary>
        public PoliticalShift.Guard.GuardPhase DayPhase => m_State switch
        {
            State.Day => PoliticalShift.Guard.GuardPhase.AtPost,
            State.DayToBreak or State.DayToPost or State.DayErrand => PoliticalShift.Guard.GuardPhase.Walking,
            _ => PoliticalShift.Guard.GuardPhase.OnBreak,
        };

        /// <summary>
        /// 0 while he is in the break room, 1 while he stands at his post, in between on his
        /// way - how much of a danger he is in the corridor right now (for the day HUD lane).
        /// </summary>
        public float DayDanger => m_State switch
        {
            State.Day => 1f,
            State.DayToBreak => 1f - PathProgress,
            State.DayToPost => PathProgress,
            _ => 0f,
        };

        /// <summary>He is on his way back from the break room to his post (the player's cue to stop).</summary>
        public bool DayComingBack => m_State == State.DayToPost;

        /// <summary>Roughly the real seconds left of his current spell (standing at the post, or his break).</summary>
        public float DayPhaseLeft => Mathf.Max(0f, DaySpellSeconds - m_DayElapsed);

        /// <summary>His breaks come more often than the asset says - the shop's break upgrade is working.</summary>
        public bool DayMoreBreaks => BreakFactor > 1.001f;

        /// <summary>Counts up with every day catch - the HUD reports one when it changes.</summary>
        public int DayCatches { get; private set; }

        /// <summary>What the last day catch added to the suspicion (#3539: the taser costs CountingSettings.SuspicionPerCatch).</summary>
        public int DayCatchSuspicion { get; private set; }

        /// <summary>His view by day, drawn on the floor (#3530).</summary>
        public PoliticalShift.Guard.GuardSight Sight => m_Sight;

        /// <summary>
        /// He watches the corridor right now: on day duty, not on his break, the day running.
        /// Exactly while his view is drawn - and only then a swing can be seen.
        /// </summary>
        private bool IsWatchingByDay
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return IsOnDayDuty && DayPhase != PoliticalShift.Guard.GuardPhase.OnBreak
                       && manager != null && !manager.IsElectionOver && !manager.IsPaused;
            }
        }

        /// <summary>The day indicator only shows while the bat is in hand (GuardDaySettings).</summary>
        public bool DayIndicatorOnlyWithBat => DaySettings.IndicatorOnlyWithBat;

        /// <summary>One of the four states of the day patrol (standing, walking, break).</summary>
        private bool IsDayState => m_State == State.Day || m_State == State.DayToBreak
                                   || m_State == State.DayBreak || m_State == State.DayToPost || m_State == State.DayErrand;

        /// <summary>
        /// How much more often his breaks come right now: 1 without the shop's break upgrade
        /// (UpgradeEffects.GuardBreakFactor). Read while a spell runs, so an upgrade bought
        /// in the middle of the day takes effect at once.
        /// </summary>
        private static float BreakFactor
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null ? manager.GuardBreakFactor : 1f;
            }
        }

        /// <summary>
        /// How long his current spell lasts: the roll it got when it began, measured by the
        /// rule of the settings and the break factor of this moment (GuardDaySettings).
        /// </summary>
        private float DaySpellSeconds => m_State == State.DayBreak
            ? DaySettings.BreakSecondsOf(m_DayRoll)
            : DaySettings.PostSecondsOf(BreakFactor, m_DayRoll, m_FirstPost);

        private void OnEnable()
        {
            // The scene watches for the player's swings, whoever the spawned player is.
            PoliticalShift.Tools.PlayerWeapons.VoterAttacked += OnPlayerAttack;
            if (!m_PostFacingKnown)
            {
                m_PostFacingKnown = true;
                m_PostFacing = transform.rotation;
            }
        }

        private void OnDisable()
        {
            PoliticalShift.Tools.PlayerWeapons.VoterAttacked -= OnPlayerAttack;
        }

        /// <summary>
        /// One frame of the day: post -> break room -> post, on the game's time scale (a day
        /// the player fast-forwards runs the patrol faster), and the stare after a catch.
        /// How long a spell lasts is the rule of GuardDaySettings (DaySpellSeconds) - here
        /// only the roll is taken and the seconds counted.
        /// </summary>
        private void UpdateDayPatrol()
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && (manager.IsElectionOver || manager.IsClockHeld))
            {
                // Over, or the day has not started yet (#3532: the clock waits for the punch in):
                // he stays at his post.
                return;
            }

            // Scaled time, times the clock's own speed: whichever way the day is sped up.
            float dt = Time.deltaTime * (manager != null ? Mathf.Max(1f, manager.Clock.Speed) : 1f);
            UpdateDaySteps((DayPhase == PoliticalShift.Guard.GuardPhase.Walking && m_StareLeft <= 0f) || WalksForNoise);

            // On an errand somebody else moves him (ErrandWalk).
            if (m_State == State.DayErrand)
            {
                return;
            }

            // Caught just now: he stands where he is and stares at the player.
            if (m_StareLeft > 0f)
            {
                m_StareLeft -= dt;
                FaceTowards(m_StareAt);
                return;
            }

            if (!HasDayPatrol)
            {
                return;
            }

            switch (m_State)
            {
                case State.Day:
                    // A noise turns him for a few seconds (#3577); then his looking round turns him back.
                    if (!HeedsNoise())
                    {
                        TurnToPost();
                    }

                    // Off his post to look at a noise: his time there waits until he is back.
                    if (m_Hearing != null && m_Hearing.IsAway)
                    {
                        break;
                    }

                    m_DayElapsed += dt;
                    if (m_DayElapsed >= DaySpellSeconds)
                    {
                        m_FirstPost = false;
                        SetOff(m_BreakNode, State.DayToBreak);
                    }

                    break;

                case State.DayToBreak:
                    // On his way he stops and looks at a noise (#3577), then walks on.
                    if (HeedsNoise())
                    {
                        break;
                    }

                    if (Walk(dt))
                    {
                        m_State = State.DayBreak;
                        BeginDaySpell();
                    }

                    break;

                case State.DayBreak:
                    if (m_BreakLookAt != null)
                    {
                        FaceTowards(m_BreakLookAt.position);
                    }

                    m_DayElapsed += dt;
                    if (m_DayElapsed >= DaySpellSeconds)
                    {
                        SetOff(m_PostNode, State.DayToPost);
                    }

                    break;

                case State.DayToPost:
                    if (HeedsNoise())
                    {
                        break;
                    }

                    if (Walk(dt))
                    {
                        m_State = State.Day;
                        BeginDaySpell();
                    }

                    break;
            }
        }

        /// <summary>
        /// The player hit somebody with a weapon - a hammer blow or a squirt of the water pistol
        /// (PlayerWeapons.VoterAttacked, #3548), whatever it did to the voter (#3658: one wet,
        /// nerfed or on the floor already counts too). If they stand in
        /// his view as it is drawn on the floor (GuardSight, #3530), he goes after them
        /// (#3539, ChaseAttacker) and tasers them when he grabs them (GuardPenalty): an hour
        /// on the floor and a jump in suspicion, not the end of the election. Outside of it
        /// nothing happens: what is not drawn does not count. He may hear it (#3577,
        /// GuardHearing) and turn round - but only what he then sees counts.
        /// </summary>
        private void OnPlayerAttack(PoliticalShift.Voters.VoterNpc victim, PoliticalShift.Voters.HitReaction reaction, Vector3 playerEye,
            PoliticalShift.Tools.PlayerAttack attack)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Player == null
                || !PoliticalShift.Guard.GuardChaseRules.ChasesSeenAttack(IsWatchingByDay, manager.IsArrested,
                    m_Sight.Contains(manager.Player.transform.position)))
            {
                return;
            }

            ChaseAttacker(manager, playerEye, attack);
        }

        /// <summary>
        /// The player hit him himself (#3561, GuardHitTarget): he can't miss that, so he goes
        /// after them wherever he looks and whether he is on his post or on his break - the same
        /// as a swing in his view (#3539). Not by night (the election is over then).
        /// </summary>
        private void OnAttackedHimself(PoliticalShift.Tools.PlayerAttack attack, Vector3 playerEye)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || !PoliticalShift.Guard.GuardHitRules.Arrests(PoliticalShift.Tools.PlayerWeapons.Truce, true,
                    !manager.IsInMainMenu && !manager.IsElectionOver, manager.IsArrested))
            {
                return;
            }

            // Hit himself, he stumbles and is startled before he can grab the one next to him (#3612).
            ChaseAttacker(manager, playerEye, attack, PoliticalShift.Guard.GuardChaseRules.HoldAfterAttack(attack, DaySettings.Chase));
        }

        /// <summary>
        /// He saw an attack (or was attacked himself): he calls out and runs after the player
        /// (#3539, GuardChaser) - the chase is an errand, his patrol waits meanwhile. Only when he
        /// grabs them comes the taser (OnChaseCaught); if they get away he goes back to his post.
        ///
        /// Already after them: nothing more. Where he can't leave what he is doing - on another
        /// errand (the flashmob), at night, without a day patrol - the taser comes at once, as before.
        /// </summary>
        private void ChaseAttacker(GameManager manager, Vector3 playerEye, PoliticalShift.Tools.PlayerAttack weapon, float holdSeconds = 0f)
        {
            if (m_Chaser != null && m_Chaser.IsChasing)
            {
                return;
            }

            // What the player attacked with: he takes it when the taser lands (#3677).
            m_ChaseWeapon = weapon;

            // Cleaning up after an egg (#3567) he drops the mess and goes after the player too (#3612);
            // the distraction sees the chase and lets him go.
            if (m_Chaser != null && IsOnErrand && m_Distraction != null && m_Distraction.IsActive)
            {
                EndErrand();
            }

            if (m_Chaser != null && !IsOnErrand && BeginErrand())
            {
                if (m_Chaser.Begin(OnChaseCaught, OnChaseGaveUp, holdSeconds))
                {
                    return;
                }

                EndErrand();
                return;
            }

            CatchAttacker(manager, playerEye);
        }

        /// <summary>He grabbed the player (#3539): back on his patrol, and the taser - he stares at them first.</summary>
        private void OnChaseCaught()
        {
            EndErrand();
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.Player != null)
            {
                Transform camera = manager.Player.Camera != null ? manager.Player.Camera.transform : manager.Player.transform;
                CatchAttacker(manager, camera.position);
            }
        }

        /// <summary>The player got away (#3539): he goes back to his post and on with his patrol.</summary>
        private void OnChaseGaveUp(PoliticalShift.Guard.ChaseEnd end)
        {
            DayEscapes++;
            EndErrand();
        }

        /// <summary>How often the player got away from him today (#3539).</summary>
        public int DayEscapes { get; private set; }

        /// <summary>His chase of the player (#3539), null before Start.</summary>
        public PoliticalShift.Guard.GuardChaser Chaser => m_Chaser;

        private PoliticalShift.Guard.GuardChaser m_Chaser;

        /// <summary>What the player attacked with when the chase (or the taser on the spot) began (#3677).</summary>
        private PoliticalShift.Tools.PlayerAttack m_ChaseWeapon;

        /// <summary>What he does about a distraction (#3567), null before Start.</summary>
        public PoliticalShift.Guard.GuardDistraction Distraction => m_Distraction;

        private PoliticalShift.Guard.GuardDistraction m_Distraction;

        /// <summary>What he hears of a fight (#3577), null before Start.</summary>
        public PoliticalShift.Guard.GuardHearing Hearing => m_Hearing;

        private PoliticalShift.Guard.GuardHearing m_Hearing;

        /// <summary>
        /// He listens for a fight (#3577): on day duty and watching (at his post or on his way,
        /// not on his break), the day running - not after the player, on an errand, staring at
        /// somebody he caught, or during a truce. At night (BeginNight) he is off day duty.
        /// </summary>
        public bool ListensByDay
        {
            get
            {
                GameManager manager = GameManager.Instance;
                bool busy = IsOnErrand || m_StareLeft > 0f || (m_Chaser != null && m_Chaser.IsBusy);
                return PoliticalShift.Guard.GuardHearingRules.Listens(IsWatchingByDay && manager != null && !manager.IsClockHeld,
                    busy, PoliticalShift.Tools.PlayerWeapons.Truce);
            }
        }

        /// <summary>He walks towards a noise or back from it right now (#3577) - his footsteps sound.</summary>
        private bool WalksForNoise => m_Hearing != null
            && m_Hearing.Listen.Phase is PoliticalShift.Guard.ListenPhase.Approaching or PoliticalShift.Guard.ListenPhase.WalkingBack;

        /// <summary>
        /// A noise has him right now (#3577, GuardHearing): he looks there, walks over slowly,
        /// looks around and walks back to where he left his post or his way - and nothing else
        /// turns or walks him meanwhile. Done, his patrol turns him back itself.
        /// </summary>
        private bool HeedsNoise()
        {
            return m_Hearing != null && m_Hearing.Steer(null, Time.deltaTime);
        }

        /// <summary>The taser for an attack: he stands and stares at the player for a moment.</summary>
        private void CatchAttacker(GameManager manager, Vector3 playerEye)
        {
            if (!PoliticalShift.Guard.GuardPenalty.Taser(manager, m_ChaseWeapon))
            {
                return;
            }

            DayCatches++;
            DayCatchSuspicion = m_Centre != null && m_Centre.Settings != null
                ? m_Centre.Settings.SuspicionPerCatch
                : CountingSettings.DefaultSuspicionPerCatch;
            m_StareAt = playerEye;
            m_StareLeft = DaySettings.Watch.StareSeconds;
        }

        /// <summary>His view by day: the GuardSight next to him, or one made here with the day settings' view.</summary>
        private void SetUpSight()
        {
            if (!TryGetComponent(out m_Sight))
            {
                m_Sight = gameObject.AddComponent<PoliticalShift.Guard.GuardSight>();
            }

            if (DaySettings.Sight != null)
            {
                m_Sight.Settings = DaySettings.Sight;
            }
        }

        /// <summary>His footsteps while he walks the day patrol - a hook for the audio pass.</summary>
        private void UpdateDaySteps(bool walking)
        {
            if (m_DaySteps == null || m_DaySteps.clip == null || m_DaySteps.isPlaying == walking)
            {
                return;
            }

            if (walking)
            {
                // Its own volume times the SFX slider where it skips the mixer (WebGL, #3616).
                if (m_DayStepsVolume < 0f)
                {
                    m_DayStepsVolume = m_DaySteps.volume;
                }

                m_DaySteps.volume = m_DayStepsVolume * Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);
                m_DaySteps.Play();
            }
            else
            {
                m_DaySteps.Stop();
            }
        }

        /// <summary>
        /// At his post he faces the hall the way the scene set him up and slowly looks left
        /// and right from there (#3530) - the same sweep as a guard on a fixed post
        /// (GuardPostRules). His view on the floor turns with him.
        /// </summary>
        private void TurnToPost()
        {
            m_LookSeconds += Time.deltaTime;
            PoliticalShift.Guard.GuardDaySettings settings = DaySettings;
            float yaw = PoliticalShift.Guard.GuardPostRules.LookYaw(
                m_PostFacing.eulerAngles.y, settings.SweepHalfAngle, settings.SweepSeconds, m_LookSeconds);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, yaw, 0f), Time.deltaTime * 6f);
        }

        /// <summary>
        /// A new spell begins: it is rolled once out of its range here, how long that roll
        /// lasts is read while it runs (DaySpellSeconds).
        /// </summary>
        private void BeginDaySpell()
        {
            m_DayRoll = Random.value;
            m_DayElapsed = 0f;
            m_LookSeconds = 0f;   // back at his post he starts looking around from straight ahead
        }

        private bool IsNode(int index)
        {
            return index >= 0 && index < m_Nodes.Length && m_Nodes[index] != null;
        }

        private void Start()
        {
            // The day starts at his post; the first stretch there is the longest of the day.
            m_FirstPost = true;
            BeginDaySpell();

            // He walks like a guard (#3556).
            PoliticalShift.Guard.GuardWalk.Apply(this);

            // The player's weapons hit him too (#3561).
            PoliticalShift.Guard.GuardHitTarget.Apply(this, OnAttackedHimself);

            // He chases an attacker before the taser comes (#3539).
            m_Chaser = PoliticalShift.Guard.GuardChaser.Apply(this, DaySettings.Chase);

            // He turns to a fight he hears (#3577) and walks over slowly to look, then back.
            m_Hearing = PoliticalShift.Guard.GuardHearing.Apply(this, DaySettings.Hearing, () => ListensByDay);
            m_Hearing.WalksToNoise = true;
            m_Hearing.WalkSpeed = DaySettings.WalkSpeed;

            // He goes to deal with a distraction - the egg in the microwave (#3567).
            m_Distraction = PoliticalShift.Guard.GuardDistraction.Apply(this);

            // While he cleans up after it he curses now and then (#3614).
            PoliticalShift.Guard.SupervisorCurses.Apply(this);
            m_OwnColliders = GetComponentsInChildren<Collider>(); // his own body never blocks his view
        }

        #endregion
    }
}
