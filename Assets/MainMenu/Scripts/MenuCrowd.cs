using System;
using System.Collections.Generic;
using Ambience;
using UnityEngine;

namespace PoliticalShift.Menus
{
    /**
     * The life in the main menu's live backdrop (#3652), as plain movement: where the extras
     * of the sleeping game scene are, which way they face and what they do - MenuExtras puts
     * figures on it. No scene object of the game is touched; the ways are the game's own
     * markers (MenuCrowd.Layout), read once.
     *
     * - Voters come along the sidewalk, queue outside, are let in by the guard at the door,
     *   queue again in the corridor, vote in a free booth, put their ballot in the box and
     *   walk out to the sidewalk again - over and over, each one a while out of sight
     *   between two rounds.
     * - A queue is a lane: a way with a stop at its end, on which nobody walks closer than
     *   Spacing to the one ahead, so it closes up when the front one goes. Two gates let the
     *   front one go: the guard at the door (every few seconds, while the building is not
     *   full) and a free booth (every few seconds, a few booths at a time).
     * - People pass by on the sidewalk, a guard walks up and down the corridor, a helper
     *   counts at the counting table and another one carries ballots from the platforms to
     *   the table and on to the bin.
     *
     * Step(seconds) moves everything; Warm runs it for a while at once, so the queues are there
     * from the first picture.
     */
    public sealed class MenuCrowd
    {
        /// <summary>What an extra is.</summary>
        public enum Role
        {
            Voter,
            Passer,
            Guard,
            Doorman,
            Counter,
            Carrier,
        }

        /// <summary>A gesture an extra makes once (MenuExtras plays it).</summary>
        public enum Gesture
        {
            None,
            Wave,
            Ballot,
            PickUp,
            PutDown,
            Watch,
        }

        internal enum Stage
        {
            Hidden,
            Arriving,
            Lane,
            ToBooth,
            Voting,
            ToUrn,
            AtUrn,
            ToExit,
            Leaving,
            Walking,
            Standing,
        }

        /// <summary>One extra: where it is, which way it faces and what it does.</summary>
        public sealed class Actor
        {
            public Role Role { get; internal set; }

            /// <summary>The look's seed.</summary>
            public int Seed { get; internal set; }

            public Vector3 Position { get; internal set; }

            /// <summary>Which way it faces (degrees around up, 0 = +Z).</summary>
            public float Yaw { get; internal set; }

            /// <summary>How fast it moves (m/s, on the ground) - for the walk.</summary>
            public Vector3 Velocity { get; internal set; }

            /// <summary>On stage; out of sight between two rounds.</summary>
            public bool Visible { get; internal set; } = true;

            /// <summary>Marking the ballot in a booth.</summary>
            public bool Voting { get; internal set; }

            /// <summary>Counting at the table.</summary>
            public bool Counting { get; internal set; }

            /// <summary>The gesture to play now, or None; TakeGesture takes it.</summary>
            public Gesture Pending { get; internal set; }

            internal Stage Stage;
            internal float Speed;
            internal Vector3[] Path = Array.Empty<Vector3>();
            internal float PathLength;
            internal float S;
            internal Lane Lane;
            internal float Wait;
            internal float TargetYaw;
            internal int Booth = -1;
            internal int Urn = -1;
            internal int Round;
            internal float NextWatch;

            /// <summary>The gesture to play now, once.</summary>
            public Gesture TakeGesture()
            {
                Gesture gesture = Pending;
                Pending = Gesture.None;
                return gesture;
            }
        }

        /// <summary>A queue or a one-way corridor: a way on which nobody overtakes or closes in.</summary>
        internal sealed class Lane
        {
            public readonly Vector3[] Points;
            public readonly float Length;
            public readonly bool Stops;
            public readonly List<Actor> Members = new();

            public Lane(IReadOnlyList<Vector3> points, bool stops)
            {
                Points = new Vector3[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    Points[i] = points[i];
                }

                Length = PathMover.LengthOf(Points);
                Stops = stops;
            }

            public Actor Front => Members.Count > 0 ? Members[0] : null;

            public bool FrontArrived => Front != null && Front.S >= Length - 0.02f;

            public bool HasRoomAtStart(float spacing) => Members.Count == 0 || Members[Members.Count - 1].S >= spacing;
        }

