using System;
using System.Collections.Generic;
using TimeSystem;
using UnityEngine;

namespace PoliticalShift.Parking
{
    /// <summary>A car of the parking lot: its object, and the bay it stands in all day (-1: a visitor that comes and goes).</summary>
    [Serializable]
    public struct ParkingCar
    {
        public Transform Body;

        [Tooltip("The bay it stands in from the morning until the evening; -1 = a visitor that comes and goes.")]
        public int HomeBay;
    }

    /**
     * The parking lot in front of the school (#3562): now and then a car comes in from the
     * road, swings into a free bay, stands a while, backs out and drives off again. A few
     * cars stand there all day. In the evening - when the polling station has closed - nobody
     * comes any more and every car leaves, one after the other, until the lot is empty; at
     * night it stays empty, and the next day (a new level) starts over.
     *
     * Cheap on purpose (WebGL): no physics, only a handful of plain objects moved along
     * polylines (ParkingRules), one car at a time on the lot itself, so two never meet. A car
     * that is away is switched off. Headlights and taillights are on while a car drives in
     * the evening or at night (the off and on materials of the street's traffic cars).
     *
     * The bays are transforms in the middle of each bay facing into it; the lanes run along
     * the aisle (a point on each, facing the way cars come in). Each bay is driven to from the
     * lane that leaves a clear swing past the cars beside it and the lamp masts
     * (ParkingRules.ChooseLane); a bay with none is not given to visitors. The
     * way from the road to the lot and back are paths whose children are their points: the
     * last point of the way in and the first of the way out are the lot's gate.
     */
    public class ParkingLot : MonoBehaviour
    {
        private enum Phase { Away, Arriving, Parked, Leaving }

        private struct Leg
        {
            public List<Vector3> Points;
            public float Length;
            public float Start, Max, End;
            public bool Reverse;
            public bool OnLot;
            public float PauseBefore;
        }

        private class Runner
        {
            public Transform Body;
            public int HomeBay;
            public Phase Phase;
            public int Bay = -1;
            public float Until;
            public readonly List<Leg> Legs = new();
            public int Leg;
            public float Done;
            public float Wait;
            public Renderer Head, Tail;
            public bool Lit;
            public bool Moving => Phase == Phase.Arriving || Phase == Phase.Leaving;
            public bool LeavingOnLot => Phase == Phase.Leaving && Leg < Legs.Count && Legs[Leg].OnLot;
        }

        #region Serialized Fields

        [Tooltip("The bays: each in the middle of its bay, facing into it (the way a car parks nose first).")]
        [SerializeField]
        private Transform[] m_Bays = Array.Empty<Transform>();

        [Tooltip("The lanes along the aisle: a point on each, facing the way cars come in. A bay uses the nearest.")]
        [SerializeField]
        private Transform[] m_Lanes = Array.Empty<Transform>();

        [Tooltip("The way in: its children from far up the road to the lot's gate.")]
        [SerializeField]
        private Transform m_ArrivePath;

        [Tooltip("The way out: its children from the lot's gate to far up the road.")]
        [SerializeField]
        private Transform m_LeavePath;

        [SerializeField]
        private ParkingCar[] m_Cars = Array.Empty<ParkingCar>();

        [Tooltip("What stands on the aisle and must never be touched (lamp masts): each a square of Obstacle Half Size round it.")]
        [SerializeField]
        private Transform[] m_Obstacles = Array.Empty<Transform>();

        [SerializeField, Min(0.05f)]
        private float m_ObstacleHalfSize = 0.3f;

        [Tooltip("Half the width and half the length of a car (m), for the clear swing into and out of a bay.")]
        [SerializeField]
        private Vector2 m_CarHalfSize = new(1.01f, 2.18f);

        [Header("Settings")]
        [Tooltip("Seconds between two cars coming (random between x and y).")]
        [SerializeField]
        private Vector2 m_ArrivalSeconds = new(20f, 55f);

        [Tooltip("Seconds a visitor stands in its bay (random between x and y).")]
        [SerializeField]
        private Vector2 m_StaySeconds = new(45f, 150f);

        [Tooltip("Visitors that already stand on the lot when the day starts (random between x and y).")]
        [SerializeField]
        private Vector2Int m_MorningVisitors = new(1, 3);

        [Tooltip("In the evening: seconds between one car leaving the lot and the next one starting (random between x and y).")]
        [SerializeField]
        private Vector2 m_LeaveGap = new(2f, 6f);

        [Tooltip("Metres per second on the road, on the lot, backing out; how fast they speed up and brake.")]
        [SerializeField, Min(0.5f)]
        private float m_RoadSpeed = 9f;

