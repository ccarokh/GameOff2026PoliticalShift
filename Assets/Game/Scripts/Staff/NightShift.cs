using System;
using System.Collections.Generic;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.Guard;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Staff
{
    /// <summary>Who of the voting room's day staff does what at closing time (#3568), as pure functions.</summary>
    public static class NightShiftRules
    {
        /// <summary>The polling station has closed for the day (not before it opens): the night shift begins.</summary>
        public static bool HasClosed(bool pollingOpen, bool pollingUpcoming)
        {
            return !pollingOpen && !pollingUpcoming;
        }

        /// <summary>
        /// The helpers go home once no voter is left in the room - or after
        /// <paramref name="maxWait"/> seconds at the latest, whatever a voter is up to.
        /// </summary>
        public static bool HelpersGo(int votersInRoom, float secondsSinceClosing, float maxWait)
        {
            return votersInRoom == 0 || secondsSinceClosing >= maxWait;
        }

        /// <summary>The guard leaves the room last: once neither voters nor helpers are in it.</summary>
        public static bool GuardLeaves(int votersInRoom, int helpersInRoom)
        {
            return votersInRoom == 0 && helpersInRoom == 0;
        }

        /// <summary>The point of the round after <paramref name="current"/> of <paramref name="count"/> (it loops).</summary>
        public static int NextPoint(int current, int count)
        {
            return count <= 0 ? -1 : (current + 1) % count;
        }

        /// <summary>
        /// Somebody at <paramref name="other"/> is on the stretch from <paramref name="from"/> to
        /// <paramref name="to"/> (closer than <paramref name="clearance"/>, on the ground): the
        /// guard waits instead of walking into him (the supervisor in the counting night).
        /// </summary>
        public static bool Blocked(Vector3 from, Vector3 to, Vector3 other, float clearance)
        {
            var a = new Vector2(from.x, from.z);
            var b = new Vector2(to.x, to.z);
            var p = new Vector2(other.x, other.z);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t) < clearance;
        }
    }

    /**
     * The night of the voting room's day staff (#3568). When the polling station closes:
     *
     * - The post guard (GuardPost) clears the room: he leaves his post and walks into the
     *   room, looks round while the voters go (ClosingTime sends them out, without a vote),
     *   waits at the door until the helpers are out too, and leaves last.
     * - The two helpers go home once no voter is left in the room (at the latest after
     *   HelperWait seconds): out along the voters' way and the sidewalk to one of its far ends
     *   (VoterSpawner street ends, #3563), where they are switched off out of sight.
     * - The guard does not go home: through the night he walks a round in the corridor
     *   (Patrol), stops at each point and looks round, his view on the floor as by day - a
     *   drawn weapon in it makes him angry, a weapon hit in it or on himself is an arrest
     *   (GuardPost, unchanged). His round keeps clear of the supervisor's ways (the west
     *   end of the corridor, the counting room door), and should the supervisor still be on
     *   the next stretch he waits until it is clear.
     *
     * The next day is a new level: everybody stands at his place again. The supervisor
     * (Helper_CheckIn) and the counting helpers are not touched; nothing of the counting
     * night needs the day staff.
     *
     * The helpers get the voters' avatar when the level starts (they stand and breathe by
     * day, and walk at night). Lives on a marker object of the scene.
     */
    public class NightShift : MonoBehaviour
    {
        private enum GuardPhase { Post, Clearing, Looking, ToDoor, AtDoor, Leaving, Round }

        private class Helper
        {
            public Transform Body;
            public StaffWalker Walker;
            public bool Leaving;
            public bool Gone;
        }

        #region Serialized Fields

        [Tooltip("The guard on the post in the voting room.")]
        [SerializeField]
        private GuardPost m_Guard;

        [Tooltip("The helpers at the desk of the voting room.")]
        [SerializeField]
        private Transform[] m_Helpers = Array.Empty<Transform>();

        [Tooltip("The door of the voting room (DoorSchedule asks about the staff through it).")]
        [SerializeField]
        private Transform m_RoomDoor;

        [Tooltip("The voting room, as a box on the ground (world): who is in it.")]
        [SerializeField]
        private Bounds m_Room = new(new Vector3(20f, 1.5f, 23.5f), new Vector3(12f, 3f, 10.6f));

        [Tooltip("The guard's way through the room while it empties (children, in order).")]
        [SerializeField]
        private Transform m_Clearing;

        [Tooltip("Inside the door, where he waits until he is the last one.")]
        [SerializeField]
        private Transform m_DoorInside;

        [Tooltip("His way out of the room into the corridor (children, in order).")]
        [SerializeField]
        private Transform m_WayOut;

        [Tooltip("His round in the corridor at night (children, in order; it loops).")]
        [SerializeField]
        private Transform m_Patrol;

        [Tooltip("The helpers' first steps from the desk to the voters' way out (children, in order).")]
        [SerializeField]
        private Transform m_HelperExit;

        [SerializeField]
        private VoterRoute m_Route;

        [Tooltip("Where the far ends of the sidewalk are (its street ends).")]
        [SerializeField]
        private VoterSpawner m_Spawner;

        [Tooltip("Who walks the counting night; the guard keeps out of his way.")]
        [SerializeField]
        private ElectionSupervisor m_Supervisor;

        [Header("Settings")]
        [SerializeField, Min(0.3f)]
        private float m_GuardSpeed = 1.1f;

        [SerializeField, Min(0.3f)]
        private float m_HelperSpeed = 1.25f;

        [Tooltip("The helpers go at the latest this long after the closing (s), even with voters still in the room.")]
        [SerializeField, Min(0f)]
        private float m_HelperWait = 15f;

        [Tooltip("Seconds between the two helpers setting off.")]
        [SerializeField, Min(0f)]
        private float m_HelperStagger = 1.5f;

        [Tooltip("Seconds he stops at each point of the round, looking round (random between x and y).")]
        [SerializeField]
        private Vector2 m_RoundPause = new(3f, 7f);

        [Tooltip("How far (degrees) he looks to either side while he stops, and how long one look round takes (s).")]
        [SerializeField, Range(0f, 180f)]
        private float m_LookHalfAngle = 55f;

        [SerializeField, Min(0.5f)]
        private float m_LookSeconds = 7f;

        [Tooltip("He waits while the supervisor is this close (m) to his next stretch.")]
        [SerializeField, Min(0f)]
        private float m_SupervisorClearance = 2.5f;

        #endregion

        private static NightShift s_Instance;

        private readonly List<Helper> m_HelperStates = new();
        private StaffWalker m_GuardWalker;
        private GuardPhase m_Phase = GuardPhase.Post;
        private float m_ClosedAt = -1f;
        private float m_HelpersMayGoAt = -1f;
        private float m_LookFrom;
        private float m_LookBase;
        private float m_PauseUntil;
        private int m_RoundIndex;

        /// <summary>The night has begun (the polling station closed).</summary>
        public bool HasBegun => m_ClosedAt >= 0f;

        public string GuardPhaseName => m_Phase.ToString();

        public bool GuardOnRound => m_Phase == GuardPhase.Round;

        public int HelpersGone => m_HelperStates.FindAll(h => h.Gone).Count;

        public Transform Patrol => m_Patrol;

        public ElectionSupervisor Supervisor => m_Supervisor;

        /// <summary>
        /// Somebody of the day staff still has to get out of the room behind
        /// <paramref name="door"/> (DoorSchedule keeps it open until then).
        /// </summary>
        public static bool StaffStillInside(Transform door)
        {
            NightShift shift = s_Instance;
            if (shift == null || door == null || shift.m_RoomDoor != door || !shift.HasBegun)
            {
                return false;
            }

            if (shift.m_Phase < GuardPhase.Round && shift.m_Guard != null && shift.Inside(shift.m_Guard.transform.position))
            {
                return true;
            }

            foreach (Helper helper in shift.m_HelperStates)
            {
                if (!helper.Gone && helper.Body != null && shift.Inside(helper.Body.position))
                {
                    return true;
                }
            }

            return false;
        }

        #region Unity Event Functions

        private void Awake()
        {
            s_Instance = this;
        }

        private void Start()
        {
            foreach (Transform body in m_Helpers)
            {
                if (body == null)
                {
                    continue;
                }

                // An avatar, so they can walk home (they only stood before).
                if (body.TryGetComponent(out CharacterAppearance appearance))
                {
                    Transform visual = body.Find("Visual");
                    if (visual != null && !visual.TryGetComponent(out Animator _))
                    {
                        appearance.BuildAvatar();
                    }
                }

                StaffWalker walker = body.GetComponent<StaffWalker>() ?? body.gameObject.AddComponent<StaffWalker>();
                m_HelperStates.Add(new Helper { Body = body, Walker = walker });
            }

            if (m_Guard != null)
            {
                m_GuardWalker = m_Guard.GetComponent<StaffWalker>() ?? m_Guard.gameObject.AddComponent<StaffWalker>();
            }
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        private void Update()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            if (!HasBegun)
            {
                TimeSystem.ScheduledWindow voting = manager.Schedule.Voting;
                if (!NightShiftRules.HasClosed(voting.IsOpen, voting.IsUpcoming))
                {
                    return;
                }

                BeginNight();
            }

            int voters = VotersInRoom();
            if (m_HelpersMayGoAt < 0f && NightShiftRules.HelpersGo(voters, Time.time - m_ClosedAt, m_HelperWait))
            {
                m_HelpersMayGoAt = Time.time;
            }

            if (m_HelpersMayGoAt >= 0f)
            {
                SendHelpersHome(Time.time - m_HelpersMayGoAt);
            }

            UpdateGuard(voters);
        }

        #endregion

        #region Night

        private void BeginNight()
        {
            m_ClosedAt = Time.time;
            if (m_Guard == null || m_GuardWalker == null)
            {
                m_Phase = GuardPhase.Round;
                return;
            }

            // Off his post: into the room while it empties.
            m_Guard.OnRound = true;
            m_Phase = GuardPhase.Clearing;
            m_GuardWalker.Walk(PointsOf(m_Clearing), m_GuardSpeed, () => StartLooking(GuardPhase.Looking, m_Guard.transform.eulerAngles.y, 0f));
        }

        /// <summary>The helpers set off one after the other, <paramref name="since"/> seconds after they may go.</summary>
        private void SendHelpersHome(float since)
        {
            for (int i = 0; i < m_HelperStates.Count; i++)
            {
                Helper helper = m_HelperStates[i];
                if (helper.Leaving || since < i * m_HelperStagger)
                {
                    continue;
                }

                helper.Leaving = true;
                Transform home = HomeFor(i);
                var way = new List<Vector3>(PointsOf(m_HelperExit));
                if (m_Route != null)
                {
                    IReadOnlyList<Vector3> exit = m_Route.ExitWalkway;
                    int start = way.Count > 0 ? VoterRoute.StartIndex(way[way.Count - 1], exit) : 0;
                    for (int p = start; p < exit.Count; p++)
                    {
                        way.Add(exit[p]);
                    }
                }

                if (home != null)
                {
                    way.AddRange(VoterSpawner.WayTo(home));
                    way.Add(home.position);
                }

                Helper captured = helper;
                helper.Walker.Walk(way, m_HelperSpeed, () =>
                {
                    // At the far end of the sidewalk, out of sight: gone for the night.
                    captured.Gone = true;
                    captured.Body.gameObject.SetActive(false);
                });
            }
        }

        private void UpdateGuard(int voters)
        {
            switch (m_Phase)
            {
                case GuardPhase.Looking:
                    LookRound();
                    if (voters == 0 || Time.time - m_ClosedAt > m_HelperWait + 10f)
                    {
                        m_Phase = GuardPhase.ToDoor;
                        m_GuardWalker.Walk(new[] { m_DoorInside.position }, m_GuardSpeed, () => StartLooking(GuardPhase.AtDoor, m_Guard.transform.eulerAngles.y, 0f));
                    }

                    break;

                case GuardPhase.AtDoor:
                    LookRound();
                    if (NightShiftRules.GuardLeaves(VotersInRoom(), HelpersInRoom()))
                    {
                        m_Phase = GuardPhase.Leaving;
                        m_GuardWalker.Walk(PointsOf(m_WayOut), m_GuardSpeed, StartRound);
                    }

                    break;

                case GuardPhase.Round:
                    if (m_GuardWalker.IsWalking)
                    {
                        break;
                    }

                    LookRound();
                    if (Time.time < m_PauseUntil)
                    {
                        break;
                    }

                    List<Vector3> round = PointsOf(m_Patrol);
                    int next = NightShiftRules.NextPoint(m_RoundIndex, round.Count);
                    if (next < 0)
                    {
                        break;
                    }

                    // The supervisor on the way: wait and look round a little longer.
                    if (m_Supervisor != null && NightShiftRules.Blocked(m_Guard.transform.position, round[next], m_Supervisor.transform.position, m_SupervisorClearance))
                    {
                        m_PauseUntil = Time.time + 1f;
                        break;
                    }

                    m_RoundIndex = next;
                    m_GuardWalker.Walk(new[] { round[next] }, m_GuardSpeed, () => StartLooking(GuardPhase.Round, m_Guard.transform.eulerAngles.y,
                        Mathf.Lerp(m_RoundPause.x, m_RoundPause.y, UnityEngine.Random.value)));
                    break;
            }
        }

        private void StartRound()
        {
            // Into the round at its nearest point.
            List<Vector3> round = PointsOf(m_Patrol);
            int nearest = 0;
            for (int i = 1; i < round.Count; i++)
            {
                if (VoterRoute.Flat(round[i], m_Guard.transform.position) < VoterRoute.Flat(round[nearest], m_Guard.transform.position))
                {
                    nearest = i;
                }
            }

            m_Phase = GuardPhase.Round;
            m_RoundIndex = nearest;
            if (round.Count == 0)
            {
                return;
            }

            m_GuardWalker.Walk(new[] { round[nearest] }, m_GuardSpeed, () => StartLooking(GuardPhase.Round, m_Guard.transform.eulerAngles.y,
                Mathf.Lerp(m_RoundPause.x, m_RoundPause.y, UnityEngine.Random.value)));
        }

        private void StartLooking(GuardPhase phase, float baseYaw, float pause)
        {
            m_Phase = phase;
            m_LookFrom = Time.time;
            m_LookBase = baseYaw;
            m_PauseUntil = Time.time + pause;
        }

        /// <summary>Standing: he looks round from the way he faces (like on his post).</summary>
        private void LookRound()
        {
            if (m_Guard == null)
            {
                return;
            }

            float yaw = GuardPostRules.LookYaw(m_LookBase, m_LookHalfAngle, m_LookSeconds, Time.time - m_LookFrom);
            m_Guard.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        #endregion

        #region Helpers

        private Transform HomeFor(int index)
        {
            if (m_Spawner == null || !m_Spawner.UsesStreet)
            {
                return null;
            }

            IReadOnlyList<Transform> ends = m_Spawner.StreetEnds;
            return ends[index % ends.Count];
        }

        /// <summary>In the voting room (its box, at any height).</summary>
        public bool Inside(Vector3 position)
        {
            position.y = m_Room.center.y;
            return m_Room.Contains(position);
        }

        private int VotersInRoom()
        {
            int count = 0;
            foreach (VoterNpc voter in VoterNpc.Active)
            {
                if (voter != null && Inside(voter.transform.position))
                {
                    count++;
                }
            }

            return count;
        }

        private int HelpersInRoom()
        {
            int count = 0;
            foreach (Helper helper in m_HelperStates)
            {
                if (!helper.Gone && helper.Body != null && Inside(helper.Body.position))
                {
                    count++;
                }
            }

            return count;
        }

        private static List<Vector3> PointsOf(Transform parent)
        {
            var points = new List<Vector3>();
            if (parent == null)
            {
                return points;
            }

            foreach (Transform child in parent)
            {
                if (child.gameObject.activeSelf)
                {
                    points.Add(child.position);
                }
            }

            return points;
        }

        #endregion
    }
}
