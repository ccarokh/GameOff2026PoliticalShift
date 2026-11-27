using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * The body and the hands of an expression on a humanoid capsule character (#3516 step 3,
     * concept: "Körper & Hände"): slumping, hopping, trembling, wobbling, leaning, a tilted
     * head; hands hanging, on the hips, waving, at the chin, before the face, rubbing or
     * scratching the head, wiping tears, a thumb up... - big moves that read from afar and on
     * the CCTV monitor, where the face alone is too small.
     *
     * Laid on top of the animation after it has run (LateUpdate), all in the space of
     * "Visual", where the skeleton is unscaled: the spine, chest and head turn, the hips
     * lift, and each arm is solved with HumanActions' two-bone solver, the mitten on the
     * goal. Actions come first: while HumanActions holds the bat, pushes, votes or staggers,
     * and while the ragdoll is down or gets up, the pose fades out and comes back after.
     * A new pose fades in while the old one fades out. Without a pose (neutral) it costs
     * nothing.
     *
     * Waving is the exception (#3556): where the controller has HumanActions' Wave state (CMU
     * mocap), the wave plays as a gesture on the upper body (HumanActions.SetGesture) and the
     * pose leaves the arms alone; body motions like the hop still come on top.
     *
     * Sits next to the Animator on "Visual"; CharacterAppearance.BuildAvatar adds it,
     * CharacterFace.Show(preset) passes the preset's hands and body on.
     */
    [RequireComponent(typeof(Animator))]
    public class HumanEmote : MonoBehaviour
    {
        /// <summary>How fast a pose fades in and out (weight per second).</summary>
        public const float FadeSpeed = 5f;

        #region Glance (#3580)

        /// <summary>How often a nervous glance swings to one side and back, per second.</summary>
        public const float GlanceHertz = 0.8f;

        /// <summary>How far the head turns to either side while glancing (deg).</summary>
        public const float GlanceHalfAngle = 26f;

        /// <summary>A slow second swing on top, so the glancing is not a metronome (deg).</summary>
        public const float GlanceDrift = 7f;

        /// <summary>How far the shoulders follow the head (deg).</summary>
        public const float GlanceShoulders = 6f;

        /// <summary>How far behind the head the shoulders follow (rad of the swing).</summary>
        public const float GlanceLag = 0.5f;

        /// <summary>Radians a second of the main swing.</summary>
        public const float GlanceSpeed = GlanceHertz * 2f * Mathf.PI;

        /// <summary>How often the shoulders twist to and fro while shaking the water off (#3609), per second.</summary>
        public const float ShakeHertz = 4.5f;

        /// <summary>How far the shoulders twist to either side while shaking the water off (deg, #3609).</summary>
        public const float ShakeTwist = 24f;

        /// <summary>How often the mittens flick up and down while shaking the water off the hands (#3609), per second.</summary>
        public const float FlickHertz = 7f;

        /// <summary>How long the jolt of a startle lasts (s, #3609): up and back, then it holds.</summary>
        public const float RecoilJoltSeconds = 0.35f;

        /// <summary>How far the body jumps with the jolt of a startle (kit units, #3609).</summary>
        public const float RecoilHop = 0.07f;

        /// <summary>
        /// How far the head is turned at <paramref name="time"/> (s) while glancing (deg,
        /// positive to the character's left): the main swing plus a slow drift, so two figures
        /// glancing side by side never move in step. Pure, tested in CharacterTellTests.
        /// </summary>
        public static float GlanceYaw(float time)
        {
            return GlanceHalfAngle * Mathf.Sin(time * GlanceSpeed)
                   + GlanceDrift * Mathf.Sin(time * GlanceSpeed * 0.42f);
        }

        #endregion
        /// <summary>
        /// How fast the fists guard fades in and out (#3556): between the punches of a fist fight
        /// it has only a moment, and a guard that takes a fifth of a second to come up is never seen.
        /// </summary>
        public const float GuardFadeSpeed = 12f;

        /// <summary>How far above the shoulders the fists of the guard are held (kit units, #3556): by the chin.</summary>
        public const float FistsLift = 0.17f;

        /// <summary>How fast <paramref name="hands"/> fades in and out: the fists snap up, everything else eases.</summary>
        public static float FadeSpeedFor(HandPose hands) => hands == HandPose.Fists ? GuardFadeSpeed : FadeSpeed;

        /// <summary>
        /// How fast a pose of <paramref name="hands"/> and <paramref name="body"/> fades in and
        /// out: as FadeSpeedFor(hands), and a startle (#3609) snaps in as fast as the fists - a
        /// flinch that eases in over a fifth of a second is no flinch.
        /// </summary>
        public static float FadeSpeedFor(HandPose hands, BodyMotion body) => body == BodyMotion.Recoil ? GuardFadeSpeed : FadeSpeedFor(hands);

        /// <summary>True for a motion that runs on the time since it was shown (a startle, #3609), not on the body's own clock.</summary>
        public static bool RunsFromShow(BodyMotion body) => body == BodyMotion.Recoil;

        #region Before the face (#3609)

        /// <summary>
        /// How high above the shoulder the hands go before the face (share of the arm's reach,
        /// #3609): the shoulders sit low on the capsule and the arms are short - at the eyes the
        /// mittens only reached the cheeks, inside the head. At the mouth they are in front of it.
        /// </summary>
        public const float FaceHandsUp = 0.62f;

        /// <summary>How far from the middle each hand is before the face (kit units, #3609): the two frame the mouth instead of hiding the face.</summary>
        public const float FaceHandsApart = 0.26f;

        /// <summary>
        /// The least a mitten stands in front of the body's axis before the face (kit units, #3609):
        /// the body's radius and a mitten - less as far as the shoulders lean back, the front of
        /// the body going back with them.
        /// </summary>
        public const float FaceHandsFront = HumanMeshBuilder.Radius + 0.1f;

        /// <summary>
        /// Where the mitten of one arm (<paramref name="side"/> +1 right, -1 left) goes before the
        /// face (#3609): up by FaceHandsUp of the <paramref name="reach"/>, FaceHandsApart from the
        /// middle and as far forward as the arm then still reaches - but never less than
        /// FaceHandsFront (from a body leaning back as far as the shoulders), so the mitten stays
        /// out of the face; that far forward it goes only as high as the arm and the mitten still
        /// reach. Pure, tested in HumanEmoteTests.
        /// </summary>
        public static Vector3 BeforeFace(float side, Vector3 shoulder, float reach)
        {
            float up = reach * FaceHandsUp;
            float across = Mathf.Abs(shoulder.x) - FaceHandsApart;
            float z = shoulder.z + Mathf.Sqrt(Mathf.Max(0f, reach * reach - across * across - up * up));
            float front = FaceHandsFront + Mathf.Min(0f, shoulder.z);
            if (z < front)
            {
                z = front;
                float forward = z - shoulder.z;
                float arm = reach + HumanRig.MittenOffset;
                up = Mathf.Min(up, Mathf.Sqrt(Mathf.Max(0f, arm * arm - across * across - forward * forward)));
            }

            return new Vector3(side * FaceHandsApart, shoulder.y + up, z);
        }

        #endregion

        /// <summary>The angles (deg) and the lift (kit units) a body motion gives at one moment.</summary>
        public struct BodyPose
        {
            /// <summary>Forward lean of spine, chest and head (negative leans back).</summary>
            public float SpinePitch, ChestPitch, HeadPitch;

            /// <summary>Sideways tilt of the spine and the head (positive to the character's left).</summary>
            public float SpineRoll, HeadRoll;

            /// <summary>
            /// Turn of the spine and the head to the side (positive to the character's left, #3580).
            /// Added for <see cref="BodyMotion.Glance"/>: looking around needs the one axis the
            /// pitch and the roll cannot stand in for.
            /// </summary>
            public float SpineYaw, HeadYaw;

            /// <summary>How far the whole body lifts (kit units; never down, the feet stay out of the floor).</summary>
            public float Lift;

            public bool IsEmpty => SpinePitch == 0f && ChestPitch == 0f && HeadPitch == 0f && SpineRoll == 0f
                                   && HeadRoll == 0f && SpineYaw == 0f && HeadYaw == 0f && Lift == 0f;
        }

        /// <summary>Where the hands find the body (Visual space, kit units).</summary>
        public struct Landmarks
        {
            public Vector3 RightShoulder, LeftShoulder, Chest, Hips;

            /// <summary>The middle between the eyes, on the face.</summary>
            public Vector3 Eyes;

            /// <summary>Upper arm plus forearm.</summary>
            public float Reach;
        }

        Animator m_Animator;
        HumanActions m_Actions;
        HumanRagdoll m_Ragdoll;
        Transform m_Hips, m_Spine, m_Chest, m_Head, m_Eyes;
        Transform m_RightUpper, m_RightLower, m_RightHand, m_LeftUpper, m_LeftLower, m_LeftHand;
        HandPose m_Hands;
        BodyMotion m_Body;
        HandPose m_PreviousHands;
        BodyMotion m_PreviousBody;
        float m_Weight;
        float m_PreviousWeight;

        // Seconds since the pose and the one before were shown (RunsFromShow, #3609).
        float m_Since;
        float m_PreviousSince;

        // The bones the pose moves, what the animation left in them and what the pose wrote:
        // where the animator writes nothing (culled, in edit mode) the pose must not pile up.
        Transform[] m_Moved;
        Quaternion[] m_BaseRotation;
        Vector3[] m_BasePosition;
        Quaternion[] m_WrittenRotation;
        Vector3[] m_WrittenPosition;
        bool m_Written;
        bool m_WavesByClip;

        /// <summary>The hand pose shown (or fading in).</summary>
        public HandPose Hands => m_Hands;

        /// <summary>The body motion shown (or fading in).</summary>
        public BodyMotion Body => m_Body;

        /// <summary>How far the pose shows (0..1).</summary>
        public float Weight => m_Weight;

        /// <summary>True while an action or the ragdoll holds the pose back.</summary>
        public bool IsHeldBack => IsOff || IsActing;

        /// <summary>The animator is off or the ragdoll has the bones: the pose stops at once.</summary>
        bool IsOff
        {
            get
            {
                Find();
                if (m_Animator == null || !m_Animator.enabled)
                {
                    return true;
                }

                if (m_Ragdoll == null)
                {
                    TryGetComponent(out m_Ragdoll);
                }

                return m_Ragdoll != null && (m_Ragdoll.IsDown || m_Ragdoll.IsRecovering);
            }
        }

        /// <summary>An action has the arms (bat, push, voting, stagger): the pose fades out.</summary>
        bool IsActing => m_Actions != null && (m_Actions.IsHolding || m_Actions.IsActing || m_Actions.IsStumbling);

        // Each body moves on its own clock and a little faster or slower: no two wave in step.
        float m_TimeOffset;
        float m_Tempo = 1f;

        FrameStride m_Stride;
        bool m_HasStride;

        /// <summary>
        /// Runs only every this many frames (1 = every frame, the default): e.g. the pose of a
        /// character far away that nobody sees (#3563).
        /// </summary>
        public int UpdateEvery
        {
            get => m_Stride.Every;
            set
            {
                if (!m_HasStride)
                {
                    m_Stride = new FrameStride(GetInstanceID());
                    m_HasStride = true;
                }

                m_Stride.Every = value;
            }
        }

        void Awake()
        {
            Find();
            m_TimeOffset = Random.Range(0f, 30f);
            m_Tempo = Random.Range(0.85f, 1.15f);
        }

        /// <summary>The animator and the actions next to it (also in edit mode, where Awake doesn't run).</summary>
        void Find()
        {
            if (m_Animator == null)
            {
                m_Animator = GetComponent<Animator>();
            }

            if (m_Actions == null)
            {
                TryGetComponent(out m_Actions);
            }
        }

        /// <summary>Shows <paramref name="hands"/> and <paramref name="body"/>: the old pose fades out, the new one in.</summary>
        public void Show(HandPose hands, BodyMotion body)
        {
            if (hands == m_Hands && body == m_Body)
            {
                return;
            }

            m_PreviousHands = m_Hands;
            m_PreviousBody = m_Body;
            m_PreviousWeight = m_Weight;
            m_PreviousSince = m_Since;
            m_Hands = hands;
            m_Body = body;
            m_Weight = 0f;
            m_Since = 0f;
            UpdateGesture();
        }

        /// <summary>The wave is played by the clip (HumanActions.WaveState), not posed by hand.</summary>
        public bool WavesByClip
        {
            get
            {
                Find();
                return m_Actions != null && m_Actions.HasActionState(HumanActions.WaveState);
            }
        }

        /// <summary>Starts or ends the clip wave on the upper body with the hand pose.</summary>
        void UpdateGesture()
        {
            Find();
            if (m_Actions == null)
                return;
            if (m_Hands == HandPose.Wave && WavesByClip)
                m_Actions.SetGesture(HumanActions.WaveState);
            else if (m_Actions.Gesture == HumanActions.WaveState)
                m_Actions.SetGesture(null);
        }

        void OnDisable()
        {
            if (m_Actions != null && m_Actions.Gesture == HumanActions.WaveState)
                m_Actions.SetGesture(null);
        }

        /// <summary>True if <paramref name="hands"/> or <paramref name="body"/> change the animated pose at all.</summary>
        public static bool HasPose(HandPose hands, BodyMotion body)
        {
            return HasHands(hands) || (body != BodyMotion.Breathe && body != BodyMotion.KnockedOut);
        }

        static bool HasHands(HandPose hands)
        {
            return hands != HandPose.Relaxed && hands != HandPose.Write && hands != HandPose.Limp;
        }

        /// <summary>
        /// The angles and the lift of <paramref name="motion"/> at <paramref name="time"/> (s).
        /// Breathing, writing and knocked out leave the body to the animation (and the ragdoll).
        /// </summary>
        public static BodyPose BodyFor(BodyMotion motion, float time)
        {
            var pose = new BodyPose();
            switch (motion)
            {
                case BodyMotion.Slump:
                    pose.SpinePitch = 9f; pose.ChestPitch = 7f; pose.HeadPitch = 7f;
                    break;
                case BodyMotion.Tap:
                    // Impatient: the chin up, the head ticking from side to side.
                    pose.HeadPitch = -6f; pose.HeadRoll = 5f * Mathf.Sign(Mathf.Sin(time * Mathf.PI * 2.5f));
                    pose.SpineRoll = 2f * Mathf.Sin(time * Mathf.PI * 2.5f);
                    break;
                case BodyMotion.Hop:
                    pose.SpinePitch = -3f; pose.HeadPitch = -5f;
                    pose.Lift = 0.1f * Mathf.Abs(Mathf.Sin(time * Mathf.PI * 2f));
                    break;
                case BodyMotion.Lean:
                    pose.SpinePitch = 12f; pose.ChestPitch = 6f; pose.HeadPitch = 10f;
                    break;
                case BodyMotion.LeanBack:
                    pose.SpinePitch = -9f; pose.ChestPitch = -6f; pose.HeadPitch = -6f; pose.HeadRoll = 8f;
                    break;
                case BodyMotion.Stretch:
                    pose.SpinePitch = -7f; pose.ChestPitch = -7f; pose.HeadPitch = -12f; pose.Lift = 0.04f;
                    break;
                case BodyMotion.Tremble:
                    // Cowering and shaking.
                    pose.SpinePitch = 10f; pose.ChestPitch = 6f; pose.HeadPitch = 12f;
                    pose.SpineRoll = 2.5f * Mathf.Sin(time * 53f); pose.HeadRoll = 3f * Mathf.Sin(time * 47f);
                    break;
                case BodyMotion.Stomp:
                    pose.SpinePitch = 9f; pose.HeadPitch = 6f;
                    pose.Lift = 0.035f * Mathf.Abs(Mathf.Sin(time * Mathf.PI * 1.6f));
                    break;
                case BodyMotion.Wobble:
                    pose.SpineRoll = 10f * Mathf.Sin(time * 2.5f); pose.HeadRoll = -8f * Mathf.Sin(time * 2.5f + 0.7f);
                    pose.SpinePitch = 3f * Mathf.Sin(time * 1.7f);
                    break;
                case BodyMotion.Puff:
                    pose.SpinePitch = -10f; pose.ChestPitch = -9f; pose.HeadPitch = -10f;
                    break;
                case BodyMotion.Tilt:
                    pose.HeadRoll = 22f; pose.HeadPitch = 4f;
                    break;
                case BodyMotion.Glance:
                    // Afraid of being caught (#3580): the head swings to one side and back about
                    // GlanceHertz times a second, with a slow second sine on top so it is not a
                    // metronome, the shoulders following a beat late. Chin a little down - he is
                    // looking who is watching, not admiring the ceiling.
                    pose.HeadYaw = GlanceYaw(time);
                    pose.SpineYaw = GlanceShoulders * Mathf.Sin(time * GlanceSpeed - GlanceLag);
                    pose.HeadPitch = 2f;
                    break;
                case BodyMotion.ShakeOff:
                {
                    // Like a dog out of the water (#3609): a quick twist of the shoulders, the
                    // head following a beat late and tipping with it, hunched a little, the body
                    // bouncing with every twist.
                    float swing = time * ShakeHertz * 2f * Mathf.PI;
                    pose.SpineYaw = ShakeTwist * Mathf.Sin(swing);
                    pose.SpineRoll = 7f * Mathf.Sin(swing + 0.4f);
                    pose.HeadYaw = 0.5f * ShakeTwist * Mathf.Sin(swing - 0.9f);
                    pose.HeadRoll = -13f * Mathf.Sin(swing - 0.9f);
                    pose.SpinePitch = 5f; pose.HeadPitch = 6f;
                    pose.Lift = 0.025f * Mathf.Abs(Mathf.Sin(swing));
                    break;
                }
                case BodyMotion.Recoil:
                {
                    // Startled (#3609), time = seconds since shown: a jolt up and back - the head
                    // jerked back furthest - then holding back, trembling a little.
                    float jolt = time >= 0f && time < RecoilJoltSeconds ? Mathf.Sin(Mathf.PI * time / RecoilJoltSeconds) : 0f;
                    pose.Lift = RecoilHop * jolt;
                    pose.SpinePitch = -11f - 7f * jolt;
                    pose.ChestPitch = -7f - 4f * jolt;
                    pose.HeadPitch = -5f - 10f * jolt;
                    pose.HeadRoll = 6f;
                    pose.SpineRoll = 1.5f * Mathf.Sin(time * 47f);
                    break;
                }
            }

            return pose;
        }

        /// <summary>
        /// Where the mitten of one arm (<paramref name="side"/> +1 right, -1 left) goes for
        /// <paramref name="pose"/> at <paramref name="time"/>, and which way its elbow bends
        /// (both Visual space). False if that arm keeps to the animation.
        /// </summary>
        public static bool HandFor(HandPose pose, float side, in Landmarks body, float time, out Vector3 goal, out Vector3 hint)
        {
            Vector3 shoulder = side > 0f ? body.RightShoulder : body.LeftShoulder;
            float reach = body.Reach;
            goal = Vector3.zero;
            hint = new Vector3(side, -1f, 0f);
            switch (pose)
            {
                case HandPose.Hanging:
                    goal = shoulder + new Vector3(side * 0.05f, -reach * 0.98f, 0.04f);
                    hint = new Vector3(side * 0.3f, 0f, -1f);
                    return true;
                case HandPose.OnHips:
                    goal = Hip(side, body);
                    hint = new Vector3(side, 0.2f, -0.6f);
                    return true;
                case HandPose.Wave:
                    if (side < 0f)
                        return false;
                    // Beside the head, as high as the arm goes: the shoulders sit low on the capsule.
                    goal = shoulder + new Vector3(0.24f + 0.12f * Mathf.Sin(time * Mathf.PI * 3.6f), reach * 0.88f, 0.05f);
                    hint = new Vector3(1f, -1f, -0.2f);
                    return true;
                case HandPose.Chin:
                    goal = side > 0f
                        ? body.Eyes + new Vector3(0.1f, -0.42f, 0.06f)
                        : new Vector3(-0.12f, body.Chest.y - 0.1f, body.Eyes.z + 0.02f);
                    hint = new Vector3(side, -1f, 0f);
                    return true;
                case HandPose.JazzHands:
                    goal = shoulder + new Vector3(side * (0.42f + 0.02f * Mathf.Sin(time * 38f)), reach * 0.7f, 0.2f);
                    hint = new Vector3(side, -1f, 0f);
                    return true;
                case HandPose.CoverFace:
                    // Up before the mouth, as far as the arm reaches (#3609), the elbows out.
                    goal = BeforeFace(side, shoulder, reach) + new Vector3(0.01f * Mathf.Sin(time * 41f + side), 0f, 0f);
                    hint = new Vector3(side, -1f, 0.3f);
                    return true;
                case HandPose.Flick:
                    // Out from the sides, a little forward, the mittens flicking (#3609).
                    goal = shoulder + new Vector3(side * 0.2f, -reach * 0.72f + 0.07f * Mathf.Sin(time * FlickHertz * 2f * Mathf.PI + side), 0.14f);
                    hint = new Vector3(side, 0f, -1f);
                    return true;
                case HandPose.Fists:
                    // A boxer's guard (#3556): the fists up by the chin, not in front of the chest -
                    // the shoulders sit low on the capsule, and at chest height the guard reads as nothing.
                    goal = shoulder + new Vector3(-side * 0.15f, FistsLift + 0.05f * Mathf.Sin(time * 10f + side * 1.5f), reach * 0.6f);
                    hint = new Vector3(side, -1f, -0.3f);
                    return true;
                case HandPose.RubHead:
                    if (side < 0f)
                        return false;
                    goal = body.Eyes + new Vector3(0.46f, 0.14f + 0.04f * Mathf.Sin(time * 8f), -0.05f + 0.04f * Mathf.Cos(time * 8f));
                    hint = new Vector3(1f, 0.3f, 0f);
                    return true;
                case HandPose.WipeTears:
                    goal = body.Eyes + new Vector3(side * 0.18f, -0.1f + 0.04f * Mathf.Sin(time * 7f + (side > 0f ? 0f : Mathf.PI)), 0.12f);
                    hint = new Vector3(side, -1f, 0f);
                    return true;
                case HandPose.ThumbUp:
                    if (side < 0f)
                    {
                        goal = Hip(side, body);
                        hint = new Vector3(side, 0.2f, -0.6f);
                        return true;
                    }

                    goal = shoulder + new Vector3(0f, 0.4f, reach * 0.7f);
                    hint = new Vector3(1f, -1f, 0f);
                    return true;
                case HandPose.ScratchHead:
                    if (side < 0f)
                        return false;
                    goal = body.Eyes + new Vector3(0.46f, 0.22f + 0.025f * Mathf.Sin(time * 22f), -0.12f);
                    hint = new Vector3(1f, 0.5f, -0.2f);
                    return true;
                default:
                    return false;
            }
        }

        static Vector3 Hip(float side, in Landmarks body)
        {
            return new Vector3(side * (HumanMeshBuilder.Radius + 0.04f), Mathf.Lerp(body.Hips.y, body.Chest.y, 0.3f), -0.02f);
        }

        void LateUpdate()
        {
            if (m_Stride.Due(Time.frameCount, Time.deltaTime, out float deltaTime))
            {
                Tick(deltaTime, Time.time * m_Tempo + m_TimeOffset);
            }
        }

        /// <summary>Fades the poses by <paramref name="deltaTime"/> and lays them on the skeleton at <paramref name="time"/>.</summary>
        public void Tick(float deltaTime, float time)
        {
            bool wanted = HasPose(m_Hands, m_Body);
            if (!wanted && m_Weight <= 0f && m_PreviousWeight <= 0f && !m_Written)
            {
                return;
            }

            if (IsOff)
            {
                // The ragdoll's physics has the bones now - hands off, no fading.
                m_Weight = m_PreviousWeight = 0f;
                m_Written = false;
                return;
            }

            if (!FindBones())
            {
                return;
            }

            RestoreIfUntouched();
            m_Since += deltaTime;
            m_PreviousSince += deltaTime;
            m_Weight = Mathf.MoveTowards(m_Weight, wanted && !IsActing ? 1f : 0f, FadeSpeedFor(m_Hands, m_Body) * deltaTime);
            m_PreviousWeight = Mathf.MoveTowards(m_PreviousWeight, 0f, FadeSpeedFor(m_PreviousHands, m_PreviousBody) * deltaTime);
            if (m_Weight <= 0f && m_PreviousWeight <= 0f)
            {
                m_Written = false;
                return;
            }

            for (int i = 0; i < m_Moved.Length; i++)
            {
                m_BaseRotation[i] = m_Moved[i].localRotation;
                m_BasePosition[i] = m_Moved[i].localPosition;
            }

            if (m_PreviousWeight > 0f)
            {
                Pose(m_PreviousHands, m_PreviousBody, m_PreviousWeight, time, RunsFromShow(m_PreviousBody) ? m_PreviousSince : time);
            }

            if (m_Weight > 0f)
            {
                Pose(m_Hands, m_Body, m_Weight, time, RunsFromShow(m_Body) ? m_Since : time);
            }

            for (int i = 0; i < m_Moved.Length; i++)
            {
                m_WrittenRotation[i] = m_Moved[i].localRotation;
                m_WrittenPosition[i] = m_Moved[i].localPosition;
            }

            m_Written = true;
        }

        /// <summary>Back to the animation's pose where the animator hasn't written over the last one.</summary>
        void RestoreIfUntouched()
        {
            if (!m_Written)
            {
                return;
            }

            for (int i = 0; i < m_Moved.Length; i++)
            {
                Transform bone = m_Moved[i];
                if (bone.localRotation == m_WrittenRotation[i] && bone.localPosition == m_WrittenPosition[i])
                {
                    bone.localRotation = m_BaseRotation[i];
                    bone.localPosition = m_BasePosition[i];
                }
            }

            m_Written = false;
        }

        void Pose(HandPose hands, BodyMotion motion, float weight, float time, float bodyTime)
        {
            BodyPose body = BodyFor(motion, bodyTime);
            if (!body.IsEmpty)
            {
                m_Hips.localPosition += Vector3.up * (Mathf.Max(0f, body.Lift) * weight);
                Bend(m_Spine, body.SpinePitch * weight, body.SpineRoll * weight, body.SpineYaw * weight);
                Bend(m_Chest, body.ChestPitch * weight, 0f, 0f);
                Bend(m_Head, body.HeadPitch * weight, body.HeadRoll * weight, body.HeadYaw * weight);
            }

            if (!HasHands(hands))
            {
                return;
            }

            m_WavesByClip = WavesByClip;
            Landmarks landmarks = Read();
            Arm(m_RightUpper, m_RightLower, m_RightHand, 1f, hands, landmarks, weight, time);
            Arm(m_LeftUpper, m_LeftLower, m_LeftHand, -1f, hands, landmarks, weight, time);
        }

        void Arm(Transform upper, Transform lower, Transform hand, float side, HandPose pose, in Landmarks body, float weight, float time)
        {
            // The clip waves (UpdateGesture): the arms keep to it.
            if (pose == HandPose.Wave && m_WavesByClip)
                return;
            if (!HandFor(pose, side, body, time, out Vector3 goal, out Vector3 hint))
            {
                return;
            }

            // The mitten (beyond the wrist, along the forearm) goes onto the goal, not the wrist.
            Vector3 shoulder = Local(upper);
            Vector3 toGoal = goal - shoulder;
            Vector3 wrist = toGoal.sqrMagnitude > 1e-6f ? goal - toGoal.normalized * HumanRig.MittenOffset : goal;
            HumanActions.SolveArm(shoulder, Local(lower), Local(hand), wrist, hint, out Vector3 elbow, out Vector3 reached);
            Turn(upper, Local(lower) - shoulder, elbow - shoulder, weight);
            Turn(lower, Local(hand) - Local(lower), reached - Local(lower), weight);
        }

        Landmarks Read()
        {
            Vector3 right = Local(m_RightUpper);
            Vector3 elbow = Local(m_RightLower);
            var landmarks = new Landmarks
            {
                RightShoulder = right,
                LeftShoulder = Local(m_LeftUpper),
                Chest = Local(m_Chest),
                Hips = Local(m_Hips),
                Reach = Vector3.Distance(right, elbow) + Vector3.Distance(elbow, Local(m_RightHand)),
            };
            // Without the face's eyes: about where they sit on the capsule.
            landmarks.Eyes = m_Eyes != null ? Local(m_Eyes) : Local(m_Head) + new Vector3(0f, 0.24f, HumanMeshBuilder.Radius);
            return landmarks;
        }

        bool FindBones()
        {
            if (m_Head != null)
            {
                return true;
            }

            m_Hips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
            m_Spine = m_Animator.GetBoneTransform(HumanBodyBones.Spine);
            m_Chest = m_Animator.GetBoneTransform(HumanBodyBones.Chest);
            m_Head = m_Animator.GetBoneTransform(HumanBodyBones.Head);
            m_RightUpper = m_Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            m_RightLower = m_Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            m_RightHand = m_Animator.GetBoneTransform(HumanBodyBones.RightHand);
            m_LeftUpper = m_Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            m_LeftLower = m_Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            m_LeftHand = m_Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (m_Hips == null || m_Spine == null || m_Chest == null || m_Head == null || m_RightUpper == null || m_RightLower == null ||
                m_RightHand == null || m_LeftUpper == null || m_LeftLower == null || m_LeftHand == null)
            {
                m_Head = null;
                return false;
            }

            m_Eyes = m_Head.Find("Eyes");
            m_Moved = new[] { m_Hips, m_Spine, m_Chest, m_Head, m_RightUpper, m_RightLower, m_LeftUpper, m_LeftLower };
            m_BaseRotation = new Quaternion[m_Moved.Length];
            m_BasePosition = new Vector3[m_Moved.Length];
            m_WrittenRotation = new Quaternion[m_Moved.Length];
            m_WrittenPosition = new Vector3[m_Moved.Length];
            return true;
        }

        Vector3 Local(Transform bone)
        {
            return transform.InverseTransformPoint(bone.position);
        }

        /// <summary>Leans <paramref name="bone"/> forward by <paramref name="pitch"/> and sideways by <paramref name="roll"/> (deg, Visual axes).</summary>
        void Bend(Transform bone, float pitch, float roll, float yaw)
        {
            if (pitch == 0f && roll == 0f && yaw == 0f)
            {
                return;
            }

            // Rightmost applies first (q = A * B turns a vector by B, then by A): the yaw runs
            // on the upright axis before any pitch tips it, so looking to the side turns the
            // head around the body's up axis instead of swinging it on a tilted one (#3580).
            Quaternion delta = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(roll, Vector3.forward)
                               * Quaternion.AngleAxis(yaw, Vector3.up);
            bone.rotation = transform.rotation * (delta * (Quaternion.Inverse(transform.rotation) * bone.rotation));
        }

        /// <summary>Turns <paramref name="bone"/> (by <paramref name="weight"/>) so that <paramref name="from"/> points along <paramref name="to"/> (both Visual space).</summary>
        void Turn(Transform bone, Vector3 from, Vector3 to, float weight)
        {
            Quaternion delta = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), weight);
            bone.rotation = transform.rotation * (delta * (Quaternion.Inverse(transform.rotation) * bone.rotation));
        }
    }
}
