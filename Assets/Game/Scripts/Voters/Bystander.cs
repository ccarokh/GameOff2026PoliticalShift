using System;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * A figure that only stands about outside the polling station (#3554): campaigners,
     * the TV reporter and the camera operator, somebody waiting at the bus stop. Sizes the
     * look like a voter (VoterBodySize), gives it the humanoid avatar with the idle of the
     * voters (HumanLocomotion), and plays a short routine of gestures on HumanEmote over
     * and over: waving, talking into the microphone, filming, waiting impatiently. One that
     * Talks (the reporter) also holds the talking loop of the UAL on its upper body (#3556);
     * one that Sits sits on the bench it is placed in front of, quiet and chatting by turns,
     * and blocks that stretch of the bench for the player (Seat.Block); one that ChecksWatch
     * glances at its wristwatch every few seconds (CMU mocap).
     *
     * Sitting (#3611): the figure is placed where it stands before it sits down. It sits on the
     * nearest Seat within a metre - the bottom of its body on the seat's surface, its back
     * against the backrest, whatever its size (Seat.SitterSpot, measured on its own sitting
     * pose) - and not at all if there is none or the seat's surface is not known. Now and then
     * it moves (BystanderSitRules.PickFidget): another posture, a stretch, a look at its watch,
     * or it gets up, walks a few steps and sits down again. Not working (SetWorking false - a
     * WorkShift sends it home), it stands up first.
     *
     * Sits next to the CharacterAppearance; builds the look itself on Start (before the
     * appearance would roll its own, without avatar), so the avatar gets the final size.
     */
    [RequireComponent(typeof(CharacterAppearance))]
    public class Bystander : MonoBehaviour
    {
        [Serializable]
        public struct Gesture
        {
            public HandPose Hands;
            public BodyMotion Body;

            [Tooltip("How long the gesture is held (s).")]
            [Min(0.1f)]
            public float Seconds;
        }

        [SerializeField]
        private VoterBodySize m_BodySize = VoterBodySize.Default;

        [Tooltip("Played one after the other, then from the start again. Empty = only the idle.")]
        [SerializeField]
        private Gesture[] m_Routine = Array.Empty<Gesture>();

        [Tooltip("Talks all the time (#3556): the talking loop of the UAL on the upper body, under the gestures - e.g. the reporter.")]
        [SerializeField]
        private bool m_Talks;

        [Tooltip("Sits (#3556): Sitting_Idle and Sitting_Talking of the UAL by turns, on the bench it is placed on - and blocks that stretch of the bench's Seat, so the player never sits into it.")]
        [SerializeField]
        private bool m_Sits;

        [Tooltip("Looks at its watch now and then (#3556, CMU mocap) - e.g. somebody waiting for the bus.")]
        [SerializeField]
        private bool m_ChecksWatch;

        [Tooltip("Half the width (m) of the stretch of the bench it takes, from its middle.")]
        [SerializeField, Min(0f)]
        private float m_SitHalfWidth = 0.55f;

        [Tooltip("Speed of the gestures (1 = as voters do them).")]
        [SerializeField, Min(0.1f)]
        private float m_Tempo = 1f;

        private HumanEmote m_Emote;
        private HumanActions m_Actions;
        private float m_NextWatch;
        private bool m_Working = true;
        private PoliticalShift.Seating.Seat m_BlockedSeat;

        // Sitting (#3611).
        private enum SitStage { Standing, SittingDown, Sitting, StandingUp, Strolling }

        private PoliticalShift.Seating.Seat m_Seat;
        private bool m_CanSit;
        private SitStage m_Stage;
        private Vector3 m_StandPosition;
        private Quaternion m_StandRotation;
        private Vector3 m_SitPosition;
        private Quaternion m_SitRotation;
        private Vector3 m_MoveFromPosition;
        private Quaternion m_MoveFromRotation;
        private float m_MoveStarted;
        private float m_NextFidget;
        private float m_FidgetUntil = -1f;
        private float m_NextStroll;
        private readonly System.Collections.Generic.List<Vector3> m_StrollPath = new();
        private float m_StrollWaitUntil = -1f;
        private float[] m_Seconds;
        private float m_Started;
        private int m_Shown = -1;

        public CharacterAppearance Appearance { get; private set; }

        /// <summary>Raised after Rebuild gave it another look (#3566).</summary>
        public event Action Rebuilt;

        /// <summary>It does its routine (not paused to walk off, SetWorking).</summary>
        public bool IsWorking => m_Working;

        public VoterBodySize BodySize => m_BodySize;

        public Gesture[] Routine => m_Routine;

        /// <summary>
        /// The gesture of a routine with these <paramref name="seconds"/> per step that shows
        /// <paramref name="time"/> seconds after the start (it loops). -1 for an empty routine.
        /// </summary>
        public static int StepAt(float time, float[] seconds)
        {
            if (seconds == null || seconds.Length == 0)
                return -1;

            float total = 0f;
            foreach (float s in seconds)
                total += Mathf.Max(0.1f, s);

            float t = Mathf.Repeat(time, total);
            for (int i = 0; i < seconds.Length; i++)
            {
                t -= Mathf.Max(0.1f, seconds[i]);
                if (t < 0f)
                    return i;
            }

            return seconds.Length - 1;
        }

        public bool Sits => m_Sits;

        /// <summary>It has a seat to sit on (#3611) - one that Sits but finds none stands instead.</summary>
        public bool CanSit => m_CanSit;

        /// <summary>It sits on its seat right now (not getting up, walking about or down again).</summary>
        public bool IsSeated => m_Stage == SitStage.Sitting;

        /// <summary>It moves itself (#3611): sitting down, getting up or walking a few steps - whoever else moves it waits.</summary>
        public bool IsMovingItself => m_Stage == SitStage.SittingDown || m_Stage == SitStage.StandingUp || m_Stage == SitStage.Strolling;

        /// <summary>The seat it sits on (#3611), null if none.</summary>
        public PoliticalShift.Seating.Seat Seat => m_Seat;

        /// <summary>Where its root goes when it sits (#3611); its placed spot if it can't sit.</summary>
        public Vector3 SitPosition => m_CanSit ? m_SitPosition : m_StandPosition;

        public bool ChecksWatch => m_ChecksWatch;

        /// <summary>Seconds between two glances at the watch.</summary>
        public static readonly Vector2 WatchEverySeconds = new(7f, 14f);

        /// <summary>Seconds until the next glance at the watch, by <paramref name="roll"/> (0..1).</summary>
        public static float NextWatch(float roll) => Mathf.Lerp(WatchEverySeconds.x, WatchEverySeconds.y, Mathf.Clamp01(roll));

        /// <summary>How far to each side of it the bench it sits on is taken (Seat.Block).</summary>
        public float SitHalfWidth => m_SitHalfWidth;

        /// <summary>The Seat whose bench it blocks while it sits there, null if none.</summary>
        public PoliticalShift.Seating.Seat BlockedSeat => m_BlockedSeat;

        /// <summary>The nearest Seat within a metre of where it stands (the bench it sits on), null if none.</summary>
        private PoliticalShift.Seating.Seat FindSeat()
        {
            PoliticalShift.Seating.Seat nearest = null;
            float best = 1f;
            foreach (PoliticalShift.Seating.Seat seat in FindObjectsByType<PoliticalShift.Seating.Seat>(FindObjectsSortMode.None))
            {
                float distance = Vector3.Distance(seat.transform.position, transform.position);
                foreach (Collider c in seat.GetComponentsInChildren<Collider>())
                {
                    distance = Mathf.Min(distance, Vector3.Distance(c.ClosestPoint(transform.position), transform.position));
                }

                if (distance < best)
                {
                    best = distance;
                    nearest = seat;
                }
            }

            return nearest;
        }

        /// <summary>Blocks its stretch of its seat for the player (#3556) - or frees it again.</summary>
        private void BlockSeat(bool block)
        {
            if (block && m_Seat != null && m_BlockedSeat == null)
            {
                m_Seat.Block(transform, m_SitHalfWidth);
                m_BlockedSeat = m_Seat;
            }
            else if (!block && m_BlockedSeat != null)
            {
                m_BlockedSeat.Unblock(transform);
                m_BlockedSeat = null;
            }
        }

        private void OnDestroy()
        {
            if (m_BlockedSeat != null)
            {
                m_BlockedSeat.Unblock(transform);
            }
        }

        private void Start()
        {
            Appearance = GetComponent<CharacterAppearance>();
            if (Appearance.Catalog == null)
            {
                Debug.LogError($"{nameof(Bystander)} on {name}: the {nameof(CharacterAppearance)} has no catalog.", this);
                enabled = false;
                return;
            }

            if (transform.Find("Visual") == null)
                Appearance.Generate(Appearance.Seed);

            // Where the scene placed it: where it stands before it sits down (#3611).
            m_StandPosition = transform.position;
            m_StandRotation = transform.rotation;
            SetUpLook();

            m_Seconds = new float[m_Routine.Length];
            for (int i = 0; i < m_Routine.Length; i++)
                m_Seconds[i] = m_Routine[i].Seconds / m_Tempo;

            // Not all figures in step: each one starts somewhere else in its routine.
            m_Started = Time.time - Mathf.Abs(Appearance.Seed % 97) * 0.13f;
        }

        /// <summary>
        /// Another person in this place (#3566, WorkShift): the look of <paramref name="seed"/>,
        /// sized and animated like the first one; the routine starts afresh. Raises Rebuilt.
        /// </summary>
        public void Rebuild(int seed)
        {
            if (Appearance == null || Appearance.Catalog == null)
                return;

            // The old look goes at the end of the frame: out of the way at once, so only the new one is found.
            Transform old = transform.Find("Visual");
            if (old != null)
            {
                old.name = "Visual (old)";
                old.gameObject.SetActive(false);
            }

            Appearance.Generate(seed);
            SetUpLook();
            m_Shown = -1;
            m_Started = Time.time - Mathf.Abs(seed % 97) * 0.13f;
            Rebuilt?.Invoke();
        }

        /// <summary>
        /// Stops the routine and stands relaxed (false), e.g. to walk off (#3566), or carries on
        /// with it (true) - the talking loop too.
        /// </summary>
        public void SetWorking(bool working)
        {
            if (m_Working == working)
                return;

            m_Working = working;
            m_Shown = -1;
            if (m_Emote != null && !working)
                m_Emote.Show(HandPose.Relaxed, BodyMotion.Breathe);
            if (m_Actions != null && m_Talks)
                m_Actions.SetLoop(working ? HumanActions.TalkState : null);

            // One that sits (#3611): up from the bench before it goes, down onto it when it is back.
            if (m_Sits && m_CanSit)
            {
                Transform visual = transform.Find("Visual");
                bool seen = visual != null && visual.gameObject.activeInHierarchy;
                if (working)
                {
                    SitDown(!seen);
                }
                else
                {
                    StandUp(!seen);
                    BlockSeat(false);
                }
            }
        }

        /// <summary>Its look after Generate: voter size, avatar, the loops of the routine.</summary>
        private void SetUpLook()
        {
            VoterNpc.FitBody(transform, Appearance, Appearance.Catalog, m_BodySize);
            Appearance.BuildAvatar();

            Transform visual = transform.Find("Visual");
            m_Emote = visual != null ? visual.GetComponent<HumanEmote>() : null;
            if (visual != null && visual.TryGetComponent(out HumanActions actions))
            {
                m_Actions = actions;
                if (m_Talks)
                {
                    actions.SetLoop(HumanActions.TalkState);
                }

                if (m_ChecksWatch)
                {
                    m_NextWatch = Time.time + NextWatch(UnityEngine.Random.value);
                }

                if (m_Sits)
                {
                    m_CanSit = PrepareSitting(visual, actions);
                    if (!m_CanSit)
                    {
                        Debug.LogWarning($"{nameof(Bystander)} {name}: no seat to sit on within a metre (or its height is not set) - it stands (#3611).", this);
                    }
                    else if (m_Working || m_Stage == SitStage.Sitting)
                    {
                        SitDown(true);
                    }
                }
            }
        }

        /// <summary>
        /// Finds its seat and works out where its root goes to sit on it (#3611): its sitting pose
        /// is evaluated once, and the bottom of its body - HumanRig.HipsAboveBottom under its
        /// hips - goes onto the seat's surface, its back against the backrest. False without a
        /// seat; then it stands.
        /// </summary>
        private bool PrepareSitting(Transform visual, HumanActions actions)
        {
            m_Seat = m_Seat != null ? m_Seat : FindSeat();
            Animator animator = visual.GetComponent<Animator>();
            if (m_Seat == null || animator == null || !animator.isHuman || animator.GetBoneTransform(HumanBodyBones.Hips) == null)
            {
                return false;
            }

            float radius = HumanMeshBuilder.Radius * Mathf.Max(visual.lossyScale.x, visual.lossyScale.z);
            if (!m_Seat.SitterSpot(m_StandPosition, radius, out Vector3 contact, out Quaternion facing))
            {
                return false;
            }

            // The sitting pose once, at once, to measure where its hips are in it. Out of sight
            // (as it mostly is when the level starts) the animator writes no bones, so it
            // animates for this one evaluation.
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            AnimatorCullingMode culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            transform.SetPositionAndRotation(m_StandPosition, facing);
            animator.Play(HumanActions.SitIdleState, 0, 0f);
            animator.Update(0f);
            Vector3 hips = Quaternion.Inverse(facing) * (animator.GetBoneTransform(HumanBodyBones.Hips).position - m_StandPosition);
            if (actions.Sitting == null)
            {
                animator.Play(HumanActions.LocomotionState, 0, 0f);
                animator.Update(0f);
            }

            animator.cullingMode = culling;
            transform.SetPositionAndRotation(position, rotation);
            float hipsAboveBottom = HumanRig.HipsAboveBottom * visual.lossyScale.y;
            m_SitRotation = facing;
            m_SitPosition = contact - facing * new Vector3(hips.x, 0f, hips.z);
            m_SitPosition.y = PoliticalShift.Seating.SeatRules.SitterRootHeight(contact.y, hips.y, hipsAboveBottom);
            return true;
        }

        /// <summary>Down onto its seat: at once (out of sight, at the start), or moving there while the pose changes.</summary>
        private void SitDown(bool instant)
        {
            if (!m_CanSit || m_Actions == null)
                return;

            m_StrollPath.Clear();
            m_Actions.SetSitting(HumanActions.SitIdleState);
            BlockSeat(true);
            m_NextFidget = Time.time + BystanderSitRules.NextFidget(UnityEngine.Random.value);
            m_NextStroll = Time.time + BystanderSitRules.NextStroll(UnityEngine.Random.value);
            if (instant)
            {
                transform.SetPositionAndRotation(m_SitPosition, m_SitRotation);
                m_Stage = SitStage.Sitting;
                return;
            }

            BeginMove(SitStage.SittingDown);
        }

        /// <summary>Up from its seat onto its feet where it stood: at once, or moving there while the pose changes.</summary>
        private void StandUp(bool instant)
        {
            if (m_Actions == null || m_Stage == SitStage.Standing)
                return;

            EndFidget();
            m_StrollPath.Clear();
            m_Actions.SetSitting(null);
            if (instant || m_Stage == SitStage.Strolling)
            {
                // Walking about it is on its feet already - wherever it is, that is where it goes from.
                if (instant)
                    transform.SetPositionAndRotation(m_StandPosition, m_StandRotation);
                m_Stage = SitStage.Standing;
                return;
            }

            BeginMove(SitStage.StandingUp);
        }

        private void BeginMove(SitStage stage)
        {
            m_Stage = stage;
            m_MoveStarted = Time.time;
            m_MoveFromPosition = transform.position;
            m_MoveFromRotation = transform.rotation;
        }

        /// <summary>Sitting down or getting up: the root slides between its spot and the seat as the pose changes.</summary>
        private void UpdateMove()
        {
            float t = BystanderSitRules.MoveShare(Time.time - m_MoveStarted);
            bool down = m_Stage == SitStage.SittingDown;
            Vector3 toPosition = down ? m_SitPosition : m_StandPosition;
            Quaternion toRotation = down ? m_SitRotation : m_StandRotation;
            transform.SetPositionAndRotation(Vector3.Lerp(m_MoveFromPosition, toPosition, t), Quaternion.Slerp(m_MoveFromRotation, toRotation, t));
            if (t < 1f)
                return;

            if (down)
                m_Stage = SitStage.Sitting;
            else if (m_StrollPath.Count > 0 && m_Working)
                m_Stage = SitStage.Strolling;
            else
                m_Stage = SitStage.Standing;
        }

        /// <summary>Sitting: now and then another posture, a stretch, a look at the watch, or up for a few steps.</summary>
        private void UpdateFidgets()
        {
            if (m_FidgetUntil >= 0f && Time.time >= m_FidgetUntil)
                EndFidget();

            if (Time.time < m_NextFidget || m_FidgetUntil >= 0f)
                return;

            m_NextFidget = Time.time + BystanderSitRules.NextFidget(UnityEngine.Random.value);
            bool mayStroll = Time.time >= m_NextStroll;
            switch (BystanderSitRules.PickFidget(UnityEngine.Random.value, mayStroll, m_Routine.Length == 0 && m_Emote != null))
            {
                case SitFidget.Posture:
                    m_Actions.SetSitting(BystanderSitRules.Next(m_Actions.Sitting));
                    break;
                case SitFidget.Stretch:
                    m_Emote.Show(HandPose.Relaxed, BodyMotion.Stretch);
                    m_FidgetUntil = Time.time + BystanderSitRules.StretchSeconds;
                    break;
                case SitFidget.Watch:
                    m_Actions.PlayAction(HumanActions.LookAtWatchState, HumanActions.LookAtWatchSeconds, 0.3f);
                    break;
                case SitFidget.Stroll:
                    m_NextStroll = Time.time + BystanderSitRules.NextStroll(UnityEngine.Random.value);
                    if (PlanStroll())
                    {
                        m_Actions.SetSitting(null);
                        BeginMove(SitStage.StandingUp);
                    }

                    break;
            }
        }

        private void EndFidget()
        {
            if (m_FidgetUntil < 0f)
                return;

            m_FidgetUntil = -1f;
            if (m_Emote != null && m_Routine.Length == 0)
                m_Emote.Show(HandPose.Relaxed, BodyMotion.Breathe);
        }

        /// <summary>A few steps away from its spot and back, where nothing is in the way; false if there is no room.</summary>
        private bool PlanStroll()
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float angle = Mathf.Lerp(-BystanderSitRules.StrollAngle, BystanderSitRules.StrollAngle, UnityEngine.Random.value);
                float distance = Mathf.Lerp(BystanderSitRules.StrollDistance.x, BystanderSitRules.StrollDistance.y, UnityEngine.Random.value);
                Vector3 direction = m_StandRotation * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                if (Blocked(m_StandPosition, direction, distance))
                    continue;

                m_StrollPath.Clear();
                m_StrollPath.Add(m_StandPosition + direction * distance);
                m_StrollPath.Add(m_StandPosition);
                m_StrollWaitUntil = -1f;
                return true;
            }

            return false;
        }

        private bool Blocked(Vector3 from, Vector3 direction, float distance)
        {
            foreach (RaycastHit hit in Physics.SphereCastAll(from + Vector3.up * 0.9f, BystanderSitRules.StrollClearance, direction,
                         distance + BystanderSitRules.StrollClearance, ~0, QueryTriggerInteraction.Ignore))
            {
                // Its own bench is right behind its spot - only what lies ahead counts.
                Transform other = hit.collider.transform;
                if (!other.IsChildOf(transform) && (m_Seat == null || !other.IsChildOf(m_Seat.transform)))
                    return true;
            }

            return false;
        }

        /// <summary>Walking a few steps (#3611): out, a pause - maybe a look at the watch - back, turn round, sit down.</summary>
        private void UpdateStroll()
        {
            if (m_StrollPath.Count == 0)
            {
                // Back at its spot: turn to face the way it sits, then down.
                transform.rotation = Quaternion.RotateTowards(transform.rotation, m_StandRotation, BystanderSitRules.TurnDegreesPerSecond * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, m_StandRotation) < 2f)
                    SitDown(false);
                return;
            }

            if (m_StrollWaitUntil >= 0f)
            {
                if (Time.time < m_StrollWaitUntil)
                    return;
                m_StrollWaitUntil = -1f;
            }

            Vector3 target = m_StrollPath[0];
            Vector3 to = target - transform.position;
            to.y = 0f;
            float step = BystanderSitRules.StrollSpeed * Time.deltaTime;
            if (to.sqrMagnitude > 1e-4f)
            {
                Quaternion look = Quaternion.LookRotation(to, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, BystanderSitRules.TurnDegreesPerSecond * Time.deltaTime);

                // Turn first, then walk.
                if (Quaternion.Angle(transform.rotation, look) > 30f)
                    return;
            }

            if (to.magnitude <= step)
            {
                transform.position = new Vector3(target.x, m_StandPosition.y, target.z);
                m_StrollPath.RemoveAt(0);
                if (m_StrollPath.Count == 1)
                {
                    // Out there: a moment's pause, now and then with a look at the watch.
                    m_StrollWaitUntil = Time.time + BystanderSitRules.StrollPause(UnityEngine.Random.value);
                    if (m_Actions != null && UnityEngine.Random.value < 0.5f)
                        m_Actions.PlayAction(HumanActions.LookAtWatchState, HumanActions.LookAtWatchSeconds, 0.3f);
                }

                return;
            }

            transform.position += to.normalized * step;
        }

        private void Update()
        {
            // Sitting down and getting up run on also when it stops working (#3611): it gets up to go.
            if (m_Stage == SitStage.SittingDown || m_Stage == SitStage.StandingUp)
                UpdateMove();

            if (!m_Working)
                return;

            // Sitting (#3611): a posture, a stretch, the watch, a few steps now and then.
            if (m_Sits && m_Actions != null && m_Stage == SitStage.Sitting)
                UpdateFidgets();
            else if (m_Stage == SitStage.Strolling)
                UpdateStroll();

            // Waiting: a glance at the watch now and then; the gestures pause for it (HumanEmote).
            if (m_ChecksWatch && m_Actions != null && Time.time >= m_NextWatch)
            {
                m_NextWatch = Time.time + HumanActions.LookAtWatchSeconds + NextWatch(UnityEngine.Random.value);
                m_Actions.PlayAction(HumanActions.LookAtWatchState, HumanActions.LookAtWatchSeconds, 0.3f);
            }

            if (m_Emote == null || m_Seconds == null || m_Seconds.Length == 0)
                return;

            int step = StepAt(Time.time - m_Started, m_Seconds);
            if (step == m_Shown)
                return;

            m_Shown = step;
            m_Emote.Show(m_Routine[step].Hands, m_Routine[step].Body);
        }
    }

    /// <summary>What a sitting figure does now and then (#3611).</summary>
    public enum SitFidget { Posture, Stretch, Watch, Stroll }

    /// <summary>
    /// A sitting figure's pose (#3556): quiet and chatting by turns, every few seconds. And how
    /// it moves now and then (#3611): at random moments, so it never looks mechanical, another
    /// posture, a stretch, a look at the watch - and more rarely it gets up and walks a few steps.
    /// </summary>
    public static class BystanderSitRules
    {
        /// <summary>Seconds between two things it does while sitting.</summary>
        public static readonly Vector2 FidgetSeconds = new(4f, 12f);

        /// <summary>Seconds at least between two walks - it gets up now and then, not all the time.</summary>
        public static readonly Vector2 StrollEverySeconds = new(35f, 90f);

        /// <summary>How far (m) a walk goes from its spot.</summary>
        public static readonly Vector2 StrollDistance = new(1.2f, 2.6f);

        /// <summary>How far (deg) to either side of straight ahead a walk may go.</summary>
        public const float StrollAngle = 50f;

        /// <summary>Free room (m) a walk needs to either side - a body's half width and a little.</summary>
        public const float StrollClearance = 0.4f;

        /// <summary>Walking speed (m/s) of a walk.</summary>
        public const float StrollSpeed = 1f;

        /// <summary>Turning speed (deg/s) on a walk.</summary>
        public const float TurnDegreesPerSecond = 220f;

        /// <summary>Seconds it pauses at the far end of a walk.</summary>
        public static readonly Vector2 StrollPauseSeconds = new(1f, 3.5f);

        /// <summary>Seconds a stretch lasts.</summary>
        public const float StretchSeconds = 2.5f;

        /// <summary>Seconds sitting down or getting up takes (the root slides while the pose fades).</summary>
        public const float MoveSeconds = 0.6f;

        public static float NextFidget(float roll) => Mathf.Lerp(FidgetSeconds.x, FidgetSeconds.y, Mathf.Clamp01(roll));

        public static float NextStroll(float roll) => Mathf.Lerp(StrollEverySeconds.x, StrollEverySeconds.y, Mathf.Clamp01(roll));

        public static float StrollPause(float roll) => Mathf.Lerp(StrollPauseSeconds.x, StrollPauseSeconds.y, Mathf.Clamp01(roll));

        /// <summary>How far (0..1, eased) sitting down or getting up has got after <paramref name="seconds"/>.</summary>
        public static float MoveShare(float seconds) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(seconds / MoveSeconds));

        /// <summary>
        /// What it does next by <paramref name="roll"/> (0..1): mostly another posture, sometimes a
        /// stretch (only <paramref name="mayStretch"/> - nothing else uses its upper body) or a look
        /// at the watch, and a walk only when <paramref name="mayStroll"/> (it has sat a while).
        /// </summary>
        public static SitFidget PickFidget(float roll, bool mayStroll, bool mayStretch)
        {
            roll = Mathf.Clamp01(roll);
            if (mayStroll && roll >= 0.75f)
                return SitFidget.Stroll;
            if (roll >= 0.55f)
                return SitFidget.Watch;
            if (mayStretch && roll >= 0.4f)
                return SitFidget.Stretch;
            return SitFidget.Posture;
        }

        public static readonly Vector2 ChangeSeconds = new(5f, 11f);

        /// <summary>The other pose: from quiet to chatting and back (null = sit quietly).</summary>
        public static string Next(string current) => current == HumanActions.SitIdleState ? HumanActions.SitTalkState : HumanActions.SitIdleState;

        /// <summary>Seconds until the next change, by <paramref name="roll"/> (0..1).</summary>
        public static float NextChange(float roll) => Mathf.Lerp(ChangeSeconds.x, ChangeSeconds.y, Mathf.Clamp01(roll));
    }
}
