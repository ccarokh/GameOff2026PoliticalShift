using System.Collections.Generic;
using PoliticalShift.Characters;
using TimeSystem;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The shifts of a figure working outside (#3566): a campaigner, the reporter, the camera
     * operator, the poster paster. When its shift ends (WorkShiftRules) the person goes, the
     * next one - another seed, another look (Bystander.Rebuild) - comes after the handover;
     * over the lunch break and in the evening (the polling station has closed) nobody is there.
     *
     * Nobody pops up or vanishes in the player's view (WorkShiftRules.OutOfSight): one that
     * Walks leaves along its sidewalk (Sidewalk A..B) to the end out of sight and the next one
     * comes along it from an end out of sight; the paster on the ladder is swapped only while
     * the ladder is out of sight, and the poster is a few strips further each shift (PosterPaster).
     *
     * Without a game (no GameManager) it does nothing: the figure works all the time.
     */
    [RequireComponent(typeof(Bystander))]
    public class WorkShift : MonoBehaviour
    {
        public enum State { Working, Leaving, Away, Arriving }

        [Tooltip("Game hours one person works before the next one takes over.")]
        [SerializeField, Min(0.5f)]
        private float m_ShiftHours = 2.5f;

        [Tooltip("Game hours at the end of a shift when nobody is there (the handover).")]
        [SerializeField, Min(0f)]
        private float m_GapHours = 0.3f;

        [Tooltip("Game hours the shifts are shifted by, so not all roles change at once (the reporter and the camera operator: the same).")]
        [SerializeField, Min(0f)]
        private float m_OffsetHours;

        [Tooltip("The lunch break: hours of the day (x to y) when nobody works here. y <= x = none.")]
        [SerializeField]
        private Vector2 m_LunchBreak = new(12f, 12.75f);

        [Tooltip("Comes and goes along the sidewalk (A..B). Off: is swapped in place while out of sight (the paster on the ladder).")]
        [SerializeField]
        private bool m_Walks = true;

        [Tooltip("One end of the sidewalk it comes and goes along (world), far out of sight.")]
        [SerializeField]
        private Vector3 m_SidewalkA;

        [Tooltip("The other end of the sidewalk (world).")]
        [SerializeField]
        private Vector3 m_SidewalkB;

        [Tooltip("Walking speed (m/s).")]
        [SerializeField, Min(0.3f)]
        private float m_WalkSpeed = 1.3f;

        [Tooltip("Game hours one has to be able to work at least, after the way in, or nobody sets off (no coming for a few minutes before closing, #3578).")]
        [SerializeField, Min(0f)]
        private float m_MinWorkHours = 0.75f;

        [Tooltip("The paster: strips of the poster pasted in each shift (PosterPaster).")]
        [SerializeField, Min(1)]
        private int m_StripsPerShift = 2;

        private const float CheckSeconds = 0.5f;

        /// <summary>How far past the end of the sidewalk one walks on if the end is still in view (m).</summary>
        private const float WalkOnMax = 40f;

        private readonly List<Vector3> m_Path = new();
        private Bystander m_Bystander;
        private PosterPaster m_Paster;
        private CharacterAppearance m_Appearance;
        private int m_BaseSeed;
        private Vector3 m_Spot;
        private Quaternion m_Facing;
        private State m_State = State.Working;
        private int m_Shift = -1;
        private int m_ShiftsWorked;
        private int m_LastShiftWorked = -1;
        private float m_NextCheck;
        private float m_WalkedOn;
        private Vector3 m_CameFrom;
        private bool m_Started;

        public State Current => m_State;

        /// <summary>The shift of the person there (or the one who left last).</summary>
        public int Shift => m_Shift;

        /// <summary>Somebody is there: working, coming or going.</summary>
        public bool IsPresent => m_State != State.Away;

        public bool Walks => m_Walks;

        public Vector3 SidewalkA => m_SidewalkA;

        public Vector3 SidewalkB => m_SidewalkB;

        /// <summary>Where it works (where the scene placed it).</summary>
        public Vector3 Spot => m_Spot;

        private void Awake()
        {
            m_Bystander = GetComponent<Bystander>();
            TryGetComponent(out m_Paster);
            TryGetComponent(out m_Appearance);
            m_BaseSeed = m_Appearance != null ? m_Appearance.Seed : 0;
            m_Spot = transform.position;
            m_Facing = transform.rotation;
        }

        private void Update()
        {
            // One getting up from a bench (or sitting down on it) first does that (#3611).
            if ((m_State == State.Leaving || m_State == State.Arriving) && !m_Bystander.IsMovingItself)
            {
                Walk(Time.deltaTime);
            }

            if (Time.time < m_NextCheck)
                return;

            m_NextCheck = Time.time + CheckSeconds;
            if (!TryReadClock(out float sinceOpen, out float timeOfDay, out bool evening, out float untilClose, out float realSecondsPerHour))
                return;

            bool wanted = WorkShiftRules.OnDuty(sinceOpen, timeOfDay, m_ShiftHours, m_GapHours, m_OffsetHours, m_LunchBreak, evening);
            float hoursLeft = WorkShiftRules.HoursLeftOnDuty(sinceOpen, timeOfDay, m_ShiftHours, m_GapHours, m_OffsetHours, m_LunchBreak, untilClose);
            int shift = WorkShiftRules.ShiftIndex(sinceOpen, m_ShiftHours, m_OffsetHours);

            // The first look: whoever works right now, before anybody sees the figure.
            if (!m_Started)
            {
                m_Started = true;
                if (wanted)
                {
                    TakeOver(shift);
                }
                else
                {
                    m_Shift = shift;
                    SetVisible(false);
                    m_State = State.Away;

                    // Nobody on the ladder yet: the board as far as the day got it - not the whole
                    // poster as placed, which the first shift would then cut back (#3566).
                    ShowPoster();
                }

                return;
            }

            switch (m_State)
            {
                case State.Working:
                    if (!wanted || shift != m_Shift)
                        GoOff(wanted, shift);
                    break;

                case State.Away:
                    if (wanted && WorkShiftRules.WorthComing(hoursLeft, WalkInHours(shift, realSecondsPerHour), m_MinWorkHours))
                        ComeOn(shift);
                    break;

                case State.Arriving:
                    // The shift ended before he got there (#3578): back the way he came.
                    if (WorkShiftRules.TurnsBack(wanted, shift, m_Shift))
                        TurnBack();
                    break;

                case State.Leaving:
                    if (m_Path.Count == 0 && OutOfSight(transform.position))
                        Vanish();
                    break;
            }
        }

        /// <summary>The shift ended (or the break began): the person goes - walks off, or vanishes out of sight.</summary>
        private void GoOff(bool replaced, int shift)
        {
            if (m_Walks)
            {
                m_Bystander.SetWorking(false);
                Vector3 end = m_Shift % 2 == 0 ? m_SidewalkA : m_SidewalkB;
                m_Path.Clear();
                m_Path.Add(Foot());
                m_Path.Add(new Vector3(end.x, m_Spot.y, end.z));
                m_WalkedOn = 0f;
                m_State = State.Leaving;
                return;
            }

            if (!OutOfSight(m_Spot))
                return;

            if (replaced)
            {
                TakeOver(shift);
            }
            else
            {
                Vanish();
            }
        }

        /// <summary>Somebody is wanted again: walks in from an end out of sight, or appears on the ladder out of sight.</summary>
        private void ComeOn(int shift)
        {
            if (!m_Walks)
            {
                if (OutOfSight(m_Spot))
                    TakeOver(shift);
                return;
            }

            Vector3 a = new(m_SidewalkA.x, m_Spot.y, m_SidewalkA.z), b = new(m_SidewalkB.x, m_Spot.y, m_SidewalkB.z);
            bool fromA = shift % 2 == 1;
            Vector3 from = fromA ? a : b;
            if (!OutOfSight(from))
            {
                from = fromA ? b : a;
                if (!OutOfSight(from))
                    return;
            }

            transform.SetPositionAndRotation(from, Quaternion.LookRotation(Flat(Foot() - from), Vector3.up));
            m_CameFrom = from;
            TakeOver(shift);
            m_Bystander.SetWorking(false);
            m_Path.Clear();
            m_Path.Add(Foot());
            m_Path.Add(m_Spot);
            m_State = State.Arriving;
        }

        /// <summary>
        /// Game hours the way in of <paramref name="shift"/> takes: from its end of the sidewalk to the
        /// spot at the walking speed (0 for one who is swapped in place).
        /// </summary>
        private float WalkInHours(int shift, float realSecondsPerHour)
        {
            if (!m_Walks)
                return 0f;

            Vector3 end = shift % 2 == 1 ? m_SidewalkA : m_SidewalkB;
            Vector3 foot = Foot();
            float metres = Vector3.Distance(Flat(end), Flat(foot)) + Vector3.Distance(Flat(foot), Flat(m_Spot));
            return metres / m_WalkSpeed / Mathf.Max(0.01f, realSecondsPerHour);
        }

        /// <summary>On the way in, but no longer wanted (#3578): turns round and leaves the way he came.</summary>
        private void TurnBack()
        {
            Vector3 foot = Foot();

            // Still on the sidewalk (the foot of the spot ahead): straight back; else first back to it.
            bool onSidewalk = m_Path.Count > 1;
            m_Path.Clear();
            if (!onSidewalk)
                m_Path.Add(foot);
            m_Path.Add(m_CameFrom);
            m_WalkedOn = 0f;
            m_Bystander.SetWorking(false);
            m_State = State.Leaving;
        }

        /// <summary>The person of <paramref name="shift"/> is there (in place, or at the start of the way in).</summary>
        private void TakeOver(int shift)
        {
            // Another person: another look. The first one of the day is the figure as placed.
            int seed = WorkShiftRules.SeedFor(m_BaseSeed, shift);
            if (m_Appearance != null && m_Appearance.Seed != seed)
                m_Bystander.Rebuild(seed);

            m_Shift = shift;
            if (shift != m_LastShiftWorked)
            {
                m_LastShiftWorked = shift;
                m_ShiftsWorked++;
            }

            SetVisible(true);
            if (!m_Walks)
            {
                transform.SetPositionAndRotation(m_Spot, m_Facing);
                m_Bystander.SetWorking(true);
            }

            m_State = State.Working;
            ShowPoster();
        }

        /// <summary>Gone, out of sight.</summary>
        private void Vanish()
        {
            SetVisible(false);
            m_Path.Clear();
            transform.SetPositionAndRotation(m_Spot, m_Facing);
            m_State = State.Away;
            ShowPoster();
        }

        private void Walk(float dt)
        {
            if (m_Path.Count == 0)
            {
                // At the end of the sidewalk and still in view: on a little further.
                if (m_State == State.Leaving && m_WalkedOn < WalkOnMax)
                {
                    Vector3 step = transform.forward * (m_WalkSpeed * dt);
                    transform.position += Flat(step);
                    m_WalkedOn += step.magnitude;
                }

                return;
            }

            Vector3 target = m_Path[0];
            Vector3 to = Flat(target - transform.position);
            float stepLength = m_WalkSpeed * dt;
            if (to.magnitude <= stepLength)
            {
                transform.position = new Vector3(target.x, transform.position.y, target.z);
                m_Path.RemoveAt(0);
                if (m_Path.Count == 0 && m_State == State.Arriving)
                {
                    transform.SetPositionAndRotation(m_Spot, m_Facing);
                    m_Bystander.SetWorking(true);
                    m_State = State.Working;
                }

                return;
            }

            transform.position += to.normalized * stepLength;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to, Vector3.up), dt * 8f);
        }

        /// <summary>The paster: the poster as far as the shifts so far got it (PosterPaster).</summary>
        private void ShowPoster()
        {
            if (m_Paster == null)
                return;

            m_Paster.SetPresent(m_State != State.Away);
            int strips = WorkShiftRules.PosterStrips(m_ShiftsWorked, m_Paster.PosterStrips, m_StripsPerShift);
            m_Paster.SetPastedStrips(WorkShiftRules.PosterForward(m_Paster.PastedStrips, strips));
        }

        private void SetVisible(bool visible)
        {
            Transform visual = transform.Find("Visual");
            if (visual != null && visual.gameObject.activeSelf != visible)
                visual.gameObject.SetActive(visible);
            m_Bystander.SetWorking(visible && m_State == State.Working);
            if (m_Paster != null)
                m_Paster.SetPresent(visible);
        }

        /// <summary>The point of the sidewalk A..B nearest to the spot.</summary>
        private Vector3 Foot()
        {
            Vector3 a = new(m_SidewalkA.x, m_Spot.y, m_SidewalkA.z), b = new(m_SidewalkB.x, m_Spot.y, m_SidewalkB.z);
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(m_Spot - a, ab) / ab.sqrMagnitude) : 0f;
            return a + ab * t;
        }

        private bool OutOfSight(Vector3 feet)
        {
            GameManager manager = GameManager.Instance;
            Camera viewer = manager != null && manager.Player != null && manager.Player.Camera != null
                ? manager.Player.Camera.GetComponent<Camera>()
                : null;
            if (viewer == null)
                return WorkShiftRules.OutOfSight(false, false, false, 0f);

            Vector3 eye = viewer.transform.position;
            var body = new Bounds(feet + Vector3.up * 1.1f, new Vector3(1.2f, 2.4f, 1.2f));
            bool inView = GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(viewer), body);
            bool occluded = Physics.Linecast(eye, body.center, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                            && !hit.collider.transform.IsChildOf(transform)
                            && !hit.collider.transform.IsChildOf(manager.Player.transform);
            return WorkShiftRules.OutOfSight(true, inView, occluded, Vector3.Distance(eye, body.center));
        }

        private static bool TryReadClock(out float sinceOpen, out float timeOfDay, out bool evening, out float untilClose, out float realSecondsPerHour)
        {
            sinceOpen = timeOfDay = untilClose = 0f;
            realSecondsPerHour = 30f;
            evening = false;
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Clock == null || manager.Schedule == null)
                return false;

            ScheduledWindow voting = manager.Schedule.Voting;
            sinceOpen = (manager.Clock.ElapsedMinutes - voting.StartMinute) / 60f;
            timeOfDay = manager.Clock.TimeOfDayHours;
            evening = PoliticalShift.Parking.ParkingRules.IsEvening(voting.IsOpen, voting.IsUpcoming);
            untilClose = (voting.EndMinute - manager.Clock.ElapsedMinutes) / 60f;
            realSecondsPerHour = manager.Clock.Config.RealSecondsPerGameHour / Mathf.Max(0.01f, manager.Clock.Speed);
            return true;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