        /// <summary>One booth: where its voter stands, facing it, the way there from the room's door and on to its side of the ballot box.</summary>
        public struct Booth
        {
            public Vector3 Stand;
            public float Yaw;
            public Vector3[] Way;
            public Vector3[] ToUrn;
            public int Urn;
        }

        /// <summary>
        /// <paramref name="way"/> kept at least <paramref name="distance"/> (flat, m) from
        /// <paramref name="lens"/> (#3676): a feed camera on the wall must not have the crowd
        /// passing right under it - a figure there filled half the picture. A point within it on
        /// the way goes straight out from the lens; a first or last point slides back along its way
        /// until it is far enough. Points far enough away stay where they are.
        /// </summary>
        public static Vector3[] KeepClear(Vector3[] way, Vector3 lens, float distance)
        {
            if (way == null || way.Length == 0)
            {
                return way;
            }

            var lensFlat = new Vector2(lens.x, lens.z);
            float Off(Vector3 p) => Vector2.Distance(new Vector2(p.x, p.z), lensFlat);
            var kept = (Vector3[])way.Clone();
            for (int i = 0; i < kept.Length; i++)
            {
                Vector3 point = kept[i];
                if (Off(point) >= distance)
                {
                    continue;
                }

                bool end = i == 0 || i == kept.Length - 1;
                Vector3 neighbour = i == 0 ? (kept.Length > 1 ? kept[1] : point) : kept[i - 1];
                if (end && neighbour != point && Off(neighbour) >= distance)
                {
                    // Back along the way: the farthest from the point that is still clear is the neighbour.
                    float low = 0f, high = 1f;
                    for (int step = 0; step < 24; step++)
                    {
                        float mid = (low + high) * 0.5f;
                        if (Off(Vector3.Lerp(neighbour, point, mid)) >= distance) low = mid; else high = mid;
                    }

                    kept[i] = Vector3.Lerp(neighbour, point, low);
                    continue;
                }

                Vector2 away = new Vector2(point.x, point.z) - lensFlat;
                if (away.sqrMagnitude < 1e-6f)
                {
                    away = Vector2.right;
                }

                away = away.normalized * distance;
                kept[i] = new Vector3(lensFlat.x + away.x, point.y, lensFlat.y + away.y);
            }

            return kept;
        }

        /// <summary>Everything the crowd walks on, from the game's markers.</summary>
        public sealed class Layout
        {
            /// <summary>From the sidewalk along the path to the front of the queue outside.</summary>
            public Vector3[] Outside = Array.Empty<Vector3>();

            /// <summary>From there through the door into the corridor to the front of the queue inside.</summary>
            public Vector3[] Inside = Array.Empty<Vector3>();

            /// <summary>From the front of the queue inside through the voting room's door into the room.</summary>
            public Vector3[] IntoRoom = Array.Empty<Vector3>();

            public Booth[] Booths = Array.Empty<Booth>();

            /// <summary>Where a voter stands at the ballot box (two sides) and faces.</summary>
            public Vector3[] UrnSpots = Array.Empty<Vector3>();
            public float[] UrnYaws = Array.Empty<float>();

            /// <summary>From the ballot box out to the sidewalk.</summary>
            public Vector3[] Exit = Array.Empty<Vector3>();

            /// <summary>Where the exit starts, for the way from each side of the box.</summary>
            public Vector3[][] UrnToExit = Array.Empty<Vector3[]>();

            /// <summary>The sidewalk from the south end to the north end, out of sight at both.</summary>
            public Vector3[] Sidewalk = Array.Empty<Vector3>();

            /// <summary>The guard at the door: where he stands and faces.</summary>
            public Vector3 Doorman;
            public float DoormanYaw;

            /// <summary>The corridor guard's way, walked there and back.</summary>
            public Vector3[] Patrol = Array.Empty<Vector3>();

            /// <summary>The counting helper's place at the table, facing it.</summary>
            public Vector3 Counter;
            public float CounterYaw;

            /// <summary>The carrier's stops (platform, table, bin) in order, and how it faces at each.</summary>
            public Vector3[] Carry = Array.Empty<Vector3>();
            public float[] CarryYaws = Array.Empty<float>();