        [SerializeField, Min(0.5f)]
        private float m_LotSpeed = 3f;

        [SerializeField, Min(0.3f)]
        private float m_ReverseSpeed = 1.4f;

        [SerializeField, Min(0.2f)]
        private float m_Accel = 2.5f;

        [Tooltip("How far before the bay the swing into it starts (m), and how far before its middle the car is straight.")]
        [SerializeField, Min(1f)]
        private float m_Turn = 3.5f;

        [SerializeField, Min(0f)]
        private float m_Settle = 2f;

        [Tooltip("Seconds a car waits between backing out and driving off.")]
        [SerializeField, Min(0f)]
        private float m_GearPause = 0.6f;

        [Header("Lights")]
        [SerializeField]
        private Material m_HeadlightsOff;

        [SerializeField]
        private Material m_HeadlightsOn;

        [SerializeField]
        private Material m_TaillightsOff;

        [SerializeField]
        private Material m_TaillightsOn;

        [Tooltip("Gives the arrivals, the stays and the bays. Different lots should differ.")]
        [SerializeField]
        private int m_Seed = 3562;

        #endregion


        /// <summary>A car that could not start yet tries again after this long (s).</summary>
        private const float Retry = 2f;

        private readonly List<Runner> m_Runners = new();
        private readonly List<Vector3> m_ArrivePoints = new();
        private readonly List<Vector3> m_LeavePoints = new();
        private readonly List<bool> m_Taken = new();
        private readonly List<bool> m_Closed = new();
        private int[] m_BayLane = Array.Empty<int>();
        private System.Random m_Random;
        private float m_NextArrival;
        private float m_NextLeave;
        private bool m_EveningSeen;
        private DayNightCycle m_Cycle;

        /// <summary>The bays of the lot (for tests and the editor).</summary>
        public IReadOnlyList<Transform> Bays => m_Bays;

        public IReadOnlyList<Transform> Lanes => m_Lanes;

        public IReadOnlyList<ParkingCar> Cars => m_Cars;

        public Transform ArrivePath => m_ArrivePath;

        public Transform LeavePath => m_LeavePath;

        public float Turn => m_Turn;

        public float Settle => m_Settle;

        public IReadOnlyList<Transform> Obstacles => m_Obstacles;

        public float ObstacleHalfSize => m_ObstacleHalfSize;

        public Vector2 CarHalfSize => m_CarHalfSize;

        /// <summary>
        /// The lane each bay is driven to and from (ParkingRules.ChooseLane), -1 for a bay too
        /// tight to be used: what stands in the bays beside it, and the obstacles.
        /// </summary>
        public int[] LanesOfBays()
        {
            var lanes = new List<Vector3>();
            foreach (Transform lane in m_Lanes)
                lanes.Add(lane.position);
            Vector3 along = m_Lanes.Length > 0 ? m_Lanes[0].forward : Vector3.left;
            Vector3 gate = m_ArrivePath != null && m_ArrivePath.childCount > 0 ? m_ArrivePath.GetChild(m_ArrivePath.childCount - 1).position : transform.position;
            var result = new int[m_Bays.Length];
            for (int b = 0; b < m_Bays.Length; b++)
                result[b] = ParkingRules.ChooseLane(m_Bays[b].position, m_Bays[b].forward, lanes, along, gate, m_Turn, m_Settle, m_CarHalfSize, ObstaclesAround(b));
            return result;
        }

        /// <summary>The lane a car standing in bay <paramref name="bay"/> facing <paramref name="facing"/> leaves by.</summary>
        public int ExitLane(int bay, Vector3 facing)
        {
            var lanes = new List<Vector3>();
            foreach (Transform lane in m_Lanes)
                lanes.Add(lane.position);
            Vector3 along = m_Lanes.Length > 0 ? m_Lanes[0].forward : Vector3.left;
            return ParkingRules.ChooseExitLane(m_Bays[bay].position, m_Bays[bay].forward, facing, lanes, along, m_Turn, m_Settle, m_CarHalfSize, ObstaclesAround(bay));
        }

        /// <summary>Around bay <paramref name="bay"/>: a car in each bay beside it (as if taken), and the obstacles.</summary>
        public List<Vector2[]> ObstaclesAround(int bay)
        {
            var obstacles = new List<Vector2[]>();
            Vector3 middle = m_Bays[bay].position;
            float near = m_CarHalfSize.x * 2f + 1.2f;
            for (int i = 0; i < m_Bays.Length; i++)
            {
                if (i != bay && Vector3.Distance(m_Bays[i].position, middle) < near)
                    obstacles.Add(ParkingRules.Footprint(m_Bays[i].position, m_Bays[i].forward, m_CarHalfSize));
            }

            foreach (Transform obstacle in m_Obstacles)
            {
                if (obstacle != null)
                    obstacles.Add(ParkingRules.Footprint(obstacle.position, Vector3.forward, Vector2.one * m_ObstacleHalfSize));
            }

            return obstacles;
        }

