using System;
using System.Collections.Generic;
using PoliticalShift.Characters;
using PoliticalShift.Staff;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Counting
{
    /// <summary>Where the poll workers' end of the night is (#3589), in order.</summary>
    public enum FarewellStage
    {
        /// <summary>Still boxes to count, or they are not all back at their tables yet.</summary>
        Working,

        /// <summary>The last box is done: a moment at the tables before they get up.</summary>
        Done,

        ToRoomCircle,
        ChatInRoom,
        ToCorridorCircle,
        ChatInCorridor,
        ToStreetCircle,
        Waving,

        /// <summary>Each on his own way to a far end of the sidewalk, where he is switched off.</summary>
        GoingHome,

        /// <summary>All gone.</summary>
        Gone,
    }

    /// <summary>The rules of the poll workers' end of the night (#3589), as pure functions.</summary>
    public static class FarewellRules
    {
        /// <summary>
        /// The night's counting is over: the polling station has closed (no more votes come in)
        /// and every box there is has been counted.
        /// </summary>
        public static bool AllCounted(IEnumerable<UrnPlace> boxes, bool pollingOpen)
        {
            if (pollingOpen || boxes == null)
            {
                return false;
            }

            int count = 0;
            foreach (UrnPlace place in boxes)
            {
                if (place != UrnPlace.Counted)
                {
                    return false;
                }

                count++;
            }

            return count > 0;
        }

        /// <summary>The stage after <paramref name="stage"/>; Gone stays Gone.</summary>
        public static FarewellStage Next(FarewellStage stage)
        {
            return stage >= FarewellStage.Gone ? FarewellStage.Gone : stage + 1;
        }

        /// <summary>A stage in which they walk - it ends when everybody has arrived, not after a time.</summary>
        public static bool IsWalk(FarewellStage stage)
        {
            return stage is FarewellStage.ToRoomCircle or FarewellStage.ToCorridorCircle or FarewellStage.ToStreetCircle
                or FarewellStage.GoingHome;
        }

        /// <summary>A stage in which they stand in a circle and talk.</summary>
        public static bool IsChat(FarewellStage stage)
        {
            return stage is FarewellStage.ChatInRoom or FarewellStage.ChatInCorridor;
        }

        /// <summary>How long (real seconds) a stage that ends by time lasts; 0 for the others.</summary>
        public static float Seconds(FarewellStage stage, CountingSettings settings)
        {
            if (settings == null)
            {
                return 0f;
            }

            return stage switch
            {
                FarewellStage.Done => settings.FarewellDelay,
                FarewellStage.ChatInRoom => settings.ChatInRoomSeconds,
                FarewellStage.ChatInCorridor => settings.ChatInCorridorSeconds,
                FarewellStage.Waving => settings.WaveSeconds,
                _ => 0f,
            };
        }

        /// <summary>
        /// <paramref name="count"/> places evenly round <paramref name="center"/> at
        /// <paramref name="radius"/>, the first at <paramref name="firstAngle"/> degrees (0 = +Z).
        /// </summary>
        public static List<Vector3> Circle(Vector3 center, int count, float radius, float firstAngle)
        {
            var places = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                float angle = (firstAngle + 360f * i / Mathf.Max(1, count)) * Mathf.Deg2Rad;
                places.Add(center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Max(0f, radius));
            }

            return places;
        }

        /// <summary>The way to face from <paramref name="place"/>: into the middle of the circle.</summary>
        public static Quaternion FaceIn(Vector3 place, Vector3 center)
        {
            Vector3 to = center - place;
            to.y = 0f;
            return to.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(to) : Quaternion.identity;
        }

        /// <summary>
        /// Which place of the circle each walker takes (index into <paramref name="places"/>): in the
        /// order they come from round the middle, so nobody walks across the others.
        /// </summary>
        public static int[] Assign(IReadOnlyList<Vector3> from, IReadOnlyList<Vector3> places, Vector3 center)
        {
            int n = Mathf.Min(from.Count, places.Count);
            var walkers = new List<int>();
            var spots = new List<int>();
            for (int i = 0; i < n; i++)
            {
                walkers.Add(i);
                spots.Add(i);
            }

            walkers.Sort((a, b) => AngleOf(from[a], center).CompareTo(AngleOf(from[b], center)));
            spots.Sort((a, b) => AngleOf(places[a], center).CompareTo(AngleOf(places[b], center)));

            // Turn the circle so that the first walker gets the place nearest to him.
            int best = 0;
            float bestCost = float.MaxValue;
            for (int shift = 0; shift < n; shift++)
            {
                float cost = 0f;
                for (int k = 0; k < n; k++)
                {
                    cost += (from[walkers[k]] - places[spots[(k + shift) % n]]).sqrMagnitude;
                }

                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = shift;
                }
            }

            var assigned = new int[n];
            for (int k = 0; k < n; k++)
            {
                assigned[walkers[k]] = spots[(k + best) % n];
            }

            return assigned;
        }

        /// <summary>
        /// The side of a door's corridor to meet on: the one away from <paramref name="from"/>
        /// (where the supervisor comes from), so they don't stand in his way. +1 = the door's right.
        /// </summary>
        public static float AwaySide(Vector3 door, Vector3 right, Vector3 from)
        {
            Vector3 to = from - door;
            to.y = 0f;
            return Vector3.Dot(to, right) > 0f ? -1f : 1f;
        }

        private static float AngleOf(Vector3 point, Vector3 center)
        {
            return Mathf.Atan2(point.x - center.x, point.z - center.z);
        }
    }

    /**
     * The end of the night of the poll workers as a sequence (#3589): once they are done
     * (Begin), Tick moves through the stages - a timed stage ends after its seconds
     * (FarewellRules.Seconds), a walk once everybody has arrived. Pure C#; HelperFarewell does
     * the walking and the animations.
     */
    public class Farewell
    {
        private readonly CountingSettings m_Settings;

        public Farewell(CountingSettings settings)
        {
            m_Settings = settings;
        }

        public FarewellStage Stage { get; private set; } = FarewellStage.Working;

        /// <summary>Seconds left of a timed stage.</summary>
        public float Left { get; private set; }

        /// <summary>The counting is over: the farewell begins (once).</summary>
        public void Begin()
        {
            if (Stage == FarewellStage.Working)
            {
                Enter(FarewellStage.Done);
            }
        }

        /// <summary>
        /// Advances by <paramref name="seconds"/>; <paramref name="allArrived"/> says whether
        /// everybody walking is where he is going. True when the stage changed.
        /// </summary>
        public bool Tick(float seconds, bool allArrived)
        {
            if (Stage == FarewellStage.Working || Stage == FarewellStage.Gone)
            {
                return false;
            }

            if (FarewellRules.IsWalk(Stage))
            {
                if (!allArrived)
                {
                    return false;
                }
            }
            else
            {
                Left -= Mathf.Max(0f, seconds);
                if (Left > 0f)
                {
                    return false;
                }
            }

            Enter(FarewellRules.Next(Stage));
            return true;
        }

        private void Enter(FarewellStage stage)
        {
            Stage = stage;
            Left = FarewellRules.Seconds(stage, m_Settings);
        }
    }

    /**
     * The poll workers' end of the night (#3589). When the last box is counted and they are all
     * back at their tables, they call it a day, slowly: they stand together in the counting room
     * and chat, go out into the corridor and chat there again, walk out the voters' way to the
     * sidewalk in front of the gate, wave each other goodbye there and go their ways - each to a
     * far end of the sidewalk (VoterSpawner street ends), where they are switched off out of
     * sight, like the voting room's helpers (NightShift).
     *
     * At every stop they stand in a little circle facing each other (FarewellRules.Circle). They
     * talk in turns (HumanActions.TalkState), somebody glances at his watch before they move on.
     * They walk with a StaffWalker, so the entrance door opens for them, straight from point to
     * point along the NavMesh. The pace and the times are in the CountingSettings.
     *
     * Nothing waits for this: the end screen comes at the end of the night as always, usually
     * long after the last box. If the night ends first, they stop wherever they are. A poll worker
     * who was taken off the table (IsOut: caught at the door or reported) keeps his seat - he has
     * no part in it. The counting itself is not touched: it only begins after the last box.
     *
     * Added by the CountingCentre.
     */
    public class HelperFarewell : MonoBehaviour
    {
        private readonly List<CountingHelper> m_Going = new();
        private readonly List<StaffWalker> m_Walkers = new();
        private readonly List<bool> m_Arrived = new();
        private readonly List<Vector3> m_Faces = new();
        private CountingCentre m_Centre;
        private Farewell m_Farewell;
        private System.Random m_Random;
        private Vector3 m_Middle;
        private float m_TalkSwitch;
        private int m_Talker = -1;
        private bool m_Watched;

        /// <summary>The farewell's progress (Working until the last box is counted).</summary>
        public FarewellStage Stage => m_Farewell != null ? m_Farewell.Stage : FarewellStage.Working;

        /// <summary>The poll workers taking part.</summary>
        public IReadOnlyList<CountingHelper> Going => m_Going;

        /// <summary>The middle of the circle they stand in or walk to right now.</summary>
        public Vector3 Middle => m_Middle;

        public static HelperFarewell Apply(CountingCentre centre)
        {
            if (!centre.TryGetComponent(out HelperFarewell farewell))
            {
                farewell = centre.gameObject.AddComponent<HelperFarewell>();
            }

            farewell.m_Centre = centre;
            return farewell;
        }

        private void Update()
        {
            GameManager manager = GameManager.Instance;
            if (m_Centre == null || manager == null || !m_Centre.IsNight)
            {
                return;
            }

            // The end screen: they stop where they are.
            if (manager.IsElectionOver)
            {
                StopAll();
                return;
            }

            if (m_Farewell == null)
            {
                if (ReadyToGo(manager))
                {
                    Begin();
                }

                return;
            }

            bool changed = m_Farewell.Tick(Time.deltaTime, AllArrived());
            if (changed)
            {
                Enter(m_Farewell.Stage);
            }

            Animate(Time.deltaTime);
        }

        #region Stages

        private bool ReadyToGo(GameManager manager)
        {
            var places = new List<UrnPlace>();
            foreach (Urn urn in m_Centre.Urns)
            {
                places.Add(urn.Place);
            }

            if (!FarewellRules.AllCounted(places, manager.Schedule.IsPollingStationOpen))
            {
                return false;
            }

            // Everybody still at work comes back to his table first.
            foreach (CountingHelper helper in m_Centre.Helpers)
            {
                if (helper != null && !helper.IsOut && !helper.IsIdle)
                {
                    return false;
                }
            }

            return true;
        }

        private void Begin()
        {
            m_Farewell = new Farewell(m_Centre.Settings);
            m_Random = new System.Random(GetInstanceID());
            foreach (CountingHelper helper in m_Centre.Helpers)
            {
                if (helper == null || helper.IsOut || !helper.isActiveAndEnabled)
                {
                    continue;
                }

                helper.BeginFarewell();
                m_Going.Add(helper);
                m_Walkers.Add(helper.GetComponent<StaffWalker>() ?? helper.gameObject.AddComponent<StaffWalker>());
                m_Arrived.Add(true);
                m_Faces.Add(helper.transform.position);
            }

            if (m_Going.Count == 0)
            {
                return;
            }

            m_Farewell.Begin();
        }

        private void Enter(FarewellStage stage)
        {
            StopTalking();
            switch (stage)
            {
                case FarewellStage.ToRoomCircle:
                {
                    var starts = new List<List<Vector3>>();
                    foreach (CountingHelper helper in m_Going)
                    {
                        starts.Add(new List<Vector3> { helper.AisleExit });
                    }

                    WalkToCircle(RoomMiddle(), starts);
                    break;
                }

                case FarewellStage.ToCorridorCircle:
                    WalkToCircle(CorridorMiddle(), null);
                    break;

                case FarewellStage.ToStreetCircle:
                    WalkToStreet();
                    break;

                case FarewellStage.Waving:
                    SetWave(true);
                    break;

                case FarewellStage.GoingHome:
                    SetWave(false);
                    GoHome();
                    break;

                case FarewellStage.ChatInRoom:
                case FarewellStage.ChatInCorridor:
                    m_TalkSwitch = 0f;
                    m_Watched = false;
                    break;
            }
        }

        /// <summary>Everybody walks to his place of a circle round <paramref name="middle"/>, after <paramref name="first"/> points of his own.</summary>
        private void WalkToCircle(Vector3 middle, List<List<Vector3>> first)
        {
            m_Middle = middle;
            var from = new List<Vector3>();
            for (int i = 0; i < m_Going.Count; i++)
            {
                from.Add(first != null && first[i].Count > 0 ? first[i][first[i].Count - 1] : m_Going[i].transform.position);
            }

            CountingSettings settings = m_Centre.Settings;
            List<Vector3> places = FarewellRules.Circle(middle, m_Going.Count, settings.FarewellCircle, m_Random.Next(0, 360));
            for (int i = 0; i < places.Count; i++)
            {
                places[i] = OnMesh(places[i]);
            }

            int[] assigned = FarewellRules.Assign(from, places, middle);
            for (int i = 0; i < m_Going.Count; i++)
            {
                var way = new List<Vector3>();
                if (first != null)
                {
                    way.AddRange(first[i]);
                }

                way.AddRange(MeshWay(from[i], places[assigned[i]]));
                m_Faces[i] = middle;
                Walk(i, way);
            }
        }

        /// <summary>Out the voters' way to the sidewalk in front of the gate, into a circle there.</summary>
        private void WalkToStreet()
        {
            VoterRoute route = FindFirstObjectByType<VoterRoute>();
            IReadOnlyList<Vector3> exit = route != null ? route.ExitWalkway : null;
            if (exit == null || exit.Count == 0)
            {
                WalkToCircle(transform.position, null);
                return;
            }

            // Along the walkway from where it passes the corridor, up to its last point on the
            // sidewalk: the circle is there.
            Vector3 street = OnMesh(exit[exit.Count - 1]);
            int start = VoterRoute.StartIndex(m_Middle, exit);
            var shared = new List<Vector3>();
            for (int p = start; p < exit.Count - 1; p++)
            {
                shared.Add(exit[p]);
            }

            var first = new List<List<Vector3>>();
            for (int i = 0; i < m_Going.Count; i++)
            {
                var way = new List<Vector3>();
                Vector3 from = m_Going[i].transform.position;
                if (shared.Count > 0)
                {
                    way.AddRange(MeshWay(from, shared[0]));
                    way.AddRange(shared);
                }

                first.Add(way);
            }

            WalkToCircle(street, first);
        }

        /// <summary>Each his own way: to a far end of the sidewalk, then out of the game.</summary>
        private void GoHome()
        {
            VoterSpawner spawner = FindFirstObjectByType<VoterSpawner>();
            IReadOnlyList<Transform> ends = spawner != null && spawner.UsesStreet ? spawner.StreetEnds : null;
            for (int i = 0; i < m_Going.Count; i++)
            {
                var way = new List<Vector3>();
                Transform end = ends != null && ends.Count > 0 ? ends[i % ends.Count] : null;
                if (end != null)
                {
                    List<Vector3> sidewalk = VoterSpawner.WayTo(end);
                    if (sidewalk.Count > 0)
                    {
                        way.AddRange(MeshWay(m_Going[i].transform.position, sidewalk[0]));
                    }

                    way.AddRange(sidewalk);
                    way.Add(end.position);
                }

                int index = i;
                m_Arrived[i] = false;
                m_Walkers[i].Walk(way, m_Centre.Settings.FarewellWalkSpeed, () =>
                {
                    m_Arrived[index] = true;
                    m_Going[index].gameObject.SetActive(false);
                });
            }
        }

        private void Walk(int index, List<Vector3> way)
        {
            m_Arrived[index] = false;
            m_Walkers[index].Walk(way, m_Centre.Settings.FarewellWalkSpeed, () => m_Arrived[index] = true);
        }

        private bool AllArrived()
        {
            foreach (bool arrived in m_Arrived)
            {
                if (!arrived)
                {
                    return false;
                }
            }

            return true;
        }

        private void StopAll()
        {
            foreach (StaffWalker walker in m_Walkers)
            {
                if (walker != null)
                {
                    walker.Stop();
                }
            }
        }

        #endregion

        #region Standing together

        /// <summary>At a stop: turn into the circle, talk in turns, a glance at the watch before they move on.</summary>
        private void Animate(float dt)
        {
            FarewellStage stage = m_Farewell.Stage;
            for (int i = 0; i < m_Going.Count; i++)
            {
                CountingHelper helper = m_Going[i];
                if (helper == null || !helper.gameObject.activeInHierarchy || !m_Arrived[i] || FarewellRules.IsWalk(stage))
                {
                    continue;
                }

                Quaternion face = stage == FarewellStage.Done
                    ? helper.transform.rotation
                    : FarewellRules.FaceIn(helper.transform.position, m_Faces[i]);
                helper.transform.rotation = Quaternion.Slerp(helper.transform.rotation, face, dt * 4f);
            }

            if (!FarewellRules.IsChat(stage))
            {
                return;
            }

            // One talks, the others listen; now and then somebody else takes over.
            m_TalkSwitch -= dt;
            if (m_TalkSwitch <= 0f)
            {
                m_TalkSwitch = 2f + (float)m_Random.NextDouble() * 2.5f;
                StopTalking();
                m_Talker = m_Random.Next(0, m_Going.Count);
                m_Going[m_Talker].Actions?.SetLoop(HumanActions.TalkState);
            }

            // Somebody looks at his watch shortly before they move on.
            if (!m_Watched && m_Farewell.Left <= HumanActions.LookAtWatchSeconds + 0.5f)
            {
                m_Watched = true;
                int watcher = m_Going.Count > 1 ? (m_Talker + 1) % m_Going.Count : 0;
                m_Going[watcher].Actions?.PlayAction(HumanActions.LookAtWatchState, HumanActions.LookAtWatchSeconds, 0.3f);
            }
        }

        private void StopTalking()
        {
            if (m_Talker >= 0 && m_Talker < m_Going.Count && m_Going[m_Talker] != null)
            {
                HumanActions actions = m_Going[m_Talker].Actions;
                if (actions != null && actions.Loop == HumanActions.TalkState)
                {
                    actions.SetLoop(null);
                }
            }

            m_Talker = -1;
        }

        private void SetWave(bool wave)
        {
            foreach (CountingHelper helper in m_Going)
            {
                HumanEmote emote = helper != null ? helper.GetComponentInChildren<HumanEmote>() : null;
                if (emote != null)
                {
                    emote.Show(wave ? HandPose.Wave : HandPose.Relaxed, BodyMotion.Breathe);
                }
            }
        }

        #endregion

        #region Places

        /// <summary>In the counting room: from its door towards the poll workers' tables.</summary>
        private Vector3 RoomMiddle()
        {
            Vector3 seats = SeatMiddle();
            Doors.Door door = CountingDoor(seats);
            if (door == null)
            {
                return OnMesh(seats);
            }

            Vector3 toSeats = seats - door.transform.position;
            toSeats.y = 0f;
            float distance = Mathf.Min(m_Centre.Settings.RoomMeetDistance, toSeats.magnitude);
            return OnMesh(door.transform.position + toSeats.normalized * distance);
        }

        /// <summary>In the corridor outside the counting room door, a little to the side away from the supervisor.</summary>
        private Vector3 CorridorMiddle()
        {
            Vector3 seats = SeatMiddle();
            Doors.Door door = CountingDoor(seats);
            if (door == null)
            {
                return m_Middle;
            }

            Vector3 inward = door.transform.forward;
            inward.y = 0f;
            if (Vector3.Dot(seats - door.transform.position, inward) < 0f)
            {
                inward = -inward;
            }

            inward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, inward);
            ElectionSupervisor supervisor = FindFirstObjectByType<ElectionSupervisor>();
            float side = supervisor != null ? FarewellRules.AwaySide(door.transform.position, right, supervisor.transform.position) : 1f;
            Vector2 meet = m_Centre.Settings.CorridorMeet;
            return OnMesh(door.transform.position - inward * meet.x + right * (side * meet.y));
        }

        private Vector3 SeatMiddle()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (CountingHelper helper in m_Centre.Helpers)
            {
                if (helper != null)
                {
                    sum += helper.SeatPosition;
                    count++;
                }
            }

            return count > 0 ? sum / count : transform.position;
        }

        /// <summary>The swing door nearest to the poll workers' tables: the counting room's.</summary>
        private static Doors.Door CountingDoor(Vector3 seats)
        {
            Doors.Door nearest = null;
            float best = float.MaxValue;
            foreach (Doors.Door door in FindObjectsByType<Doors.Door>(FindObjectsSortMode.None))
            {
                float distance = (door.transform.position - seats).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = door;
                }
            }

            return nearest;
        }

        private static Vector3 OnMesh(Vector3 point)
        {
            return NavMesh.SamplePosition(point, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ? hit.position : point;
        }

        /// <summary>The corners of the way from <paramref name="from"/> to <paramref name="to"/> over the NavMesh (without the start), up to <paramref name="to"/>.</summary>
        private static List<Vector3> MeshWay(Vector3 from, Vector3 to)
        {
            var way = new List<Vector3>();
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(OnMesh(from), OnMesh(to), NavMesh.AllAreas, path) && path.corners.Length > 1)
            {
                for (int i = 1; i < path.corners.Length; i++)
                {
                    way.Add(path.corners[i]);
                }
            }

            if (way.Count == 0 || (way[way.Count - 1] - to).sqrMagnitude > 0.01f)
            {
                way.Add(to);
            }

            return way;
        }

        #endregion
    }
}
