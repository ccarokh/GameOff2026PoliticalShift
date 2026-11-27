using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * The actions of a humanoid capsule character on top of its walk (#3496):
     * - PlayStagger: hit - the upper body flinches (Hit_Chest or Hit_Head, slowed down,
     *   the arms fly up to keep the balance) while the legs stumble a few steps backwards
     *   (the walk played backwards). Moving the body is up to the caller (NavMeshAgent.Move).
     * - PlayPush: both arms thrust forward at shoulder height (inverse kinematics over the
     *   lean of Push_Loop) and back again.
     * - SetVoting: the hands work on something in front of the belly (the ballot) - the
     *   right one writes in small circles (inverse kinematics over Interact).
     * - SetLoop: an upper-body loop held for as long as wanted (#3556) - talking (Talk), a
     *   pistol held low or aimed (PistolIdle, PistolAim). It is no action: hits, pushes and
     *   voting play over it and it comes back after them, and the gestures of HumanEmote stay.
     * - PlayAction: a one-off upper-body action for a given time (#3556) - a pistol shot, a
     *   reload, a jab or a cross, reaching for something on a table; then back to the loop.
     * - SetSitting: the whole body sits (#3556, SitIdle or SitTalk on the base layer) until
     *   it is set back to null - for a figure placed on a bench; the walk is off meanwhile.
     * - HoldWithBothHands: both hands grab a handle (inverse kinematics) and go wherever it
     *   goes - the right hand on top, the left one below it. The bat of a defiant voter
     *   keeps its own rhythm and wind-up; the arms follow it. What closes round the handle
     *   is the mitten, which sits HumanRig.MittenOffset beyond the wrist: each hand is
     *   turned to point from its shoulder to the handle, and the wrist goes that far short of
     *   it. The grip has its own two-bone solver after the animation (LateUpdate): Mecanim's
     *   hand IK misses on these scaled figures by 10-30 cm (measured).
     *
     * Hit, push and voting play on the controller's upper-body layer "Actions" (an avatar
     * mask without the legs), which only fades in while one of them runs; the stumbling
     * steps are the base layer's "Stumble" state. All clips are CC0 by Quaternius (UAL).
     * Sits next to the Animator on "Visual"; CharacterAppearance.BuildAvatar adds it when
     * the catalog has a controller.
     */
    [RequireComponent(typeof(Animator))]
    public class HumanActions : MonoBehaviour
    {
        public const string ActionsLayer = "Actions";
        public const string EmptyState = "Empty";
        public const string HitState = "Hit";
        public const string HitHeadState = "HitHead";
        public const string VoteState = "Vote";
        public const string PushState = "Push";
        public const string LocomotionState = "Locomotion";
        public const string StumbleState = "Stumble";

        /// <summary>Talking, gesturing a little (Idle_Talking_Loop, #3556) - a loop for SetLoop.</summary>
        public const string TalkState = "Talk";

        /// <summary>A pistol held low in the right hand (Pistol_Idle_Loop, #3556) - a loop for SetLoop.</summary>
        public const string PistolIdleState = "PistolIdle";

        /// <summary>A pistol aimed straight ahead (Pistol_Aim_Neutral, #3556) - a loop for SetLoop.</summary>
        public const string PistolAimState = "PistolAim";

        /// <summary>One pistol shot with its recoil (Pistol_Shoot, #3556) - an action for PlayAction.</summary>
        public const string PistolShootState = "PistolShoot";

        /// <summary>Reloading a pistol (Pistol_Reload, #3556) - an action for PlayAction.</summary>
        public const string PistolReloadState = "PistolReload";

        /// <summary>A jab with the left fist (Punch_Jab, #3556) - an action for PlayAction.</summary>
        public const string PunchJabState = "PunchJab";

        /// <summary>A cross with the right fist (Punch_Cross, #3556) - an action for PlayAction.</summary>
        public const string PunchCrossState = "PunchCross";

        /// <summary>Reaching down to a table and up again (PickUp_Table, #3556) - an action for PlayAction.</summary>
        public const string PickUpState = "PickUp";

        /// <summary>Sitting still (Sitting_Idle_Loop, #3556) - a whole-body pose for SetSitting, on the base layer.</summary>
        public const string SitIdleState = "SitIdle";

        /// <summary>Sitting and talking (Sitting_Talking_Loop, #3556) - a whole-body pose for SetSitting.</summary>
        public const string SitTalkState = "SitTalk";

        /// <summary>A glance at the wristwatch (CMU mocap 137_28, #3556) - an action for PlayAction.</summary>
        public const string LookAtWatchState = "LookAtWatch";

        /// <summary>How long the glance takes (s): the length of its clip.</summary>
        public const float LookAtWatchSeconds = 1.9f;

        /// <summary>Waving with the right hand (CMU mocap 143_25, mirrored, #3556) - a loop for SetGesture.</summary>
        public const string WaveState = "Wave";

        /// <summary>The left hand holds a handle this far below the right one (m, along its up axis).</summary>
        public const float SecondHandOffset = 0.12f;

        const float FadeSpeed = 8f;
        const float GripFadeSpeed = 10f;
        const float VoteFadeSpeed = 3f;

        // The ballot lies this far in front of each shoulder (share of the arm's reach), this
        // far down (m) and this far in towards the middle (m); the pen circles this wide (m).
        const float BallotReach = 0.75f;
        const float BallotDown = 0.25f;
        const float BallotInwards = 0.12f;
        const float PenCircle = 0.03f;
        const float PenTurnsPerSecond = 1.5f;

        // Holding the bat, the elbows bend down, this much out and this much back (hint, Visual space).
        const float ElbowOut = 0.6f;
        const float ElbowBack = 0.3f;

        Animator m_Animator;
        int m_Layer = -1;
        float m_LayerWeight;
        float m_ActUntil = -1f;
        float m_StumbleUntil = -1f;
        bool m_Voting;
        string m_Playing = EmptyState;
        Transform m_Handle;
        Transform m_RightGrip;
        Transform m_LeftGrip;
        bool m_RightHandOnly;
        Vector3 m_ElbowHint = DefaultElbowHint;
        float m_GripWeight;
        float m_PushStart = -1f;
        float m_PushSeconds;
        float m_VoteWeight;
        string m_Loop;
        string m_Gesture;
        string m_Sitting;

        /// <summary>True while a hit, a push or the voting loop shows on the upper body.</summary>
        public bool IsActing => m_Voting || Time.time < m_ActUntil;

        /// <summary>The upper-body loop held right now (e.g. TalkState), null = none. Not counted as acting.</summary>
        public string Loop => m_Loop;

        /// <summary>The gesture held over the loop right now (e.g. WaveState), null = none. Not counted as acting.</summary>
        public string Gesture => m_Gesture;

        /// <summary>What the upper body shows between actions: the gesture, else the loop (null = nothing).</summary>
        public string Held => m_Gesture ?? m_Loop;

        /// <summary>True while the legs stumble after a hit.</summary>
        public bool IsStumbling => Time.time < m_StumbleUntil;

        /// <summary>The handle both hands hold, null = none.</summary>
        public Transform Handle => m_Handle;

        /// <summary>Both hands hold something: a handle (HoldWithBothHands) or two grips (HoldBetweenHands).</summary>
        public bool IsHolding => m_Handle != null || (m_RightGrip != null && (m_LeftGrip != null || m_RightHandOnly));

        /// <summary>Only the right hand holds something (HoldInRightHand); the left arm keeps its animation.</summary>
        public bool HoldsInRightHandOnly => m_Handle == null && m_RightHandOnly && m_RightGrip != null;

        /// <summary>
        /// How far a hand reaches from its shoulder (m, world): upper arm plus forearm, on the
        /// shortest axis of the look's scaling; 0 without a skeleton.
        /// </summary>
        public float ArmLength
        {
            get
            {
                Animator animator = m_Animator != null ? m_Animator : GetComponent<Animator>();
                Transform upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (upper == null || lower == null || hand == null)
                    return 0f;
                // In Visual space the skeleton is unscaled; the look's scaling stretches it.
                float length = Vector3.Distance(Local(upper), Local(lower)) + Vector3.Distance(Local(lower), Local(hand));
                Vector3 scale = transform.lossyScale;
                return length * Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            }
        }

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
        }

        /// <summary>
        /// Staggers for <paramref name="seconds"/> after a hit: the upper body flinches, the
        /// legs stumble backwards. <paramref name="toTheHead"/> picks the flinch of a hit to the head.
        /// </summary>
        public void PlayStagger(float seconds, bool toTheHead)
        {
            m_ActUntil = Time.time + seconds;
            m_StumbleUntil = Time.time + seconds;
            Play(toTheHead ? HitHeadState : HitState, 0.05f);
            if (!CanAnimate())
                return;
            if (m_Animator.GetCurrentAnimatorStateInfo(0).IsName(StumbleState))
                m_Animator.Play(StumbleState, 0, 0f);
            else
                m_Animator.CrossFadeInFixedTime(StumbleState, 0.1f, 0);
        }

        /// <summary>Both arms shove forward for <paramref name="seconds"/>.</summary>
        public void PlayPush(float seconds)
        {
            m_ActUntil = Mathf.Max(m_ActUntil, Time.time + seconds);
            m_PushStart = Time.time;
            m_PushSeconds = Mathf.Max(0.05f, seconds);
            Play(PushState, 0.06f);
        }

        /// <summary>
        /// How far the arms are out in a push <paramref name="elapsed"/> seconds after it
        /// began: out fast, then back - 0 before, at the start and from the end on.
        /// </summary>
        public static float PushWeight(float elapsed, float seconds)
        {
            if (seconds <= 0f || elapsed <= 0f || elapsed >= seconds)
                return 0f;
            float t = elapsed / seconds;
            // Out in the first third, held, back in the last third.
            return Mathf.Clamp01(Mathf.Min(t * 3f, (1f - t) * 3f));
        }

        /// <summary>The sitting pose shown (SitIdleState, SitTalkState), null while standing.</summary>
        public string Sitting => m_Sitting;

        /// <summary>
        /// Sits in <paramref name="state"/> (SitIdleState or SitTalkState) - the whole body, on the
        /// base layer - or stands again with null. A figure that sits does not walk.
        /// </summary>
        public void SetSitting(string state)
        {
            if (state == m_Sitting)
                return;
            m_Sitting = state;
            if (!CanAnimate())
                return;
            m_Animator.CrossFadeInFixedTime(state ?? LocomotionState, 0.4f, 0);
        }

        /// <summary>
        /// Holds the upper-body loop <paramref name="state"/> (e.g. TalkState) until it is changed;
        /// null ends it. Actions and voting play over it; it comes back after them.
        /// </summary>
        public void SetLoop(string state)
        {
            if (state == m_Loop)
                return;
            m_Loop = state;
            if (!m_Voting && Time.time >= m_ActUntil && m_Gesture == null)
                Play(state ?? EmptyState, 0.25f);
        }

        /// <summary>
        /// Holds the upper-body gesture <paramref name="state"/> (e.g. WaveState, from HumanEmote)
        /// over the loop until it is changed; null ends it and the loop comes back. Actions and
        /// voting play over it.
        /// </summary>
        public void SetGesture(string state)
        {
            if (state == m_Gesture)
                return;
            m_Gesture = state;
            if (!m_Voting && Time.time >= m_ActUntil)
                Play(Held ?? EmptyState, 0.25f);
        }

        /// <summary>The controller has the upper-body state <paramref name="state"/> (other controllers may lack the newer ones).</summary>
        public bool HasActionState(string state)
        {
            if (m_Animator == null)
                TryGetComponent(out m_Animator);
            if (!CanAnimate())
                return false;
            if (m_Layer < 0)
                m_Layer = m_Animator.GetLayerIndex(ActionsLayer);
            return m_Layer >= 0 && m_Animator.HasState(m_Layer, Animator.StringToHash(state));
        }

        /// <summary>Plays the upper-body action <paramref name="state"/> (e.g. PistolShootState) for <paramref name="seconds"/>, then back to the loop.</summary>
        public void PlayAction(string state, float seconds, float fade = 0.08f)
        {
            m_ActUntil = Mathf.Max(m_ActUntil, Time.time + Mathf.Max(0.05f, seconds));
            Play(state, fade);
        }

        /// <summary>Starts or ends the voting loop.</summary>
        public void SetVoting(bool voting)
        {
            m_Voting = voting;
            if (voting && Time.time >= m_ActUntil)
                Play(VoteState, 0.2f);
        }

        /// <summary>Both hands grab <paramref name="handle"/> (its position and up axis); null lets go.</summary>
        public void HoldWithBothHands(Transform handle)
        {
            m_Handle = handle;
        }

        /// <summary>
        /// Only the right hand takes <paramref name="grip"/> (#3579), e.g. the player's weapon in
        /// the mirror figure's hand: the mitten on it, the elbow down and out; the left arm
        /// keeps its animation. Null lets go. A handle (HoldWithBothHands) comes first.
        /// </summary>
        public void HoldInRightHand(Transform grip)
        {
            m_RightGrip = grip;
            m_LeftGrip = null;
            m_RightHandOnly = grip != null;
            m_ElbowHint = DefaultElbowHint;
        }

        /// <summary>
        /// Puts the hands on what they hold now, as after every animation (LateUpdate) - for an
        /// owner that moved the figure or the grip after that (#3579). Nothing while they hold nothing.
        /// </summary>
        public void HoldNow()
        {
            LateUpdate();
        }

        /// <summary>
        /// Each hand takes its own grip (#3564), e.g. the two sides of a box carried in front of
        /// the body; null for either lets go. A handle (HoldWithBothHands) comes first.
        /// </summary>
        public void HoldBetweenHands(Transform right, Transform left)
        {
            HoldBetweenHands(right, left, DefaultElbowHint);
        }

        /// <summary>
        /// As HoldBetweenHands, with the elbows bending towards <paramref name="rightElbowHint"/>
        /// (the right arm's, in Visual space; the left one mirrored) - e.g. out to the sides for
        /// hands working on a table as high as the shoulders (#3564), where the default (down)
        /// would fold each arm into a V.
        /// </summary>
        public void HoldBetweenHands(Transform right, Transform left, Vector3 rightElbowHint)
        {
            m_RightGrip = right;
            m_LeftGrip = left;
            m_RightHandOnly = false;
            m_ElbowHint = rightElbowHint;
        }

        /// <summary>Where the elbows bend while the hands hold something: down, a little out and back (the right arm's).</summary>
        public static readonly Vector3 DefaultElbowHint = new(ElbowOut, -1f, -ElbowBack);

        /// <summary>The hint for <paramref name="side"/> (+1 right, -1 left): the right arm's, mirrored for the left.</summary>
        public static Vector3 ElbowHintFor(Vector3 rightHint, float side) => new(rightHint.x * side, rightHint.y, rightHint.z);

        /// <summary>Where the hands go: on the handle, else on the two grips.</summary>
        static void GripPoints(Transform handle, Transform rightGrip, Transform leftGrip, out Vector3 right, out Vector3 left)
        {
            if (handle != null)
            {
                HandsOn(handle.position, handle.up, out right, out left);
                return;
            }

            right = rightGrip.position;
            left = leftGrip.position;
        }

        /// <summary>The upper-body layer's weight for an action that is (not) running, moving towards it.</summary>
        public static float NextWeight(float current, bool acting, float deltaTime)
        {
            return Mathf.MoveTowards(current, acting ? 1f : 0f, FadeSpeed * deltaTime);
        }

        /// <summary>Where the right (top) and the left (bottom) hand hold a handle at <paramref name="position"/> pointing <paramref name="up"/>.</summary>
        public static void HandsOn(Vector3 position, Vector3 up, out Vector3 right, out Vector3 left)
        {
            right = position;
            left = position - up.normalized * SecondHandOffset;
        }

        void Update()
        {
            if (!CanAnimate())
                return;
            if (m_Layer < 0)
                m_Layer = m_Animator.GetLayerIndex(ActionsLayer);

            // Back to the walk (or the seat) once the stumbling is over.
            if (m_StumbleUntil > 0f && Time.time >= m_StumbleUntil)
            {
                m_StumbleUntil = -1f;
                m_Animator.CrossFadeInFixedTime(m_Sitting ?? LocomotionState, 0.2f, 0);
            }

            if (m_Layer < 0)
                return;

            // Back to voting once a flinch in the booth is over; else back to the held gesture or loop.
            string held = Held;
            if (m_Voting && Time.time >= m_ActUntil && m_Playing != VoteState)
                Play(VoteState, 0.2f);
            else if (!m_Voting && held != null && Time.time >= m_ActUntil && m_Playing != held)
                Play(held, 0.25f);

            m_LayerWeight = NextWeight(m_LayerWeight, IsActing || held != null, Time.deltaTime);
            m_Animator.SetLayerWeight(m_Layer, m_LayerWeight);
            if (m_LayerWeight <= 0f && m_Playing != EmptyState)
                Play(EmptyState, 0f);

            m_GripWeight = Mathf.MoveTowards(m_GripWeight, IsHolding ? 1f : 0f, GripFadeSpeed * Time.deltaTime);
            m_VoteWeight = Mathf.MoveTowards(m_VoteWeight, m_Voting ? 1f : 0f, VoteFadeSpeed * Time.deltaTime);
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || m_Animator == null)
                return;

            // The bat comes first (its own solver in LateUpdate), then a push, then the ballot.
            if (m_GripWeight > 0f && IsHolding)
            {
                SetHands(Vector3.zero, Vector3.zero, 0f);
                return;
            }

            float push = PushWeight(Time.time - m_PushStart, m_PushSeconds);
            if (push > 0f && ArmGoals(1f, 0f, 0f, out Vector3 pushRight, out Vector3 pushLeft))
            {
                SetHands(pushRight, pushLeft, push);
                return;
            }

            if (m_VoteWeight > 0f && ArmGoals(BallotReach, BallotDown, BallotInwards, out Vector3 ballotRight, out Vector3 ballotLeft))
            {
                float angle = Time.time * PenTurnsPerSecond * 2f * Mathf.PI;
                ballotRight += (transform.right * Mathf.Cos(angle) + transform.forward * Mathf.Sin(angle)) * PenCircle;
                SetHands(ballotRight, ballotLeft, m_VoteWeight);
                return;
            }

            SetHands(Vector3.zero, Vector3.zero, 0f);
        }

        void SetHands(Vector3 right, Vector3 left, float weight)
        {
            m_Animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            m_Animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            m_Animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
            m_Animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, weight);
            if (weight <= 0f)
                return;
            m_Animator.SetIKPosition(AvatarIKGoal.RightHand, right);
            m_Animator.SetIKPosition(AvatarIKGoal.LeftHand, left);
        }

        /// <summary>
        /// Both hands on the handle (or each on its grip), after the animation (and Mecanim's own IK) has posed the
        /// arms. Mecanim's hand IK misses targets on these scaled figures by 10-30 cm, so the
        /// grip solves the arms itself - in the space of "Visual", in which the skeleton is
        /// unscaled, so any scaling of the look keeps the mittens exactly on the handle.
        /// </summary>
        void LateUpdate()
        {
            if (m_GripWeight <= 0f || !IsHolding || !CanAnimate())
                return;

            if (HoldsInRightHandOnly)
            {
                Grab(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 1f, m_RightGrip.position, m_GripWeight);
                return;
            }

            GripPoints(m_Handle, m_RightGrip, m_LeftGrip, out Vector3 right, out Vector3 left);
            Grab(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 1f, right, m_GripWeight);
            Grab(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -1f, left, m_GripWeight);
        }

        /// <summary>
        /// Puts the mitten of one arm (<paramref name="side"/> +1 right, -1 left) round
        /// <paramref name="target"/> (world): the hand points from its shoulder to the target,
        /// the wrist stops the mitten's offset short of it, the elbow bends down and out.
        /// </summary>
        void Grab(HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone, float side, Vector3 target, float weight)
        {
            Transform upper = m_Animator.GetBoneTransform(upperBone);
            Transform lower = m_Animator.GetBoneTransform(lowerBone);
            Transform hand = m_Animator.GetBoneTransform(handBone);
            if (upper == null || lower == null || hand == null)
                return;

            // Rotations between Visual and its bones carry no scale: Visual space = rotation only.
            Quaternion toVisual = Quaternion.Inverse(transform.rotation);
            Quaternion handRotation = toVisual * hand.rotation;
            WristFor(transform.InverseTransformPoint(target), Local(upper), handRotation,
                handRotation * new Vector3(side * HumanRig.MittenOffset, 0f, 0f), out Vector3 wrist, out Quaternion handGoal);

            // The bat's handle always bends the elbows down; two grips may ask for their own way.
            Vector3 hint = m_Handle != null ? DefaultElbowHint : m_ElbowHint;
            SolveArm(Local(upper), Local(lower), Local(hand), wrist, ElbowHintFor(hint, side),
                out Vector3 elbow, out Vector3 reached);
            Turn(upper, Local(lower) - Local(upper), elbow - Local(upper), weight);
            Turn(lower, Local(hand) - Local(lower), reached - Local(lower), weight);
            hand.rotation = transform.rotation * Quaternion.Slerp(toVisual * hand.rotation, handGoal, weight);
        }

        Vector3 Local(Transform bone)
        {
            return transform.InverseTransformPoint(bone.position);
        }

        /// <summary>Turns <paramref name="bone"/> (by <paramref name="weight"/>) so that <paramref name="from"/> points along <paramref name="to"/> (both Visual space).</summary>
        void Turn(Transform bone, Vector3 from, Vector3 to, float weight)
        {
            Quaternion delta = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), weight);
            bone.rotation = transform.rotation * (delta * (Quaternion.Inverse(transform.rotation) * bone.rotation));
        }

        /// <summary>
        /// Two-bone arm: where the elbow and the wrist go for the wrist to reach
        /// <paramref name="goal"/> from <paramref name="shoulder"/> with the arm's own upper and
        /// lower length, the elbow bent towards <paramref name="hint"/>. Out of reach the arm
        /// points straight at the goal.
        /// </summary>
        public static void SolveArm(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 goal, Vector3 hint,
            out Vector3 newElbow, out Vector3 newWrist)
        {
            float upper = Vector3.Distance(shoulder, elbow);
            float lower = Vector3.Distance(elbow, wrist);
            Vector3 toGoal = goal - shoulder;
            Vector3 direction = toGoal.sqrMagnitude > 1e-8f ? toGoal.normalized : Vector3.forward;
            float distance = Mathf.Clamp(toGoal.magnitude, Mathf.Abs(upper - lower) + 1e-4f, upper + lower - 1e-4f);

            Vector3 bend = Vector3.ProjectOnPlane(hint, direction);
            if (bend.sqrMagnitude < 1e-6f)
                bend = Vector3.ProjectOnPlane(Vector3.down, direction);
            if (bend.sqrMagnitude < 1e-6f)
                bend = Vector3.ProjectOnPlane(Vector3.forward, direction);
            bend.Normalize();

            float cos = upper > 0f && distance > 0f ? Mathf.Clamp((upper * upper + distance * distance - lower * lower) / (2f * upper * distance), -1f, 1f) : 1f;
            float sin = Mathf.Sqrt(1f - cos * cos);
            newElbow = shoulder + (direction * cos + bend * sin) * upper;
            newWrist = shoulder + direction * distance;
        }

        /// <summary>
        /// Where the wrist goes and how the hand turns so that the mitten - <paramref name="mitten"/>
        /// beyond the wrist (at <paramref name="handRotation"/>, all in one space) - ends up on
        /// <paramref name="target"/>, the hand pointing away from <paramref name="shoulder"/>.
        /// </summary>
        public static void WristFor(Vector3 target, Vector3 shoulder, Quaternion handRotation, Vector3 mitten, out Vector3 wrist, out Quaternion rotation)
        {
            Vector3 reach = target - shoulder;
            if (reach.sqrMagnitude < 1e-6f || mitten.sqrMagnitude < 1e-8f)
            {
                wrist = target - mitten;
                rotation = handRotation;
                return;
            }

            Vector3 direction = reach.normalized;
            rotation = Quaternion.FromToRotation(mitten, direction) * handRotation;
            wrist = target - direction * mitten.magnitude;
        }

        /// <summary>
        /// Goals for both hands in front of their shoulders: <paramref name="reachShare"/> of the
        /// arm's length forward, <paramref name="down"/> m lower and <paramref name="inwards"/> m
        /// towards the middle. False without a humanoid skeleton.
        /// </summary>
        bool ArmGoals(float reachShare, float down, float inwards, out Vector3 right, out Vector3 left)
        {
            right = left = Vector3.zero;
            Transform rightShoulder = m_Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform leftShoulder = m_Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightElbow = m_Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform rightHand = m_Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightShoulder == null || leftShoulder == null || rightElbow == null || rightHand == null)
                return false;

            float reach = Vector3.Distance(rightShoulder.position, rightElbow.position) + Vector3.Distance(rightElbow.position, rightHand.position);
            Vector3 forward = transform.forward * (reach * reachShare);
            Vector3 lower = Vector3.down * down;
            right = rightShoulder.position + forward + lower - transform.right * inwards;
            left = leftShoulder.position + forward + lower + transform.right * inwards;
            return true;
        }

        bool CanAnimate()
        {
            return m_Animator != null && m_Animator.enabled && m_Animator.runtimeAnimatorController != null;
        }

        void Play(string state, float fade)
        {
            if (!CanAnimate())
                return;
            if (m_Layer < 0)
                m_Layer = m_Animator.GetLayerIndex(ActionsLayer);
            if (m_Layer < 0)
                return;

            // A cross-fade into the state that already plays would not start it again (a second hit).
            bool again = state == m_Playing;
            m_Playing = state;
            if (fade > 0f && !again)
                m_Animator.CrossFadeInFixedTime(state, fade, m_Layer);
            else
                m_Animator.Play(state, m_Layer, 0f);
        }
    }
}