        /// <summary>Cars standing in a bay right now.</summary>
        public int ParkedCount
        {
            get
            {
                int n = 0;
                foreach (Runner runner in m_Runners)
                    if (runner.Phase == Phase.Parked)
                        n++;
                return n;
            }
        }

        /// <summary>Cars driving in or out right now.</summary>
        public int MovingCount
        {
            get
            {
                int n = 0;
                foreach (Runner runner in m_Runners)
                    if (runner.Moving)
                        n++;
                return n;
            }
        }

        /// <summary>The lot is in its evening: nobody comes any more, everybody leaves.</summary>
        public bool IsEvening => m_EveningSeen;

        #region Unity Event Functions

        private void Start()
        {
            m_Random = new System.Random(m_Seed);
            m_Cycle = FindFirstObjectByType<DayNightCycle>();
            Collect(m_ArrivePath, m_ArrivePoints);
            Collect(m_LeavePath, m_LeavePoints);
            m_Taken.Clear();
            m_Closed.Clear();
            m_BayLane = LanesOfBays();
            for (int i = 0; i < m_Bays.Length; i++)
            {
                m_Taken.Add(false);
                // Too tight to swing into: never offered to a visitor.
                m_Closed.Add(m_BayLane[i] < 0);
            }

            foreach (ParkingCar car in m_Cars)
            {
                if (car.Body == null)
                    continue;

                var runner = new Runner
                {
                    Body = car.Body,
                    HomeBay = car.HomeBay,
                    Head = FindRenderer(car.Body, "Headlights"),
                    Tail = FindRenderer(car.Body, "Taillights"),
                };
                m_Runners.Add(runner);
                if (car.HomeBay >= 0 && car.HomeBay < m_Bays.Length && !m_Taken[car.HomeBay])
                {
                    // Stands in its bay all day, the way it was put there (nose in or out).
                    Park(runner, car.HomeBay, car.Body.rotation, float.PositiveInfinity);
                }
                else
                {
                    SetAway(runner);
                }
            }

            // Some visitors are there already when the day starts, with part of their stay behind them.
            int morning = m_Random.Next(Mathf.Min(m_MorningVisitors.x, m_MorningVisitors.y), Mathf.Max(m_MorningVisitors.x, m_MorningVisitors.y) + 1);
            foreach (Runner runner in m_Runners)
            {
                if (morning <= 0)
                    break;
                if (runner.Phase != Phase.Away || runner.HomeBay >= 0)
                    continue;
                int bay = ParkingRules.PickFreeBay(Unavailable(), Roll());
                if (bay < 0)
                    break;
                Park(runner, bay, Quaternion.LookRotation(Flat(m_Bays[bay].forward)), Time.time + ParkingRules.Within(m_StaySeconds, Roll()) * Mathf.Lerp(0.2f, 1f, Roll()));
                morning--;
            }

            m_NextArrival = Time.time + ParkingRules.Within(m_ArrivalSeconds, Roll()) * 0.5f;
        }

        private void Update()
        {
            float now = Time.time;
            bool evening = Evening();
            if (evening && !m_EveningSeen)
            {
                m_EveningSeen = true;
                m_NextLeave = now + ParkingRules.Within(m_LeaveGap, Roll());
            }

            bool lights = evening || (m_Cycle != null && m_Cycle.IsNight);
            foreach (Runner runner in m_Runners)
            {
                if (runner.Moving)
                    Drive(runner, now);
                SetLit(runner, lights && runner.Moving);
            }

            bool anyArriving = false, anyLeavingOnLot = false;
            foreach (Runner runner in m_Runners)
            {
                anyArriving |= runner.Phase == Phase.Arriving;
                anyLeavingOnLot |= runner.LeavingOnLot;
            }

            if (!ParkingRules.CanStart(anyArriving, anyLeavingOnLot))
                return;

            if (m_EveningSeen)
            {
                // Everybody leaves, one after the other: the next one when the last is off the lot.
                if (now >= m_NextLeave)
                {
                    Runner next = PickParked(r => true);
                    if (next != null)
                        StartLeaving(next);
                }

                return;
            }

            // By day: a visitor whose time is up leaves; else, when it is time, a new one comes.
            Runner due = PickParked(r => r.HomeBay < 0 && now >= r.Until);
            if (due != null)
            {
                StartLeaving(due);
                return;
            }

            if (now < m_NextArrival)
                return;

            Runner away = m_Runners.Find(r => r.Phase == Phase.Away && r.HomeBay < 0);
            int bay = away != null ? ParkingRules.PickFreeBay(Unavailable(), Roll()) : -1;
            if (bay < 0 || m_ArrivePoints.Count < 2)
            {
                m_NextArrival = now + Retry;
                return;
            }

            StartArriving(away, bay);
            m_NextArrival = now + ParkingRules.Within(m_ArrivalSeconds, Roll());
        }