            /// <summary>Whether there is enough for the voters to walk their round.</summary>
            public bool HasVoters => Outside.Length > 1 && Inside.Length > 1 && IntoRoom.Length > 0 && Booths.Length > 0 && UrnSpots.Length > 0 && Exit.Length > 1 && Sidewalk.Length > 1;

            /// <summary>Every way someone walks, for checks (no walls in between).</summary>
            public IEnumerable<Vector3[]> Ways()
            {
                yield return Outside;
                yield return Inside;
                yield return IntoRoom;
                foreach (Booth booth in Booths)
                {
                    yield return booth.Way;
                    yield return booth.ToUrn;
                }

                foreach (Vector3[] way in UrnToExit)
                {
                    yield return way;
                }

                yield return Exit;
                yield return Sidewalk;
                yield return Patrol;
                if (Carry.Length > 1)
                {
                    for (int i = 0; i < Carry.Length; i++)
                    {
                        yield return new[] { Carry[i], Carry[(i + 1) % Carry.Length] };
                    }
                }
            }
        }

        /// <summary>Closest one person comes to the one ahead in a queue (m).</summary>
        public const float Spacing = 1.15f;

        /// <summary>Seconds between two voters the guard lets in.</summary>
        public static readonly Vector2 DoorSeconds = new(5f, 8f);

        /// <summary>Seconds between two voters going to a booth.</summary>
        public static readonly Vector2 BoothGateSeconds = new(4f, 7f);

        /// <summary>Seconds a voter marks its ballot.</summary>
        public static readonly Vector2 VoteSeconds = new(10f, 18f);

        /// <summary>Seconds at the ballot box.</summary>
        public const float BallotSeconds = 1.8f;

        /// <summary>Booths in use at most - the queue inside should not empty at once.</summary>
        public const int MaxBooths = 5;

        /// <summary>Voters inside at most (corridor queue, booths, box) before the guard lets nobody in.</summary>
        public const int MaxInside = 9;

        /// <summary>Walking speed of the voters (m/s).</summary>
        public static readonly Vector2 WalkSpeed = new(1.1f, 1.4f);

        /// <summary>Turning speed (deg/s).</summary>
        public const float TurnSpeed = 300f;

        private readonly Layout m_Layout;
        private readonly List<Actor> m_Actors = new();
        private readonly System.Random m_Random;
        private readonly Lane m_OutsideLane;
        private readonly Lane m_InsideLane;
        private readonly Lane m_ExitLane;
        private readonly Actor[] m_BoothUsers;
        private readonly Actor[] m_UrnUsers;
        private Actor m_Doorman;
        private float m_DoorTimer;
        private float m_BoothTimer;

        public MenuCrowd(Layout layout, int voters, int passers, int seed)
        {
            m_Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            m_Random = new System.Random(seed);
            m_BoothUsers = new Actor[layout.Booths.Length];
            m_UrnUsers = new Actor[layout.UrnSpots.Length];

            if (layout.HasVoters)
            {
                m_OutsideLane = new Lane(layout.Outside, true);
                m_InsideLane = new Lane(layout.Inside, true);
                m_ExitLane = new Lane(layout.Exit, false);
                for (int i = 0; i < voters; i++)
                {
                    Actor voter = Add(Role.Voter);
                    voter.Speed = Range(WalkSpeed);
                    Hide(voter, i * 2.2f);
                }

                m_Doorman = Add(Role.Doorman);
                Stand(m_Doorman, layout.Doorman, layout.DoormanYaw);
            }

            if (layout.Sidewalk.Length > 1)
            {
                for (int i = 0; i < passers; i++)
                {
                    Actor passer = Add(Role.Passer);
                    passer.Speed = Range(WalkSpeed);
                    Hide(passer, 1f + i * 6f);
                }
            }

            if (layout.Patrol.Length > 1)
            {
                Actor guard = Add(Role.Guard);
                guard.Speed = 1.1f;
                Walk(guard, layout.Patrol);
            }

            if (layout.Counter != Vector3.zero)
            {
                Actor counter = Add(Role.Counter);
                Stand(counter, layout.Counter, layout.CounterYaw);
                counter.Counting = true;
                counter.Wait = 4f;
            }

            if (layout.Carry.Length > 1)
            {
                Actor carrier = Add(Role.Carrier);
                carrier.Speed = 1.15f;
                Stand(carrier, layout.Carry[0], layout.CarryYaws[0]);
                carrier.Wait = 1f;
            }
        }

