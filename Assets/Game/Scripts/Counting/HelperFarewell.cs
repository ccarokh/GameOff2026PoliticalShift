using System;
using System.Collections.Generic;
using Gibberish;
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

        /// <summary>The last box is done: a moment where they are (at a table, or already in the middle of the room) before they move.</summary>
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

    /// <summary>
    /// How the poll workers' end of the night fits into what is left of the night (#3589,
    /// FarewellRules.Plan): the share of their chats they have time for, and their pace.
    /// </summary>
    public readonly struct FarewellPlan
    {
        public readonly float ChatScale;
        public readonly float Pace;

        public FarewellPlan(float chatScale, float pace)
        {
            ChatScale = chatScale;
            Pace = pace;
        }
    }

    /// <summary>The rules of the poll workers' end of the night (#3589), as pure functions.</summary>
    public static class FarewellRules
    {
        /// <summary>The shortest a chat gets when the night is nearly over (real seconds, #3589).</summary>
        public const float MinChatSeconds = 3f;

        /// <summary>Real seconds kept back at the end of the night (#3589): they wave before the end screen, not as it comes.</summary>
        public const float SpareSeconds = 4f;

        /// <summary>
        /// How much of their pace they make good on a way (#3589): doors, corners and each other
        /// slow them down - measured, the way out to the sidewalk took about 15 % longer than at
        /// their pace.
        /// </summary>
        public const float PaceEfficiency = 0.85f;

        /// <summary>What they say while they chat (#3589) - only ever heard as gibberish, never shown.</summary>
        public static readonly string[] ChatLines =
        {
            "Na, das war ein langer Tag heute.",
            "Hast du die Schlange heute Mittag gesehen?",
            "Ich bin froh, wenn ich im Bett liege.",
            "Die eine Urne war ja randvoll!",
            "Nächstes Mal bringe ich Kekse mit.",
            "Wer hat eigentlich gewonnen?",
            "Meine Füße tun weh.",
            "Morgen schlafe ich aus.",
        };

        /// <summary>What they say as they wave goodbye (#3589), gibberish as well.</summary>
        public static readonly string[] ByeLines =
        {
            "Tschüss, bis zur nächsten Wahl!",
            "Kommt gut heim!",
            "Gute Nacht zusammen!",
            "Mach's gut!",
        };

        /// <summary>
        /// Nothing more for the poll workers to do (#3589): the polling station has closed and no
        /// box waits for them or is in their hands - in the voting room, on a platform, at a
        /// table of theirs. The boxes the player has (in his hands, on his own table) don't hold
        /// them up: they are his to count. False without any box.
        /// </summary>
        public static bool NothingLeftForHelpers(IEnumerable<UrnPlace> boxes, bool pollingOpen)
        {
            if (pollingOpen || boxes == null)
            {
                return false;
            }

            int count = 0;
            foreach (UrnPlace place in boxes)
            {
                if (IsOpenForHelpers(place))
                {
                    return false;
                }

                count++;
            }

            return count > 0;
        }

        /// <summary>
        /// Whether a box at <paramref name="place"/> is still open for the poll workers (#3589,
        /// #3682): to come from the voting room, waiting on a platform, or at a table of theirs.
        /// One the player has - in his hands or on his own table - is his to count, not theirs.
        /// </summary>
        public static bool IsOpenForHelpers(UrnPlace place) => place is UrnPlace.VotingRoom or UrnPlace.Platform or UrnPlace.Helper;

        /// <summary>
        /// Whether a box at <paramref name="place"/> still waits for a poll worker to take it
        /// (#3589): to come from the voting room, or on a platform with nobody on the way to it.
        /// </summary>
        public static bool WaitsForAHelper(UrnPlace place, bool claimed) => place == UrnPlace.VotingRoom || place == UrnPlace.Platform && !claimed;

        /// <summary>
        /// How many of the <paramref name="free"/> poll workers without a box are still needed at
        /// their tables (#3589): one for every box that waits for a poll worker
        /// (WaitsForAHelper), all of them while the polling station is open. The others are done
        /// for now and wait in the middle of the room; a box coming back calls one of them back.
        /// </summary>
        public static int NeededAtTables(int boxesWaiting, bool pollingOpen, int free)
        {
            free = Mathf.Max(0, free);
            return pollingOpen ? free : Mathf.Clamp(boxesWaiting, 0, free);
        }

        /// <summary>
        /// Where the poll workers meet in the counting room (#3589): from the middle of their seats
        /// <paramref name="distance"/> m towards the door, but never past it - the free middle of
        /// the room, not the corner by the door.
        /// </summary>
        public static Vector3 RoomMeet(Vector3 seats, Vector3 door, float distance)
        {
            Vector3 toDoor = door - seats;
            toDoor.y = 0f;
            return seats + toDoor.normalized * Mathf.Clamp(distance, 0f, toDoor.magnitude);
        }

        /// <summary>
        /// Whether a poll worker can still be reported (#3682): at night, only while he sits at his
        /// table (<paramref name="atTable"/>; not once he is done and waits in the middle, gets up,
        /// walks or chats), not out, not reported, not on his way home, and while a box is still
        /// open for the poll workers (IsOpenForHelpers) - with the last one counted there is nobody
        /// left to catch at anything, and the prompt goes.
        /// </summary>
        public static bool CanReport(bool night, bool atTable, bool helperOut, bool reported, bool leaving, IEnumerable<UrnPlace> boxes)
        {
            return atTable && CanReport(night, helperOut, reported, leaving, boxes);
        }

        /// <summary>CanReport without the seat: the night, the figure and the boxes alone.</summary>
        public static bool CanReport(bool night, bool helperOut, bool reported, bool leaving, IEnumerable<UrnPlace> boxes)
        {
            if (!night || helperOut || reported || leaving || boxes == null)
            {
                return false;
            }

            foreach (UrnPlace place in boxes)
            {
                if (IsOpenForHelpers(place))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a poll worker is ready for the farewell (#3589): out of it, or without a box of
        /// his own - sitting, or still on his way back to his seat (from a box the player took
        /// from under his nose); the farewell takes him from wherever he is. One with a box at
        /// his table or in his hands finishes it first.
        /// </summary>
        public static bool ReadyForFarewell(bool helperOut, bool idle, UrnPlace? hisBox) =>
            helperOut || idle || hisBox == null || !IsOpenForHelpers(hisBox.Value);

        /// <summary>
        /// How the farewell fits into the <paramref name="secondsLeft"/> real seconds left of the
        /// night (#3589), for <paramref name="walkMetres"/> of way to the sidewalk, a
        /// <paramref name="delay"/> before they get up, <paramref name="chats"/> seconds of
        /// chatting and <paramref name="wave"/> seconds of waving. With time enough as set: the
        /// chats in full, the slow pace. Short of time the chats get shorter first (never below
        /// MinChatSeconds each, for <paramref name="chatStops"/> of them), then the pace quicker,
        /// up to <paramref name="fastPace"/> - so they get out and wave before the end screen,
        /// SpareSeconds before it. The walks are reckoned at PaceEfficiency of the pace.
        /// </summary>
        public static FarewellPlan Plan(float secondsLeft, float walkMetres, float delay, float chats, float wave,
            float slowPace, float fastPace, int chatStops = 2)
        {
            slowPace = Mathf.Max(0.1f, slowPace);
            fastPace = Mathf.Max(slowPace, fastPace);
            walkMetres = Mathf.Max(0f, walkMetres);
            float budget = secondsLeft - SpareSeconds - Mathf.Max(0f, delay) - Mathf.Max(0f, wave);
            walkMetres /= PaceEfficiency;
            float slowWalk = walkMetres / slowPace;
            if (budget >= Mathf.Max(0f, chats) + slowWalk)
            {
                return new FarewellPlan(1f, slowPace);
            }

            if (chats <= 0f)
            {
                return new FarewellPlan(1f, budget > 0f ? Mathf.Clamp(walkMetres / budget, slowPace, fastPace) : fastPace);
            }

            float least = Mathf.Min(chats, Mathf.Max(1, chatStops) * MinChatSeconds);
            float chatting = Mathf.Clamp(budget - slowWalk, least, chats);
            float walking = budget - chatting;
            float pace = walking > 0f ? Mathf.Clamp(walkMetres / walking, slowPace, fastPace) : fastPace;
            return new FarewellPlan(chatting / chats, pace);
        }

        /// <summary>The length of a way through <paramref name="points"/> (m).</summary>
        public static float Length(IReadOnlyList<Vector3> points)
        {
            float length = 0f;
            for (int i = 1; points != null && i < points.Count; i++)
            {
                length += Vector3.Distance(points[i - 1], points[i]);
            }

            return length;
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

        /// <summary>The share of the set chats there is time for (FarewellRules.Plan, #3589); 1 = all of them.</summary>
        public float ChatScale { get; set; } = 1f;

        /// <summary>Cuts what is left of the timed stage to at most <paramref name="seconds"/> (#3589: short of night).</summary>
        public void Shorten(float seconds)
        {
            Left = Mathf.Min(Left, Mathf.Max(0f, seconds));
        }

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
            Left = FarewellRules.Seconds(stage, m_Settings) * (FarewellRules.IsChat(stage) ? Mathf.Clamp01(ChatScale) : 1f);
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
     * They get up as soon as there is nothing left for them (FarewellRules.NothingLeftForHelpers):
     * a box the player still has is his to count. Before that, every poll worker with nothing
     * left to count goes ahead to the middle of the room and waits there, on his place of the
     * room's circle (FarewellRules.NeededAtTables); a box coming back - the player puts one on a
     * platform again - calls one of them back to his table. The farewell fits into what is left of the
     * night (FarewellRules.Plan): short of time they chat less and walk faster, so they still get
     * out and wave before the end screen.
     *
     * At every stop they stand in a little circle facing each other (FarewellRules.Circle). They
     * talk in turns - the talking loop (HumanActions.TalkState), a voice of their own in gibberish
     * and a mouth that moves with it (CharacterFace.Talk) - and somebody glances at his watch
     * before they move on; on the sidewalk each says goodbye as they wave.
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
        private readonly List<GibberishSpeaker> m_Voices = new();
        private readonly List<CharacterFace> m_Mouths = new();
        private readonly List<float> m_ByeAt = new();
        private CountingCentre m_Centre;
        private Farewell m_Farewell;
        private System.Random m_Random;
        private Vector3 m_Middle;
        private float m_TalkSwitch;
        private int m_Talker = -1;
        private bool m_Watched;
        private float m_Pace;
        private readonly Dictionary<CountingHelper, Waiter> m_Waiters = new();
        private float m_RoomAngle = float.NaN;

        /// <summary>A poll worker done for now (#3589): his place in the middle of the room, and where he is on the way.</summary>
        private class Waiter
        {
            public Vector3 Spot;
            public Vector3 Middle;
            public bool Started;
            public bool Arrived;
            public bool Back;
        }

        private System.Random Rng => m_Random ??= new System.Random(GetInstanceID());

        /// <summary>Where the circle in the counting room begins (degrees), the same for waiting there and for the farewell's chat.</summary>
        private float RoomAngle => float.IsNaN(m_RoomAngle) ? m_RoomAngle = Rng.Next(0, 360) : m_RoomAngle;

        /// <summary>The farewell's progress (Working until the last box is counted).</summary>
        public FarewellStage Stage => m_Farewell != null ? m_Farewell.Stage : FarewellStage.Working;

        /// <summary>The poll workers taking part.</summary>
        public IReadOnlyList<CountingHelper> Going => m_Going;

        /// <summary>The middle of the circle they stand in or walk to right now.</summary>
        public Vector3 Middle => m_Middle;

        /// <summary>The poll workers who wait in the middle of the room, or walk there or back (#3589).</summary>
        public int Waiting => m_Waiters.Count;

        /// <summary>The voices of the poll workers taking part (same order as Going).</summary>
        public IReadOnlyList<GibberishSpeaker> Voices => m_Voices;

        /// <summary>Their pace on the way out (m/s, FarewellRules.Plan).</summary>
        public float Pace => m_Pace;

        /// <summary>The share of the set chats they have time for (FarewellRules.Plan).</summary>
        public float ChatScale => m_Farewell != null ? m_Farewell.ChatScale : 1f;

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
                UpdateWaiting(manager);
                if (ReadyToGo(manager))
                {
                    Begin(manager);
                }

                return;
            }

            bool changed = m_Farewell.Tick(Time.deltaTime, AllArrived());
            if (changed)
            {
                Enter(m_Farewell.Stage);
            }

            Animate(Time.deltaTime);
            UpdateVoices();
        }

        #region Stages

        private bool ReadyToGo(GameManager manager)
        {
            var places = new List<UrnPlace>();
            foreach (Urn urn in m_Centre.Urns)
            {
                places.Add(urn.Place);
            }

            if (!FarewellRules.NothingLeftForHelpers(places, manager.Schedule.IsPollingStationOpen))
            {
                return false;
            }

            // Everybody still at a box of his finishes it first; one only walking back to his seat
            // joins from where he is (#3589) - on a blocked way he would otherwise keep them all.
            foreach (CountingHelper helper in m_Centre.Helpers)
            {
                if (helper != null && !FarewellRules.ReadyForFarewell(helper.IsOut, helper.IsIdle, helper.BoxPlace))
                {
                    return false;
                }
            }

            return true;
        }

        private void Begin(GameManager manager)
        {
            m_Farewell = new Farewell(m_Centre.Settings);

            // Whoever was on his way to the middle or back from it goes on to his place there.
            foreach (KeyValuePair<CountingHelper, Waiter> waiter in m_Waiters)
            {
                if (waiter.Key != null && !waiter.Key.IsOut && (waiter.Value.Back || !waiter.Value.Arrived))
                {
                    waiter.Value.Back = false;
                    WalkToSpot(waiter.Key, waiter.Value);
                }
            }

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
                AddVoice(helper);
            }

            if (m_Going.Count == 0)
            {
                return;
            }

            PlanTime(manager);
            m_Farewell.Begin();
        }

        /// <summary>Fits the farewell into what is left of the night (FarewellRules.Plan).</summary>
        private void PlanTime(GameManager manager)
        {
            CountingSettings settings = m_Centre.Settings;
            FarewellPlan plan = FarewellRules.Plan(SecondsLeft(manager), WayOutLength(), settings.FarewellDelay,
                settings.ChatInRoomSeconds + settings.ChatInCorridorSeconds, settings.WaveSeconds,
                settings.FarewellWalkSpeed, settings.HelperWalkSpeed);
            m_Farewell.ChatScale = plan.ChatScale;
            m_Pace = plan.Pace;
        }

        /// <summary>
        /// In the corridor, with only the way out ahead: the chat there and the pace out fitted
        /// again (FarewellRules.Plan) to the time really left and the way really ahead - the plan
        /// at the start can only guess at how long the walks before took.
        /// </summary>
        private void PlanTheWayOut()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            CountingSettings settings = m_Centre.Settings;
            var way = new List<Vector3> { m_Middle };
            VoterRoute route = FindFirstObjectByType<VoterRoute>();
            IReadOnlyList<Vector3> exit = route != null ? route.ExitWalkway : null;
            for (int p = exit != null && exit.Count > 0 ? VoterRoute.StartIndex(m_Middle, exit) : 0; exit != null && p < exit.Count; p++)
            {
                way.Add(exit[p]);
            }

            FarewellPlan plan = FarewellRules.Plan(SecondsLeft(manager), FarewellRules.Length(way), 0f, settings.ChatInCorridorSeconds,
                settings.WaveSeconds, settings.FarewellWalkSpeed, settings.HelperWalkSpeed, 1);
            m_Farewell.Shorten(settings.ChatInCorridorSeconds * plan.ChatScale);
            m_Pace = plan.Pace;
        }

        /// <summary>Real seconds left of the night, at the clock's pace.</summary>
        private static float SecondsLeft(GameManager manager)
        {
            float rate = manager.Clock.Config != null ? manager.Clock.Config.GameMinutesPerRealSecond * Mathf.Max(0.01f, manager.Clock.Speed) : 1f;
            return (manager.Clock.EndMinute - manager.Clock.ElapsedMinutes) / Mathf.Max(0.001f, rate);
        }

        /// <summary>About how far (m) the furthest of them walks to the sidewalk: to the circle in the room, the corridor, out to the street.</summary>
        private float WayOutLength()
        {
            Vector3 room = RoomMiddle();
            float toRoom = 0f;
            foreach (CountingHelper helper in m_Going)
            {
                var way = new List<Vector3> { helper.transform.position, helper.AisleExit };
                way.AddRange(MeshWay(helper.AisleExit, room));
                toRoom = Mathf.Max(toRoom, FarewellRules.Length(way));
            }

            Vector3 corridor = CorridorMiddle();
            var rest = new List<Vector3> { room };
            rest.AddRange(MeshWay(room, corridor));
            VoterRoute route = FindFirstObjectByType<VoterRoute>();
            IReadOnlyList<Vector3> exit = route != null ? route.ExitWalkway : null;
            if (exit != null && exit.Count > 0)
            {
                for (int p = VoterRoute.StartIndex(corridor, exit); p < exit.Count; p++)
                {
                    rest.Add(exit[p]);
                }
            }

            return toRoom + FarewellRules.Length(rest);
        }

        /// <summary>A voice of his own (#3589), at his mouth, into the SFX group like the voters'.</summary>
        private void AddVoice(CountingHelper helper)
        {
            CharacterAppearance look = helper.GetComponentInChildren<CharacterAppearance>();
            var voice = new GameObject("Farewell Voice");
            voice.transform.SetParent(helper.transform, false);
            voice.transform.localPosition = new Vector3(0f, VoiceHeight, 0f);
            var speaker = voice.AddComponent<GibberishSpeaker>();
            speaker.Output = VoterVoice.FindOutput();
            speaker.VolumeScale = () => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);
            speaker.Voice = GibberishVoice.FromSeed(look != null ? look.Seed : helper.GetInstanceID());
            m_Voices.Add(speaker);
            m_Mouths.Add(look != null ? look.Face : null);
            m_ByeAt.Add(-1f);
        }

        /// <summary>Where the voice sits (m above the feet): about the mouth of a poll worker.</summary>
        private const float VoiceHeight = 1.5f;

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
                        // One already in the middle of the room (#3589) goes from where he is.
                        starts.Add(m_Waiters.ContainsKey(helper) ? new List<Vector3>() : new List<Vector3> { helper.AisleExit });
                    }

                    WalkToCircle(RoomMiddle(), starts, RoomAngle);
                    break;
                }

                case FarewellStage.ToCorridorCircle:
                    WalkToCircle(CorridorMiddle(), null, Rng.Next(0, 360));
                    break;

                case FarewellStage.ToStreetCircle:
                    WalkToStreet();
                    break;

                case FarewellStage.Waving:
                    SetWave(true);
                    SayGoodbye();
                    break;

                case FarewellStage.GoingHome:
                    SetWave(false);
                    GoHome();
                    break;

                case FarewellStage.ChatInCorridor:
                    m_TalkSwitch = 0f;
                    m_Watched = false;
                    PlanTheWayOut();
                    break;

                case FarewellStage.ChatInRoom:
                    m_TalkSwitch = 0f;
                    m_Watched = false;
                    break;
            }
        }

        /// <summary>Everybody walks to his place of a circle round <paramref name="middle"/>, after <paramref name="first"/> points of his own.</summary>
        private void WalkToCircle(Vector3 middle, List<List<Vector3>> first, float angle)
        {
            m_Middle = middle;
            var from = new List<Vector3>();
            for (int i = 0; i < m_Going.Count; i++)
            {
                from.Add(first != null && first[i].Count > 0 ? first[i][first[i].Count - 1] : m_Going[i].transform.position);
            }

            CountingSettings settings = m_Centre.Settings;
            List<Vector3> places = FarewellRules.Circle(middle, m_Going.Count, settings.FarewellCircle, angle);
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
                WalkToCircle(transform.position, null, Rng.Next(0, 360));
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

            WalkToCircle(street, first, Rng.Next(0, 360));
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
                m_Walkers[i].Walk(way, WalkPace, () =>
                {
                    m_Arrived[index] = true;
                    m_Going[index].gameObject.SetActive(false);
                });
            }
        }

        private void Walk(int index, List<Vector3> way)
        {
            m_Arrived[index] = false;
            m_Walkers[index].Walk(way, WalkPace, () => m_Arrived[index] = true);
        }

        /// <summary>The pace of the plan (Begin), the set slow pace without one.</summary>
        private float WalkPace => m_Pace > 0f ? m_Pace : m_Centre.Settings.FarewellWalkSpeed;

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

            foreach (CharacterFace mouth in m_Mouths)
            {
                if (mouth != null)
                {
                    mouth.Talk = 0f;
                }
            }
        }

        #endregion

        #region Waiting in the middle (#3589)

        /// <summary>
        /// Before the farewell: every poll worker without a box who is not needed at his table
        /// (FarewellRules.NeededAtTables) goes to his place in the middle of the room; one is
        /// called back for every box that waits for a poll worker again. Those at their tables
        /// stay there first, the ones in the middle are called back last.
        /// </summary>
        private void UpdateWaiting(GameManager manager)
        {
            int boxes = 0;
            foreach (Urn urn in m_Centre.Urns)
            {
                if (FarewellRules.WaitsForAHelper(urn.Place, urn.Claimed))
                {
                    boxes++;
                }
            }

            var atTable = new List<CountingHelper>();
            var walkingHome = new List<CountingHelper>();
            var comingBack = new List<CountingHelper>();
            var inMiddle = new List<CountingHelper>();
            foreach (CountingHelper helper in m_Centre.Helpers)
            {
                if (helper == null || !helper.isActiveAndEnabled)
                {
                    continue;
                }

                m_Waiters.TryGetValue(helper, out Waiter waiter);
                if (helper.IsOut)
                {
                    // Off the table (caught, #3589): no box will come for him again, so he doesn't sit
                    // at his empty desk - he waits in the middle with the others and is never called back.
                    if (waiter == null)
                    {
                        if (helper.CanStepOut)
                        {
                            SendToMiddle(helper);
                        }
                    }
                    else if (waiter.Back)
                    {
                        waiter.Back = false;
                        WalkToSpot(helper, waiter);
                    }

                    continue;
                }

                if (waiter != null)
                {
                    (waiter.Back ? comingBack : inMiddle).Add(helper);
                }
                else if (helper.IsFree)
                {
                    (helper.IsIdle ? atTable : walkingHome).Add(helper);
                }
            }

            var free = new List<CountingHelper>(atTable);
            free.AddRange(comingBack);
            free.AddRange(walkingHome);
            free.AddRange(inMiddle);
            int needed = FarewellRules.NeededAtTables(boxes, manager.Schedule.IsPollingStationOpen, free.Count);
            for (int i = 0; i < free.Count; i++)
            {
                CountingHelper helper = free[i];
                m_Waiters.TryGetValue(helper, out Waiter waiter);
                if (i < needed)
                {
                    if (waiter != null && !waiter.Back)
                    {
                        CallBack(helper, waiter);
                    }
                }
                else if (waiter == null)
                {
                    if (helper.CanStepOut)
                    {
                        SendToMiddle(helper);
                    }
                }
                else if (waiter.Back)
                {
                    // Not needed after all (somebody else took the box): back to his place.
                    waiter.Back = false;
                    WalkToSpot(helper, waiter);
                }
            }

            foreach (KeyValuePair<CountingHelper, Waiter> pair in m_Waiters)
            {
                CountingHelper helper = pair.Key;
                Waiter waiter = pair.Value;
                if (helper == null)
                {
                    continue;
                }

                // He gets up from his chair first; then he walks.
                if (!waiter.Started && !waiter.Back && !helper.IsGettingUp)
                {
                    WalkToSpot(helper, waiter);
                }
                else if (waiter.Arrived && !waiter.Back)
                {
                    helper.transform.rotation = Quaternion.Slerp(helper.transform.rotation,
                        FarewellRules.FaceIn(helper.transform.position, waiter.Middle), Time.deltaTime * 4f);
                }
            }
        }

        /// <summary>He gets up; his place is the one of the room's circle that the farewell's chat will have (RoomAngle).</summary>
        private void SendToMiddle(CountingHelper helper)
        {
            int index = 0, count = 0;
            foreach (CountingHelper other in m_Centre.Helpers)
            {
                if (other == null)
                {
                    continue;
                }

                if (other == helper)
                {
                    index = count;
                }

                count++;
            }

            Vector3 middle = RoomMiddle();
            List<Vector3> places = FarewellRules.Circle(middle, count, m_Centre.Settings.FarewellCircle, RoomAngle);
            helper.StepOut();
            m_Waiters[helper] = new Waiter { Spot = OnMesh(places[index]), Middle = middle };
        }

        /// <summary>To his place in the middle: out of his seat into the aisle first, if he is still there.</summary>
        private void WalkToSpot(CountingHelper helper, Waiter waiter)
        {
            waiter.Started = true;
            waiter.Arrived = false;
            var way = new List<Vector3>();
            Vector3 from = helper.transform.position;
            if (FarewellRules.Length(new List<Vector3> { from, helper.SeatPosition }) < 0.3f)
            {
                way.Add(helper.AisleExit);
                from = helper.AisleExit;
            }

            way.AddRange(MeshWay(from, waiter.Spot));
            WalkerOf(helper).Walk(way, m_Centre.Settings.HelperWalkSpeed, () => waiter.Arrived = !waiter.Back);
        }

        /// <summary>A box for him again: over the NavMesh into the aisle by his table, from there he walks to his seat himself.</summary>
        private void CallBack(CountingHelper helper, Waiter waiter)
        {
            waiter.Back = true;
            waiter.Arrived = false;
            WalkerOf(helper).Walk(MeshWay(helper.transform.position, helper.AisleExit), m_Centre.Settings.HelperWalkSpeed, () =>
            {
                // Once the farewell has begun it walks him - unless he is out and has no part in it.
                if (!waiter.Back || (m_Farewell != null && !helper.IsOut))
                {
                    return;
                }

                m_Waiters.Remove(helper);
                helper.BackToSeat();
            });
        }

        private static StaffWalker WalkerOf(CountingHelper helper)
        {
            return helper.TryGetComponent(out StaffWalker walker) ? walker : helper.gameObject.AddComponent<StaffWalker>();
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

            // One talks, the others listen; when he has had his say, after a moment somebody
            // else takes over - never the same one twice in a row.
            m_TalkSwitch -= dt;
            bool speaking = m_Talker >= 0 && m_Talker < m_Voices.Count && m_Voices[m_Talker] != null && m_Voices[m_Talker].IsSpeaking;
            if (m_TalkSwitch <= 0f && !speaking)
            {
                m_TalkSwitch = 0.4f + (float)Rng.NextDouble() * 0.8f;
                int previous = m_Talker;
                StopTalking();
                m_Talker = m_Going.Count > 1 ? Tools.HammerSqueak.NextIndex(m_Going.Count, previous, Rng.NextDouble()) : 0;
                m_Going[m_Talker].Actions?.SetLoop(HumanActions.TalkState);
                if (m_Voices[m_Talker] != null)
                {
                    m_Voices[m_Talker].Speak(FarewellRules.ChatLines[Rng.Next(FarewellRules.ChatLines.Length)], GibberishMood.Neutral);
                }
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

        /// <summary>On the sidewalk each says goodbye, one after the other.</summary>
        private void SayGoodbye()
        {
            for (int i = 0; i < m_ByeAt.Count; i++)
            {
                m_ByeAt[i] = Time.time + i * 0.7f + (float)Rng.NextDouble() * 0.3f;
            }
        }

        /// <summary>The goodbyes when it is their turn, and every mouth moving while its voice speaks.</summary>
        private void UpdateVoices()
        {
            for (int i = 0; i < m_Voices.Count; i++)
            {
                GibberishSpeaker voice = m_Voices[i];
                if (voice == null || !voice.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (m_ByeAt[i] >= 0f && Time.time >= m_ByeAt[i])
                {
                    m_ByeAt[i] = -1f;
                    voice.Speak(FarewellRules.ByeLines[Rng.Next(FarewellRules.ByeLines.Length)], GibberishMood.Neutral);
                }

                if (m_Mouths[i] != null)
                {
                    m_Mouths[i].Talk = voice.IsSpeaking ? CharacterFace.TalkOpen(Time.time + i * 0.37f) : 0f;
                }
            }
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

        /// <summary>In the counting room: in the free middle between the poll workers' tables, a little towards the door (#3589).</summary>
        private Vector3 RoomMiddle()
        {
            Vector3 seats = SeatMiddle();
            Doors.Door door = CountingDoor(seats);
            return OnMesh(door == null ? seats : FarewellRules.RoomMeet(seats, door.transform.position, m_Centre.Settings.RoomMeetDistance));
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