        #endregion

        #region Driving

        private void StartArriving(Runner runner, int bay)
        {
            Transform target = m_Bays[bay];
            Transform lane = m_Lanes[m_BayLane[bay]];
            Vector3 gate = m_ArrivePoints[m_ArrivePoints.Count - 1];
            runner.Legs.Clear();
            AddLeg(runner, new List<Vector3>(m_ArrivePoints), m_RoadSpeed, m_RoadSpeed, m_LotSpeed, false, false, 0f);
            AddLeg(runner, ParkingRules.RouteIn(gate, lane.position, lane.forward, target.position, target.forward, m_Turn, m_Settle),
                m_LotSpeed, m_LotSpeed, 0f, false, true, 0f);
            runner.Bay = bay;
            m_Taken[bay] = true;
            Begin(runner, Phase.Arriving);
        }

        private void StartLeaving(Runner runner)
        {
            Transform bay = m_Bays[runner.Bay];
            // By the way it stands: nose in it backs out, nose out it drives out (ExitLane).
            Transform lane = m_Lanes[Mathf.Max(0, ExitLane(runner.Bay, runner.Body.forward))];
            Vector3 gate = m_LeavePoints.Count > 0 ? m_LeavePoints[0] : bay.position;
            bool noseIn = Vector3.Dot(runner.Body.forward, bay.forward) > 0f;
            List<Vector3> outOfBay = ParkingRules.RouteOutOfBay(bay.position, bay.forward, noseIn, lane.position, lane.forward, m_Turn, m_Settle);
            List<Vector3> toGate = ParkingRules.RouteToGate(outOfBay[outOfBay.Count - 1], lane.position, lane.forward, gate);
            runner.Legs.Clear();
            if (noseIn)
            {
                // Backs out, stops, then drives off.
                AddLeg(runner, outOfBay, 0f, m_ReverseSpeed, 0f, true, true, 0f);
                AddLeg(runner, toGate, 0f, m_LotSpeed, m_LotSpeed, false, true, m_GearPause);
            }
            else
            {
                var forward = new List<Vector3>(outOfBay);
                forward.AddRange(toGate.GetRange(1, toGate.Count - 1));
                AddLeg(runner, forward, 0f, m_LotSpeed, m_LotSpeed, false, true, 0f);
            }

            if (m_LeavePoints.Count >= 2)
                AddLeg(runner, new List<Vector3>(m_LeavePoints), m_LotSpeed, m_RoadSpeed, m_RoadSpeed, false, false, 0f);

            m_Taken[runner.Bay] = false;
            runner.Bay = -1;
            Begin(runner, Phase.Leaving);
        }

        private void Begin(Runner runner, Phase phase)
        {
            runner.Phase = phase;
            runner.Leg = 0;
            runner.Done = 0f;
            runner.Wait = runner.Legs.Count > 0 ? runner.Legs[0].PauseBefore : 0f;
            runner.Body.gameObject.SetActive(true);
            Place(runner);
        }

        private void Drive(Runner runner, float now)
        {
            if (runner.Leg >= runner.Legs.Count)
            {
                Finish(runner, now);
                return;
            }

            if (runner.Wait > 0f)
            {
                runner.Wait -= Time.deltaTime;
                return;
            }

            Leg leg = runner.Legs[runner.Leg];
            float speed = ParkingRules.SpeedAt(runner.Done, leg.Length, leg.Start, leg.Max, leg.End, m_Accel);
            runner.Done += speed * Time.deltaTime;
            if (runner.Done >= leg.Length)
            {
                runner.Done = leg.Length;
                Place(runner);
                bool wasOnLot = leg.OnLot;
                runner.Leg++;
                runner.Done = 0f;
                if (runner.Leg < runner.Legs.Count)
                {
                    runner.Wait = runner.Legs[runner.Leg].PauseBefore;
                    // Off the lot now: the next one may start after a short gap (evening).
                    if (runner.Phase == Phase.Leaving && wasOnLot && !runner.Legs[runner.Leg].OnLot)
                        m_NextLeave = now + ParkingRules.Within(m_LeaveGap, Roll());
                }
                else
                {
                    Finish(runner, now);
                }

                return;
            }

            Place(runner);
        }

