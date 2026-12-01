using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>What a guard hears of a fight and how he looks (#3577). A section of the <see cref="GuardDaySettings"/> asset.</summary>
    [Serializable]
    public class GuardHearingSettings
    {
        [Tooltip("How far (m) he hears an ordinary hit in the open. Louder noises (the hammer's squeak) carry farther by their loudness (GameNoise).")]
        [Min(0f)]
        public float Range = 14f;

        [Tooltip("Factor on the range when a wall or a door lies between him and the noise: 0.35 = through a wall only a third as far.")]
        [Range(0f, 1f)]
        public float WallFactor = 0.35f;

        [Tooltip("Seconds he keeps looking at the noise once he faces it, before he turns back.")]
        [Min(0f)]
        public float LookSeconds = 3f;

        [Tooltip("How fast (degrees per second) he turns to the noise and back.")]
        [Min(1f)]
        public float TurnSpeed = 270f;

        [Header("Walking over to look (#3577) - only guards that walk to a noise")]
        [Tooltip("Seconds he stands facing the noise before he sets off towards it.")]
        [Min(0f)]
        public float HesitateSeconds = 0.8f;

        [Tooltip("How far (m) he walks towards a noise at most, counted from where he set off - then he stops and looks around. 7 m (#3577, was 4): far enough to come and see.")]
        [Min(0f)]
        public float WalkDistance = 7f;

        [Tooltip("His pace towards the noise as a share of his normal walk: 0.65 (#3577, was 0.4) = he means to see what it was, but it is not a chase.")]
        [Range(0.1f, 1f)]
        public float WalkSpeedFactor = 0.65f;

        [Tooltip("He stops at least this far (m) short of where the noise was. 0.75 m (#3577, was 1).")]
        [Min(0f)]
        public float StopShort = 0.75f;

        [Tooltip("Seconds he looks around where he stopped, before he walks back to his post or his round.")]
        [Min(0f)]
        public float LookAroundSeconds = 3f;

        [Tooltip("How far (degrees) he looks to either side while he looks around there.")]
        [Range(0f, 180f)]
        public float LookAroundAngle = 60f;
    }

    /// <summary>
    /// A door a guard on his way to a noise does not walk through (#3577): its middle, the way
    /// it faces and half its width. Pure data, so the rules can be tested without a scene.
    /// </summary>
    public readonly struct Doorway
    {
        public readonly Vector3 Center;
        public readonly Vector3 Forward;
        public readonly float HalfWidth;

        public Doorway(Vector3 center, Vector3 forward, float halfWidth)
        {
            Center = center;
            forward.y = 0f;
            Forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            HalfWidth = Mathf.Max(0f, halfWidth);
        }

        /// <summary>
        /// Where the step from <paramref name="a"/> to <paramref name="b"/> passes through this
        /// doorway (from one side of the door to the other within its width), if it does.
        /// </summary>
        public bool Crosses(Vector3 a, Vector3 b, out Vector3 at)
        {
            at = b;
            float da = Vector3.Dot(Flat(a - Center), Forward);
            float db = Vector3.Dot(Flat(b - Center), Forward);
            if ((da > 0f && db > 0f) || (da < 0f && db < 0f) || Mathf.Approximately(da, db))
            {
                return false;
            }

            float t = da / (da - db);
            at = Vector3.Lerp(a, b, t);
            Vector3 right = Vector3.Cross(Vector3.up, Forward);
            return Mathf.Abs(Vector3.Dot(Flat(at - Center), right)) <= HalfWidth;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }

    /// <summary>Whether a guard hears a noise and how he turns (#3577). Pure C#: tested in GuardHearingTests.</summary>
    public static class GuardHearingRules
    {
        /// <summary>Within this many degrees he faces the noise: the looking time runs from then on.</summary>
        public const float FacingAngle = 5f;

        /// <summary>
        /// How far (m) a noise of <paramref name="loudness"/> reaches him: the range times the
        /// loudness, times the wall factor when <paramref name="behindWall"/>.
        /// </summary>
        public static float Reach(GuardHearingSettings settings, float loudness, bool behindWall)
        {
            if (settings == null)
            {
                return 0f;
            }

            float reach = Mathf.Max(0f, settings.Range) * Mathf.Max(0f, loudness);
            return behindWall ? reach * Mathf.Clamp01(settings.WallFactor) : reach;
        }

        /// <summary>Whether he hears a noise <paramref name="distance"/> m away (see Reach).</summary>
        public static bool Hears(GuardHearingSettings settings, float distance, float loudness, bool behindWall)
        {
            float reach = Reach(settings, loudness, behindWall);
            return reach > 0f && distance <= reach;
        }

        /// <summary>
        /// Whether a guard listens at all: on duty by day, not after the player (a chase, the way
        /// back from one), not during a truce. At night (NightShift) and on a break he is off duty.
        /// </summary>
        public static bool Listens(bool onDayDuty, bool busy, bool truce)
        {
            return onDayDuty && !busy && !truce;
        }

        /// <summary>The yaw (degrees) one step of <paramref name="seconds"/> turns from <paramref name="yaw"/> towards <paramref name="target"/>, the short way round.</summary>
        public static float TurnYaw(float yaw, float target, float degreesPerSecond, float seconds)
        {
            return Mathf.MoveTowardsAngle(yaw, target, Mathf.Max(0f, degreesPerSecond) * Mathf.Max(0f, seconds));
        }

        /// <summary>The yaw (degrees) from <paramref name="from"/> towards <paramref name="to"/> on the floor; <paramref name="fallback"/> if they are on top of each other.</summary>
        public static float YawTo(Vector3 from, Vector3 to, float fallback)
        {
            Vector3 flat = new(to.x - from.x, 0f, to.z - from.z);
            return flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat).eulerAngles.y : fallback;
        }

        /// <summary>Whether <paramref name="yaw"/> faces <paramref name="target"/> (within FacingAngle).</summary>
        public static bool Faces(float yaw, float target)
        {
            return Mathf.Abs(Mathf.DeltaAngle(yaw, target)) <= FacingAngle;
        }

        /// <summary>He stops this far (m) short of a door he must not walk through.</summary>
        public const float DoorStop = 0.6f;

        /// <summary>A way shorter than this (m) is not worth setting off for: he looks around where he stands.</summary>
        public const float MinWalk = 0.3f;

        /// <summary>
        /// The stretch of <paramref name="path"/> (from where he stands to the noise, over the
        /// NavMesh) he really walks: at most <paramref name="maxLength"/> m of it, never through
        /// one of <paramref name="doorways"/> - into another room or through a closed door - and
        /// never closer to <paramref name="noise"/> than StopShort. Empty if that leaves less
        /// than MinWalk. The first point is where he stands.
        /// </summary>
        public static List<Vector3> ApproachPath(IReadOnlyList<Vector3> path, Vector3 noise, float maxLength,
            float stopShort, IReadOnlyList<Doorway> doorways)
        {
            var walked = new List<Vector3>();
            if (path == null || path.Count < 2 || maxLength <= 0f)
            {
                return walked;
            }

            // Along the way up to the length and up to the first door.
            walked.Add(path[0]);
            float left = maxLength;
            for (int i = 1; i < path.Count && left > 0f; i++)
            {
                Vector3 a = walked[walked.Count - 1];
                Vector3 b = path[i];
                bool door = TryFirstDoor(a, b, doorways, out Vector3 doorAt);
                if (door)
                {
                    b = doorAt;
                }

                float length = Flat(b - a).magnitude;
                if (length > left)
                {
                    walked.Add(Vector3.Lerp(a, b, left / length));
                    left = 0f;
                    break;
                }

                left -= length;
                if (door)
                {
                    walked.Add(BackAlong(a, b, DoorStop));
                    break;
                }

                walked.Add(b);
            }

            // Not too close to where the noise was.
            while (walked.Count > 1 && Flat(walked[walked.Count - 1] - noise).magnitude < stopShort)
            {
                Vector3 b = walked[walked.Count - 1];
                Vector3 a = walked[walked.Count - 2];
                if (Flat(a - noise).magnitude < stopShort)
                {
                    walked.RemoveAt(walked.Count - 1);
                    continue;
                }

                walked[walked.Count - 1] = PointAtDistance(a, b, noise, stopShort);
                break;
            }

            return Length(walked) >= MinWalk ? walked : new List<Vector3>();
        }

        /// <summary>
        /// Where he looks while he looks around after <paramref name="seconds"/> of
        /// <paramref name="totalSeconds"/>: from <paramref name="baseYaw"/> once to the left, once
        /// to the right and back to the middle, <paramref name="angle"/> degrees to either side.
        /// </summary>
        public static float LookAroundYaw(float baseYaw, float angle, float seconds, float totalSeconds)
        {
            if (totalSeconds <= 0f)
            {
                return baseYaw;
            }

            float t = Mathf.Clamp01(seconds / totalSeconds);
            return baseYaw + angle * Mathf.Sin(t * 2f * Mathf.PI);
        }

        /// <summary>The length (m, on the floor) of <paramref name="path"/>.</summary>
        public static float Length(IReadOnlyList<Vector3> path)
        {
            float length = 0f;
            for (int i = 1; path != null && i < path.Count; i++)
            {
                length += Flat(path[i] - path[i - 1]).magnitude;
            }

            return length;
        }

        private static bool TryFirstDoor(Vector3 a, Vector3 b, IReadOnlyList<Doorway> doorways, out Vector3 at)
        {
            at = b;
            bool found = false;
            float nearest = float.MaxValue;
            for (int i = 0; doorways != null && i < doorways.Count; i++)
            {
                if (doorways[i].Crosses(a, b, out Vector3 hit) && Flat(hit - a).sqrMagnitude < nearest)
                {
                    nearest = Flat(hit - a).sqrMagnitude;
                    at = hit;
                    found = true;
                }
            }

            return found;
        }

        // The point distance m before b on the way from a, or a if the step is shorter.
        private static Vector3 BackAlong(Vector3 a, Vector3 b, float distance)
        {
            float length = Flat(b - a).magnitude;
            return length <= distance ? a : Vector3.Lerp(b, a, distance / length);
        }

        // The point on a -> b (b inside the circle round noise, a outside) that is radius from noise.
        private static Vector3 PointAtDistance(Vector3 a, Vector3 b, Vector3 noise, float radius)
        {
            float low = 0f, high = 1f;
            for (int i = 0; i < 20; i++)
            {
                float mid = (low + high) * 0.5f;
                if (Flat(Vector3.Lerp(a, b, mid) - noise).magnitude >= radius)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            return Vector3.Lerp(a, b, low);
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }

    /// <summary>Where a guard's listening is (#3577).</summary>
    public enum ListenPhase
    {
        /// <summary>Nothing heard: his own routine turns him.</summary>
        Idle,

        /// <summary>He turns to the noise and looks there.</summary>
        Looking,

        /// <summary>Done looking: he turns back to where his routine has him look.</summary>
        Returning,

        /// <summary>He walks slowly towards the noise (a guard that walks over, GuardHearing.WalksToNoise).</summary>
        Approaching,

        /// <summary>He stands where he stopped and looks around.</summary>
        LookingAround,

        /// <summary>He walks back to where he set off - his post, or the point of his round.</summary>
        WalkingBack,
    }

    /**
     * One guard's reaction to a noise (#3577), as pure rules: he hears it (Hear), turns to it,
     * looks there for LookSeconds once he faces it, then turns back (Returning) until his
     * routine has him again (Back). A new noise while he looks or turns back starts the look
     * afresh at the new place.
     *
     * A guard that walks over (Walks) only stands facing it for HesitateSeconds, then walks
     * slowly towards it (Approaching), looks around where he stopped (LookingAround) and walks
     * back to where he set off (WalkingBack) before he turns back. A new noise on the way
     * starts over from where he is - but he still goes back to where he first set off (Origin).
     * Nothing here moves him - GuardHearing does.
     */
    public class GuardListen
    {
        private readonly GuardHearingSettings m_Settings;

        public GuardListen(GuardHearingSettings settings, bool walks = false)
        {
            m_Settings = settings ?? new GuardHearingSettings();
            Walks = walks;
        }

        /// <summary>He walks over to a noise, instead of only turning to it.</summary>
        public bool Walks { get; set; }

        public ListenPhase Phase { get; private set; } = ListenPhase.Idle;

        /// <summary>Where the last noise he heard was.</summary>
        public Vector3 Point { get; private set; }

        /// <summary>Where he set off for the noise and walks back to.</summary>
        public Vector3 Origin { get; private set; }

        /// <summary>Seconds left of the current look (counted only while he faces the noise) or of looking around.</summary>
        public float LookLeft { get; private set; }

        /// <summary>He is turned by the noise right now - looking or turning back.</summary>
        public bool Steers => Phase != ListenPhase.Idle;

        /// <summary>He is away from where he set off, or on his way back there.</summary>
        public bool IsAway => Phase is ListenPhase.Approaching or ListenPhase.LookingAround or ListenPhase.WalkingBack;

        /// <summary>He heard a noise at <paramref name="point"/> standing at <paramref name="at"/>: he looks there (again).</summary>
        public void Hear(Vector3 point, Vector3 at)
        {
            if (!IsAway)
            {
                Origin = at;
            }

            Point = point;
            LookLeft = Walks ? m_Settings.HesitateSeconds : m_Settings.LookSeconds;
            Phase = ListenPhase.Looking;
        }

        /// <summary>He heard a noise at <paramref name="point"/> (a guard that stays where he is).</summary>
        public void Hear(Vector3 point)
        {
            Hear(point, Origin);
        }

        /// <summary>
        /// Advances the look by <paramref name="seconds"/>; the time only runs while he
        /// <paramref name="faces"/> the noise. Then he turns back (Returning), or sets off
        /// towards it if he Walks.
        /// </summary>
        public void Tick(float seconds, bool faces)
        {
            if (Phase == ListenPhase.LookingAround)
            {
                LookLeft -= Mathf.Max(0f, seconds);
                if (LookLeft <= 0f)
                {
                    LookLeft = 0f;
                    Phase = ListenPhase.WalkingBack;
                }

                return;
            }

            if (Phase != ListenPhase.Looking || !faces)
            {
                return;
            }

            LookLeft -= Mathf.Max(0f, seconds);
            if (LookLeft <= 0f)
            {
                LookLeft = 0f;
                Phase = Walks ? ListenPhase.Approaching : ListenPhase.Returning;
            }
        }

        /// <summary>He got as far as he goes (or found no way): he looks around there.</summary>
        public void Arrived()
        {
            if (Phase == ListenPhase.Approaching)
            {
                Phase = ListenPhase.LookingAround;
                LookLeft = m_Settings.LookAroundSeconds;
            }
        }

        /// <summary>He is back where he set off: he turns back to his routine.</summary>
        public void ReachedOrigin()
        {
            if (Phase == ListenPhase.WalkingBack)
            {
                Phase = ListenPhase.Returning;
            }
        }

        /// <summary>
        /// He stops listening while away (the day's duty pauses, a truce): no more looking, but
        /// he still walks back to where he set off.
        /// </summary>
        public void GoBack()
        {
            if (Phase is ListenPhase.Approaching or ListenPhase.LookingAround)
            {
                Phase = ListenPhase.WalkingBack;
            }
        }

        /// <summary>He is back where his routine has him look: the listening is over.</summary>
        public void Back()
        {
            if (Phase == ListenPhase.Returning)
            {
                Phase = ListenPhase.Idle;
            }
        }

        /// <summary>Called off (a chase begins, the night, an errand): his routine has him at once, wherever he is.</summary>
        public void Cancel()
        {
            Phase = ListenPhase.Idle;
            LookLeft = 0f;
        }
    }

    /**
     * A guard who hears a fight turns to look (#3577): the guard on his post in the voting room
     * (GuardPost) and the supervisor in the corridor (ElectionSupervisor), by day on duty. A
     * noise of the GameNoise bus within his hearing - shorter through a wall or a door, a ray
     * from his eye (GuardSight.LineBlocked) - turns him to it; he looks there a few seconds,
     * then back to where his routine has him look.
     *
     * Hearing alone costs nothing: but his view turns with him (GuardSight), so whatever he
     * sees while he looks counts as always - an attack in his view is a chase (#3539).
     *
     * A guard that walks over (WalksToNoise - the supervisor; a guard on a post only if his
     * post says so) then walks towards it along the NavMesh, below his own pace, at most WalkDistance and
     * never through a door (Doors.Door) - no other room, no closed door - and no closer than
     * StopShort; looks around there and walks back to where he set off, at his own pace. His
     * view goes with him, so whatever he sees on the way counts as always.
     *
     * The guard script owns the turning and the walking: it asks Steer every frame where it
     * would turn or move him itself, and leaves him to this while Steer says true. Added by
     * the guard scripts themselves (Apply); one per guard.
     */
    public class GuardHearing : MonoBehaviour
    {
        /// <summary>How high above a noise's point it is heard from, if the point lies on the floor.</summary>
        private const float MinNoiseHeight = 0.3f;

        /// <summary>A point of his way counts as reached this close (m).</summary>
        private const float Reach = 0.05f;

        private readonly List<Vector3> m_Way = new();
        private GuardHearingSettings m_Settings;
        private GuardListen m_Listen;
        private GuardSight m_Sight;
        private Func<bool> m_Listens;
        private ListenPhase m_WayFor = ListenPhase.Idle;
        private float m_LookAroundYaw;
        private bool m_WalksToNoise;

        public GuardHearingSettings Settings
        {
            get => m_Settings ??= new GuardHearingSettings();
            set
            {
                m_Settings = value;
                m_Listen = new GuardListen(Settings, m_WalksToNoise);
            }
        }

        /// <summary>His listening right now. Never null.</summary>
        public GuardListen Listen => m_Listen ??= new GuardListen(Settings, m_WalksToNoise);

        /// <summary>He walks over to a noise and looks around there, instead of only turning to it.</summary>
        public bool WalksToNoise
        {
            get => m_WalksToNoise;
            set
            {
                m_WalksToNoise = value;
                Listen.Walks = value;
            }
        }

        /// <summary>His normal walking pace (m/s): back at it, towards a noise at WalkSpeedFactor of it.</summary>
        public float WalkSpeed { get; set; } = GuardDaySettings.DefaultWalkSpeed;

        /// <summary>He is away from where he set off for a noise (or on his way back there).</summary>
        public bool IsAway => Listen.IsAway;

        /// <summary>The points he still walks to (towards the noise or back), for checks.</summary>
        public IReadOnlyList<Vector3> Way => m_Way;

        /// <summary>He looks at a noise, or turns back from one.</summary>
        public bool IsListening => Listen.Steers;

        /// <summary>How many noises he has heard (turned to) so far.</summary>
        public int Heard { get; private set; }

        /// <summary>
        /// The hearing on <paramref name="guard"/>, added if missing, with <paramref name="settings"/>.
        /// <paramref name="listens"/> says whether he listens right now (GuardHearingRules.Listens).
        /// </summary>
        public static GuardHearing Apply(Component guard, GuardHearingSettings settings, Func<bool> listens)
        {
            if (!guard.TryGetComponent(out GuardHearing hearing))
            {
                hearing = guard.gameObject.AddComponent<GuardHearing>();
            }

            hearing.Settings = settings;
            hearing.m_Listens = listens;
            hearing.m_Sight = guard.GetComponent<GuardSight>();
            return hearing;
        }

        /// <summary>
        /// One frame of turning and walking, asked by the guard script where it would turn or
        /// move him itself. True while the noise has him (he looks, walks over, looks around,
        /// walks back, or turns back to <paramref name="back"/>): then the script leaves him
        /// alone. Without <paramref name="back"/> the script turns him back itself, so it has
        /// him again as soon as he is back where he set off.
        /// </summary>
        public bool Steer(Quaternion? back, float seconds)
        {
            GuardListen listen = Listen;
            if (!listen.Steers)
            {
                return false;
            }

            if (!Listening())
            {
                // Away from his post he still walks back; at it the routine has him at once.
                if (listen.IsAway)
                {
                    listen.GoBack();
                }
                else
                {
                    listen.Cancel();
                    return false;
                }
            }

            float yaw = transform.eulerAngles.y;
            switch (listen.Phase)
            {
                case ListenPhase.Looking:
                {
                    float target = GuardHearingRules.YawTo(transform.position, listen.Point, yaw);
                    float turned = GuardHearingRules.TurnYaw(yaw, target, Settings.TurnSpeed, seconds);
                    transform.rotation = Quaternion.Euler(0f, turned, 0f);
                    listen.Tick(seconds, GuardHearingRules.Faces(turned, target));
                    return true;
                }

                case ListenPhase.Approaching:
                    if (m_WayFor != ListenPhase.Approaching)
                    {
                        PlanApproach(listen);
                    }

                    if (WalkAlong(WalkSpeed * Settings.WalkSpeedFactor, seconds))
                    {
                        listen.Arrived();
                        m_LookAroundYaw = transform.eulerAngles.y;
                    }

                    return true;

                case ListenPhase.LookingAround:
                {
                    float looked = Settings.LookAroundSeconds - listen.LookLeft;
                    float target = GuardHearingRules.LookAroundYaw(m_LookAroundYaw, Settings.LookAroundAngle, looked, Settings.LookAroundSeconds);
                    transform.rotation = Quaternion.Euler(0f, GuardHearingRules.TurnYaw(yaw, target, Settings.TurnSpeed, seconds), 0f);
                    listen.Tick(seconds, true);
                    return true;
                }

                case ListenPhase.WalkingBack:
                    if (m_WayFor != ListenPhase.WalkingBack)
                    {
                        m_Way.Clear();
                        m_Way.AddRange(NavMeshWay(transform.position, listen.Origin));
                        m_WayFor = ListenPhase.WalkingBack;
                    }

                    if (WalkAlong(WalkSpeed, seconds))
                    {
                        listen.ReachedOrigin();
                    }

                    return true;
            }

            // Returning: turn back to where his routine has him look.
            m_WayFor = ListenPhase.Idle;
            if (back == null)
            {
                listen.Back();
                return false;
            }

            float home = back.Value.eulerAngles.y;
            float step = GuardHearingRules.TurnYaw(yaw, home, Settings.TurnSpeed, seconds);
            transform.rotation = Quaternion.Euler(0f, step, 0f);
            if (Mathf.Abs(Mathf.DeltaAngle(step, home)) < 1f)
            {
                listen.Back();
            }

            return true;
        }

        /// <summary>
        /// Stops looking at once (a chase begins, an errand, the night) - also on his way to a
        /// noise or back: whatever calls this moves him from where he is.
        /// </summary>
        public void Cancel()
        {
            Listen.Cancel();
            m_Way.Clear();
            m_WayFor = ListenPhase.Idle;
        }

        /// <summary>
        /// Whether he hears a noise at <paramref name="point"/> of <paramref name="loudness"/>
        /// right now: within his reach, through a wall only the shorter one.
        /// </summary>
        public bool CanHear(Vector3 point, float loudness)
        {
            Vector3 heardAt = point;
            heardAt.y = Mathf.Max(heardAt.y, transform.position.y + MinNoiseHeight);
            Vector3 ear = m_Sight != null ? m_Sight.EyePosition : transform.position + Vector3.up * 1.55f;
            bool behindWall = m_Sight != null && m_Sight.LineBlocked(ear, heardAt);
            return GuardHearingRules.Hears(Settings, Vector3.Distance(ear, heardAt), loudness, behindWall);
        }

        private void OnEnable()
        {
            GameNoise.Made += OnNoise;
        }

        private void OnDisable()
        {
            GameNoise.Made -= OnNoise;
            Listen.Cancel();
        }

        private void OnNoise(Vector3 point, float loudness)
        {
            if (!Listening() || !CanHear(point, loudness))
            {
                return;
            }

            Heard++;
            Listen.Hear(point, transform.position);
            m_WayFor = ListenPhase.Idle;
        }

        private bool Listening()
        {
            return m_Listens == null || m_Listens();
        }

        // The way towards the noise: over the NavMesh, at most what is left of WalkDistance from
        // where he set off, not through a door, not too close (GuardHearingRules.ApproachPath).
        private void PlanApproach(GuardListen listen)
        {
            m_WayFor = ListenPhase.Approaching;
            m_Way.Clear();
            float gone = Flat(transform.position - listen.Origin).magnitude;
            List<Vector3> way = GuardHearingRules.ApproachPath(NavMeshWay(transform.position, listen.Point), listen.Point,
                Settings.WalkDistance - gone, Settings.StopShort, Doorways());
            for (int i = 1; i < way.Count; i++)
            {
                m_Way.Add(way[i]);
            }
        }

        /// <summary>One step along his way at <paramref name="speed"/>, facing where he goes; true once at its end.</summary>
        private bool WalkAlong(float speed, float seconds)
        {
            float step = Mathf.Max(0f, speed) * Mathf.Max(0f, seconds);
            while (m_Way.Count > 0)
            {
                Vector3 next = m_Way[0];
                next.y = transform.position.y;
                Vector3 to = next - transform.position;
                if (to.magnitude <= Mathf.Max(step, Reach))
                {
                    transform.position = next;
                    step -= to.magnitude;
                    m_Way.RemoveAt(0);
                    if (step <= 0f)
                    {
                        break;
                    }

                    continue;
                }

                transform.position += to.normalized * step;
                float yaw = transform.eulerAngles.y;
                float target = GuardHearingRules.YawTo(transform.position, next, yaw);
                transform.rotation = Quaternion.Euler(0f, GuardHearingRules.TurnYaw(yaw, target, Settings.TurnSpeed, seconds), 0f);
                return false;
            }

            return m_Way.Count == 0;
        }

        /// <summary>The corners of the way from <paramref name="from"/> to <paramref name="to"/> over the NavMesh, both included, up to <paramref name="to"/> itself; straight if there is none.</summary>
        private static List<Vector3> NavMeshWay(Vector3 from, Vector3 to)
        {
            var way = new List<Vector3> { from };
            Vector3 start = UnityEngine.AI.NavMesh.SamplePosition(from, out UnityEngine.AI.NavMeshHit a, 1.5f, UnityEngine.AI.NavMesh.AllAreas) ? a.position : from;
            Vector3 end = UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit b, 1.5f, UnityEngine.AI.NavMesh.AllAreas) ? b.position : to;
            var path = new UnityEngine.AI.NavMeshPath();
            if (UnityEngine.AI.NavMesh.CalculatePath(start, end, UnityEngine.AI.NavMesh.AllAreas, path) && path.corners.Length > 1)
            {
                for (int i = 1; i < path.corners.Length; i++)
                {
                    way.Add(path.corners[i]);
                }
            }

            // The last bit straight on: his post may lie off the NavMesh (behind a desk) - he
            // walked it the other way when he set off.
            if (Flat(way[way.Count - 1] - to).magnitude > Reach)
            {
                way.Add(to);
            }

            return way;
        }

        /// <summary>Every swing door of the level (Doors.Door) as a doorway he does not walk through.</summary>
        private static List<Doorway> Doorways()
        {
            var doorways = new List<Doorway>();
            foreach (Doors.Door door in FindObjectsByType<Doors.Door>(FindObjectsSortMode.None))
            {
                doorways.Add(new Doorway(door.transform.position, door.transform.forward, door.HalfWidth));
            }

            return doorways;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