        public IReadOnlyList<Actor> Actors => m_Actors;

        public Layout Ways => m_Layout;

        /// <summary>How many voters queue outside, queue inside, vote now.</summary>
        public int QueuingOutside => m_OutsideLane?.Members.Count ?? 0;

        public int QueuingInside => m_InsideLane?.Members.Count ?? 0;

        public int VotingNow
        {
            get
            {
                int count = 0;
                foreach (Actor user in m_BoothUsers)
                {
                    count += user != null && user.Stage == Stage.Voting ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Runs the crowd for <paramref name="seconds"/> at once, in small steps; the gestures of that time are dropped.</summary>
        public void Warm(float seconds, float step = 0.2f)
        {
            for (float t = 0f; t < seconds; t += step)
            {
                Step(step);
            }

            foreach (Actor actor in m_Actors)
            {
                actor.Pending = Gesture.None;
                actor.Yaw = actor.TargetYaw;
            }
        }

        /// <summary>Moves everything on by <paramref name="seconds"/>.</summary>
        public void Step(float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            var before = new Vector3[m_Actors.Count];
            var seen = new bool[m_Actors.Count];
            for (int i = 0; i < m_Actors.Count; i++)
            {
                before[i] = m_Actors[i].Position;
                seen[i] = m_Actors[i].Visible;
            }

            if (m_OutsideLane != null)
            {
                StepGates(seconds);
                MoveLane(m_OutsideLane, seconds);
                MoveLane(m_InsideLane, seconds);
                MoveLane(m_ExitLane, seconds);
            }

            foreach (Actor actor in m_Actors)
            {
                switch (actor.Role)
                {
                    case Role.Voter:
                        StepVoter(actor, seconds);
                        break;
                    case Role.Passer:
                        StepPasser(actor, seconds);
                        break;
                    case Role.Guard:
                        StepGuard(actor, seconds);
                        break;
                    case Role.Counter:
                        StepCounter(actor, seconds);
                        break;
                    case Role.Carrier:
                        StepCarrier(actor, seconds);
                        break;
                }
            }

            for (int i = 0; i < m_Actors.Count; i++)
            {
                Actor actor = m_Actors[i];
                Vector3 moved = actor.Position - before[i];
                moved.y = 0f;
                // Coming back on stage somewhere else is no step.
                actor.Velocity = actor.Visible && seen[i] ? moved / seconds : Vector3.zero;
                actor.Yaw = Mathf.MoveTowardsAngle(actor.Yaw, actor.TargetYaw, TurnSpeed * seconds);
            }
        }

        #region Voters

        private void StepGates(float seconds)
        {
            m_DoorTimer -= seconds;
            m_BoothTimer -= seconds;

            // The guard lets the front one in - not while the building is full.
            if (m_DoorTimer <= 0f && m_OutsideLane.FrontArrived && m_InsideLane.HasRoomAtStart(Spacing) && Inside() < MaxInside)
            {
                Actor voter = Release(m_OutsideLane);
                Join(m_InsideLane, voter);
                m_DoorTimer = Range(DoorSeconds);
                if (m_Doorman != null)
                {
                    m_Doorman.Pending = Gesture.Wave;
                }
            }

            // A free booth takes the front one inside.
            if (m_BoothTimer <= 0f && m_InsideLane.FrontArrived && BoothsInUse() < MaxBooths)
            {
                int booth = FreeBooth();
                if (booth >= 0)
                {
                    Actor voter = Release(m_InsideLane);
                    m_BoothUsers[booth] = voter;
                    voter.Booth = booth;
                    var way = new List<Vector3>(m_Layout.IntoRoom.Length + m_Layout.Booths[booth].Way.Length + 1) { voter.Position };
                    way.AddRange(m_Layout.IntoRoom);
                    way.AddRange(m_Layout.Booths[booth].Way);
                    Go(voter, way.ToArray(), Stage.ToBooth);
                    m_BoothTimer = Range(BoothGateSeconds);
                }
            }
        }

        private void StepVoter(Actor voter, float seconds)
        {
            switch (voter.Stage)
            {
                case Stage.Hidden:
                    voter.Wait -= seconds;
                    if (voter.Wait <= 0f)
                    {
                        // From one end of the sidewalk or the other, to the path to the door.
                        Vector3[] street = FromStreetEnd(m_Random.NextDouble() < 0.5, m_Layout.Outside[0]);
                        voter.Visible = true;
                        voter.Position = street[0];
                        Go(voter, street, Stage.Arriving);
                    }

                    break;

                case Stage.Arriving:
                    // One waiting at the gate already: this one stops a step behind (#3676).
                    if (Advance(voter, seconds, ArrivingStop(voter)) && m_OutsideLane.HasRoomAtStart(Spacing))
                    {
                        Join(m_OutsideLane, voter);
                    }

                    break;

                case Stage.Lane:
                    if (voter.Lane == m_ExitLane && voter.S >= m_ExitLane.Length)
                    {
                        Release(m_ExitLane);
                        Go(voter, FromGateToStreetEnd(m_Random.NextDouble() < 0.5, voter.Position), Stage.Leaving);
                    }
                    else if (voter.Lane != m_ExitLane)
                    {
                        // Waiting: a glance at the watch now and then.
                        voter.NextWatch -= seconds;
                        if (voter.NextWatch <= 0f)
                        {
                            voter.NextWatch = Range(new Vector2(8f, 20f));
                            if (voter.Velocity.sqrMagnitude < 0.01f)
                            {
                                voter.Pending = Gesture.Watch;
                            }
                        }
                    }

                    break;

                case Stage.ToBooth:
                    if (Advance(voter, seconds))
                    {
                        voter.Stage = Stage.Voting;
                        voter.Voting = true;
                        voter.Wait = Range(VoteSeconds);
                        voter.TargetYaw = m_Layout.Booths[voter.Booth].Yaw;
                    }

                    break;

                case Stage.Voting:
                    voter.Wait -= seconds;
                    int urn = m_Layout.Booths[voter.Booth].Urn;
                    if (voter.Wait <= 0f && m_UrnUsers[urn] == null)
                    {
                        voter.Voting = false;
                        m_UrnUsers[urn] = voter;
                        voter.Urn = urn;
                        Go(voter, m_Layout.Booths[voter.Booth].ToUrn, Stage.ToUrn);
                        m_BoothUsers[voter.Booth] = null;
                        voter.Booth = -1;
                    }

                    break;

                case Stage.ToUrn:
                    if (Advance(voter, seconds))
                    {
                        voter.Stage = Stage.AtUrn;
                        voter.Wait = BallotSeconds;
                        voter.TargetYaw = m_Layout.UrnYaws[voter.Urn];
                        voter.Pending = Gesture.Ballot;
                    }

                    break;

                case Stage.AtUrn:
                    voter.Wait -= seconds;
                    if (voter.Wait <= 0f)
                    {
                        m_UrnUsers[voter.Urn] = null;
                        Go(voter, m_Layout.UrnToExit[voter.Urn], Stage.ToExit);
                        voter.Urn = -1;
                    }

                    break;

                case Stage.ToExit:
                    if (Advance(voter, seconds) && m_ExitLane.HasRoomAtStart(Spacing))
                    {
                        Join(m_ExitLane, voter);
                    }

                    break;

                case Stage.Leaving:
                    if (Advance(voter, seconds))
                    {
                        Hide(voter, Range(new Vector2(1f, 5f)));
                    }

                    break;
            }
        }

        private int Inside()
        {
            int count = m_InsideLane.Members.Count;
            foreach (Actor actor in m_Actors)
            {
                count += actor.Role == Role.Voter && actor.Stage is Stage.ToBooth or Stage.Voting or Stage.ToUrn or Stage.AtUrn ? 1 : 0;
            }

            return count;
        }

        private int BoothsInUse()
        {
            int count = 0;
            foreach (Actor user in m_BoothUsers)
            {
                count += user != null ? 1 : 0;
            }

            return count;
        }

        private int FreeBooth()
        {
            int free = 0;
            for (int i = 0; i < m_BoothUsers.Length; i++)
            {
                free += m_BoothUsers[i] == null ? 1 : 0;
            }

            if (free == 0)
            {
                return -1;
            }

            int pick = m_Random.Next(free);
            for (int i = 0; i < m_BoothUsers.Length; i++)
            {
                if (m_BoothUsers[i] == null && pick-- == 0)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>From an end of the sidewalk (south or north) to <paramref name="to"/>.</summary>
        private Vector3[] FromStreetEnd(bool south, Vector3 to)
        {
            Vector3[] sidewalk = m_Layout.Sidewalk;
            int join = NearestIndex(sidewalk, to);
            var way = new List<Vector3>();
            if (south)
            {
                for (int i = 0; i <= join; i++)
                {
                    way.Add(sidewalk[i]);
                }
            }
            else
            {
                for (int i = sidewalk.Length - 1; i >= join; i--)
                {
                    way.Add(sidewalk[i]);
                }
            }

            way.Add(to);
            return way.ToArray();
        }

        /// <summary>From <paramref name="from"/> (the gate) along the sidewalk to one of its ends.</summary>
        private Vector3[] FromGateToStreetEnd(bool south, Vector3 from)
        {
            Vector3[] way = FromStreetEnd(south, from);
            Array.Reverse(way);
            return way;
        }

        private static int NearestIndex(Vector3[] points, Vector3 to)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                float distance = (points[i] - to).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        #endregion

        #region The others

        private void StepPasser(Actor passer, float seconds)
        {
            if (passer.Stage == Stage.Hidden)
            {
                passer.Wait -= seconds;
                if (passer.Wait > 0f)
                {
                    return;
                }

                Vector3[] way = (Vector3[])m_Layout.Sidewalk.Clone();
                if (m_Random.NextDouble() < 0.5)
                {
                    Array.Reverse(way);
                }

                passer.Visible = true;
                passer.Position = way[0];
                Go(passer, way, Stage.Walking);
                return;
            }

            if (Advance(passer, seconds))
            {
                Hide(passer, Range(new Vector2(3f, 10f)));
            }
        }

        /// <summary>The corridor guard: along the way, a look round at the end, back again.</summary>
        private void StepGuard(Actor guard, float seconds)
        {
            if (guard.Stage == Stage.Standing)
            {
                guard.Wait -= seconds;
                if (guard.Wait <= 0f)
                {
                    Vector3[] way = (Vector3[])m_Layout.Patrol.Clone();
                    if (guard.Round % 2 == 1)
                    {
                        Array.Reverse(way);
                    }

                    Go(guard, way, Stage.Walking);
                }

                return;
            }

            if (Advance(guard, seconds))
            {
                guard.Round++;
                guard.Stage = Stage.Standing;
                guard.Wait = Range(new Vector2(3f, 6f));
                guard.TargetYaw += 180f;
                guard.Pending = guard.Round % 3 == 0 ? Gesture.Watch : Gesture.None;
            }
        }

        /// <summary>The helper at the counting table: writes, and now and then picks up the next pile.</summary>
        private void StepCounter(Actor counter, float seconds)
        {
            counter.Wait -= seconds;
            if (counter.Wait <= 0f)
            {
                counter.Wait = Range(new Vector2(6f, 11f));
                counter.Pending = Gesture.PickUp;
            }
        }

        /// <summary>The carrier: picks up at the platform, puts down at the table, takes the counted to the bin.</summary>
        private void StepCarrier(Actor carrier, float seconds)
        {
            Vector3[] stops = m_Layout.Carry;
            if (carrier.Stage == Stage.Standing)
            {
                carrier.Wait -= seconds;
                if (carrier.Wait <= 0f)
                {
                    int next = (carrier.Round + 1) % stops.Length;
                    Go(carrier, new[] { carrier.Position, stops[next] }, Stage.Walking);
                }

                return;
            }

            if (Advance(carrier, seconds))
            {
                carrier.Round = (carrier.Round + 1) % stops.Length;
                Stand(carrier, stops[carrier.Round], m_Layout.CarryYaws[carrier.Round]);
                carrier.Wait = Range(new Vector2(2.5f, 4f));
                carrier.Pending = carrier.Round == 0 ? Gesture.PickUp : Gesture.PutDown;
            }
        }

        #endregion

        #region Moving

        private Actor Add(Role role)
        {
            var actor = new Actor { Role = role, Seed = m_Random.Next(1, int.MaxValue), NextWatch = Range(new Vector2(3f, 15f)) };
            m_Actors.Add(actor);
            return actor;
        }

        private void Hide(Actor actor, float seconds)
        {
            actor.Stage = Stage.Hidden;
            actor.Visible = false;
            actor.Wait = seconds;
            actor.Voting = false;
        }

        private static void Stand(Actor actor, Vector3 at, float yaw)
        {
            actor.Stage = Stage.Standing;
            actor.Position = at;
            actor.TargetYaw = yaw;
            actor.Yaw = yaw;
        }

        private static void Walk(Actor actor, Vector3[] way)
        {
            actor.Position = way[0];
            Go(actor, way, Stage.Walking);
        }

        private static void Go(Actor actor, Vector3[] way, Stage stage)
        {
            actor.Path = way;
            actor.PathLength = PathMover.LengthOf(way);
            actor.S = 0f;
            actor.Stage = stage;
        }

        /// <summary>On along its way; true once at its end.</summary>
        /// <summary>
        /// How far along its way an arriving voter may go: to the gate - or Spacing short of the
        /// arriving voter nearest ahead of it, who may be waiting there for room in the queue.
        /// Two arriving together stood in each other at the gate.
        /// </summary>
        private float ArrivingStop(Actor voter)
        {
            float left = voter.PathLength - voter.S;
            float ahead = float.NegativeInfinity;
            int index = m_Actors.IndexOf(voter);
            for (int i = 0; i < m_Actors.Count; i++)
            {
                Actor other = m_Actors[i];
                if (other == voter || other.Stage != Stage.Arriving)
                {
                    continue;
                }

                float otherLeft = other.PathLength - other.S;
                bool before = otherLeft < left || (Mathf.Approximately(otherLeft, left) && i < index);
                // The nearest of those ahead: the one with the most way left of them.
                if (before && otherLeft > ahead)
                {
                    ahead = otherLeft;
                }
            }

            return float.IsNegativeInfinity(ahead) ? voter.PathLength : Mathf.Max(voter.S, voter.PathLength - ahead - Spacing);
        }

        /// <summary>Along its way, but no further than <paramref name="limit"/>; true once at the way's end.</summary>
        private static bool Advance(Actor actor, float seconds, float limit)
        {
            actor.S = Mathf.Min(actor.S + actor.Speed * seconds, Mathf.Min(limit, actor.PathLength));
            Place(actor, actor.Path, actor.S);
            return actor.S >= actor.PathLength - 1e-4f;
        }

        private static bool Advance(Actor actor, float seconds)
        {
            actor.S = Mathf.Min(actor.S + actor.Speed * seconds, actor.PathLength);
            Place(actor, actor.Path, actor.S);
            return actor.S >= actor.PathLength - 1e-4f;
        }

        private static void Place(Actor actor, Vector3[] way, float distance)
        {
            if (way.Length == 0)
            {
                return;
            }

            Vector3 position = PathMover.PositionAt(way, distance, out Vector3 direction);
            if ((position - actor.Position).sqrMagnitude > 1e-8f && direction.sqrMagnitude > 1e-6f)
            {
                actor.TargetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            }

            actor.Position = position;
        }

        private void Join(Lane lane, Actor actor)
        {
            actor.Lane = lane;
            actor.S = 0f;
            actor.Stage = Stage.Lane;
            lane.Members.Add(actor);
            Place(actor, lane.Points, 0f);
        }

        private static Actor Release(Lane lane)
        {
            Actor actor = lane.Members[0];
            lane.Members.RemoveAt(0);
            actor.Lane = null;
            return actor;
        }

        /// <summary>Everyone on, nobody closer than Spacing to the one ahead, the front one at most to the stop.</summary>
        private static void MoveLane(Lane lane, float seconds)
        {
            for (int i = 0; i < lane.Members.Count; i++)
            {
                Actor actor = lane.Members[i];
                float limit = lane.Stops ? lane.Length : float.MaxValue;
                if (i > 0)
                {
                    limit = Mathf.Min(limit, lane.Members[i - 1].S - Spacing);
                }

                float s = Mathf.Min(actor.S + actor.Speed * seconds, Mathf.Max(actor.S, limit));
                actor.S = s;
                Place(actor, lane.Points, Mathf.Min(s, lane.Length));
            }
        }

        private float Range(Vector2 range)
        {
            return Mathf.Lerp(range.x, range.y, (float)m_Random.NextDouble());
        }

        #endregion
    }
}