        private void Finish(Runner runner, float now)
        {
            if (runner.Phase == Phase.Arriving)
            {
                // It stands in its bay facing into it; visitors leave after their stay, the
                // home cars (should one ever come in) at the end of the day.
                float until = runner.HomeBay >= 0 ? float.PositiveInfinity : now + ParkingRules.Within(m_StaySeconds, Roll());
                Park(runner, runner.Bay, runner.Body.rotation, until);
            }
            else
            {
                if (m_LeavePoints.Count < 2)
                    m_NextLeave = now + ParkingRules.Within(m_LeaveGap, Roll());
                SetAway(runner);
            }
        }

        private void Place(Runner runner)
        {
            Leg leg = runner.Legs[Mathf.Min(runner.Leg, runner.Legs.Count - 1)];
            Vector3 position = ParkingRules.PointAt(leg.Points, runner.Done);
            Vector3 heading = ParkingRules.HeadingAt(leg.Points, runner.Done, ParkingRules.Wheelbase, leg.Reverse);
            runner.Body.SetPositionAndRotation(position, Quaternion.LookRotation(heading, Vector3.up));
        }

        private void AddLeg(Runner runner, List<Vector3> points, float start, float max, float end, bool reverse, bool onLot, float pause)
        {
            if (points == null || points.Count < 2)
                return;
            runner.Legs.Add(new Leg
            {
                Points = points,
                Length = ParkingRules.Length(points),
                Start = start,
                Max = max,
                End = end,
                Reverse = reverse,
                OnLot = onLot,
                PauseBefore = pause,
            });
        }

        #endregion

        #region Helpers

        private void Park(Runner runner, int bay, Quaternion rotation, float until)
        {
            runner.Phase = Phase.Parked;
            runner.Bay = bay;
            runner.Until = until;
            m_Taken[bay] = true;
            runner.Body.gameObject.SetActive(true);
            Vector3 position = m_Bays[bay].position;
            runner.Body.SetPositionAndRotation(position, Quaternion.LookRotation(Flat(rotation * Vector3.forward), Vector3.up));
        }

        private static void SetAway(Runner runner)
        {
            runner.Phase = Phase.Away;
            runner.Bay = -1;
            runner.Body.gameObject.SetActive(false);
        }

        private void SetLit(Runner runner, bool lit)
        {
            if (runner.Lit == lit)
                return;
            runner.Lit = lit;
            if (runner.Head != null && (lit ? m_HeadlightsOn : m_HeadlightsOff) != null)
                runner.Head.sharedMaterial = lit ? m_HeadlightsOn : m_HeadlightsOff;
            if (runner.Tail != null && (lit ? m_TaillightsOn : m_TaillightsOff) != null)
                runner.Tail.sharedMaterial = lit ? m_TaillightsOn : m_TaillightsOff;
        }

        private Runner PickParked(Predicate<Runner> which)
        {
            int count = 0;
            foreach (Runner runner in m_Runners)
                if (runner.Phase == Phase.Parked && which(runner))
                    count++;
            if (count == 0)
                return null;

            int pick = Mathf.Min(count - 1, (int)(Roll() * count));
            foreach (Runner runner in m_Runners)
            {
                if (runner.Phase != Phase.Parked || !which(runner))
                    continue;
                if (pick-- == 0)
                    return runner;
            }

            return null;
        }

        /// <summary>Bays a visitor cannot take: taken, or too tight to swing into.</summary>
        private List<bool> Unavailable()
        {
            var unavailable = new List<bool>(m_Taken.Count);
            for (int i = 0; i < m_Taken.Count; i++)
                unavailable.Add(m_Taken[i] || m_Closed[i]);
            return unavailable;
        }

        /// <summary>The polling station has closed for the day (ParkingRules.IsEvening); never without a game.</summary>
        private static bool Evening()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
                return false;
            ScheduledWindow voting = manager.Schedule.Voting;
            return ParkingRules.IsEvening(voting.IsOpen, voting.IsUpcoming);
        }

        private float Roll() => (float)m_Random.NextDouble();

        private static void Collect(Transform path, List<Vector3> points)
        {
            points.Clear();
            if (path == null)
                return;
            foreach (Transform point in path)
                points.Add(point.position);
        }

        private static Renderer FindRenderer(Transform car, string child)
        {
            Transform t = car.Find(child);
            return t != null ? t.GetComponent<Renderer>() : null;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward;
        }

        #endregion
    }
}
