using Player;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * What the player's figure in the dressing mirror does with his weapons (#3552). The
     * first-person models are not in the mirror (ToolModels.FirstPersonLayer); instead the
     * figure holds the drawn weapon itself, on the mirror's layer, like the voters do:
     *
     * - Fists: the figure takes the pose of the player's invisible body (PlayerFistBody) -
     *   guard, jab, cross - bone for bone (CopiedBones: spine, head and arms, their local
     *   rotations; both skeletons come from the same generator, built without rotation, so
     *   that carries over; its legs keep their own idle). Its arms then box as a figure seen
     *   from the front does (#3579, BoxArms): that pose is made for the first-person view - fists
     *   low left and right, the punch going in at a slant with the elbow bent - and on the
     *   capsule body, its shoulders low, the arms hung out sideways and the punching one stayed
     *   bent. So the fists come up by the chin, as the voters' guard (HumanEmote, HandPose.Fists),
     *   and each punches straight ahead, the arm nearly straight - as far out as the body's own
     *   fist is just then (PunchExtension), so the mirror keeps the timing of the punch.
     *   Guard and punch never go into the round belly (#3579, InFrontOfBody): the fists stay in
     *   front of the body at every width - corrected by where the mitten really came out.
     * - Hammer, water pistol, dart blaster (#3579): a copy of the model on the mirror's layer
     *   hangs from the very pivot the first-person model hangs from (HeldPivot), so it is
     *   where that one is - same place, size and aim, with every swing, kick and reload: the
     *   mirror shows it as a real mirror would. The figure's right hand takes its grip
     *   (HandGrip, HumanActions.HoldInRightHand); the left arm hangs. If the figure's arm is
     *   too short for the grip, the copy comes that much closer to its shoulder (ReachShift).
     * - Nothing drawn: the idle of the figure.
     *
     * Crouched (#3570, PlayerCrouch) the figure crouches too: its controller's "Crouch" state
     * (UAL Crouch_Idle_Loop / Crouch_Fwd_Loop by its speed), whatever it holds.
     *
     * Plain class, run by DressingMirror after the figure followed the player (LateUpdate).
     */
    public class MirrorFigureWeapons
    {
        /// <summary>The hand reaches this share of the arm's full length: a straight arm looks stiff.</summary>
        public const float ReachShare = 0.97f;

        /// <summary>What the figure holds.</summary>
        public enum Held
        {
            Nothing,
            Fists,
            Hammer,
            WaterGun,
            DartBlaster,
        }

        private readonly CharacterAppearance m_Figure;
        private readonly int m_Layer;
        private Animator m_Animator;
        private HumanActions m_Actions;
        private readonly Transform[] m_FigureBones = new Transform[CopiedBones.Length];
        private readonly Transform[] m_BodyBones = new Transform[CopiedBones.Length];
        private Animator m_PoseSource;

        // The body's fists in guard and at the end of a punch, how far from their shoulders
        // (#3579): a punch counts from the one to the other.
        private readonly float[] m_GuardDistance = { -1f, -1f };
        private readonly float[] m_PeakDistance = { -1f, -1f };

        /// <summary>Until the body has punched once: its punch taken to reach this share of the way from the guard to a straight arm.</summary>
        public const float FirstPeakShare = 0.8f;

        /// <summary>How far out the punching wrist goes in the mirror (#3579): this share of the arm's reach - the elbow nearly straight (about 157°).</summary>
        public const float PunchReachShare = 0.98f;

        /// <summary>
        /// How far the middle of a fist stays off the body's axis beyond its radius (#3579): the
        /// mitten's own radius (HumanRig, 0.17 wide) and a little air - its guard and punches
        /// stay in front of the round belly, not in it.
        /// </summary>
        public const float FistClearance = 0.1f;

        /// <summary>The bones whose pose the figure takes from the player's body (#3552): not the hips and legs - it stands.</summary>
        public static readonly HumanBodyBones[] CopiedBones =
        {
            HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        private PlayerController m_Player;
        private PlayerFists m_Fists;
        private PlayerBat m_Bat;
        private PlayerWaterGun m_WaterGun;
        private PlayerDartBlaster m_DartBlaster;

        private Transform m_Model;
        private Transform m_Grip;
        private Transform m_ModelPivot;
        private Held m_ModelKind = Held.Nothing;
        private bool m_Crouched;

        /// <summary>The figure's base-layer state crouched (#3570) and standing.</summary>
        public const string CrouchState = "Crouch";
        public const string StandState = "Locomotion";

        public MirrorFigureWeapons(CharacterAppearance figure, int layer)
        {
            m_Figure = figure;
            m_Layer = layer;
        }

        /// <summary>What it holds right now.</summary>
        public Held Current { get; private set; } = Held.Nothing;

        /// <summary>The figure got a new look (a new skeleton): find its animator again, drop what it held.</summary>
        public void Rebuild(Transform visual)
        {
            Release();
            m_Animator = visual != null ? visual.GetComponent<Animator>() : null;
            m_Actions = visual != null ? visual.GetComponent<HumanActions>() : null;
            FindBones(m_Animator, m_FigureBones);
            // A new animator starts standing: crouch it again on the next frame if need be.
            m_Crouched = false;
        }

        public void Dispose()
        {
            Release();
            DestroyModel();
        }

        /// <summary>Which weapon the player has drawn: the first one that is in hand.</summary>
        public static Held HeldBy(bool fists, bool hammer, bool waterGun, bool dartBlaster)
        {
            if (fists)
                return Held.Fists;
            if (hammer)
                return Held.Hammer;
            if (waterGun)
                return Held.WaterGun;
            return dartBlaster ? Held.DartBlaster : Held.Nothing;
        }

        /// <summary>Whether the figure takes the pose of <paramref name="bone"/> from the player's body.</summary>
        public static bool CopiesBone(HumanBodyBones bone) => System.Array.IndexOf(CopiedBones, bone) >= 0;

        /// <summary>
        /// How far (world) a grip at <paramref name="grip"/> has to come towards
        /// <paramref name="shoulder"/> for a hand of <paramref name="reach"/> to take it
        /// (ReachShare of it): zero in reach.
        /// </summary>
        public static Vector3 ReachShift(Vector3 shoulder, Vector3 grip, float reach)
        {
            Vector3 toGrip = grip - shoulder;
            float distance = toGrip.magnitude;
            float within = Mathf.Max(0f, reach) * ReachShare;
            return distance > within && distance > 1e-5f ? -toGrip / distance * (distance - within) : Vector3.zero;
        }

        /// <summary>The figure's model of the weapon in hand (on the mirror's layer), null if none.</summary>
        public Transform Model => m_Model != null && m_Model.gameObject.activeInHierarchy ? m_Model : null;

        /// <summary>One frame, after the figure was placed: holds what the player holds, in the pose he has.</summary>
        public void Tick(PlayerController player, Transform view)
        {
            Watch(player);
            if (m_Figure == null || player == null)
                return;

            Held held = HeldBy(m_Fists != null && m_Fists.IsDrawn, m_Bat != null && m_Bat.IsDrawn,
                m_WaterGun != null && m_WaterGun.IsDrawn, m_DartBlaster != null && m_DartBlaster.IsDrawn);
            if (held != Current)
                Switch(held);

            SetCrouched(player.Crouch != null && player.Crouch.IsCrouching);

            switch (Current)
            {
                case Held.Fists:
                    CopyFistPose();
                    break;
                case Held.Hammer:
                case Held.WaterGun:
                case Held.DartBlaster:
                    HoldModel();
                    break;
            }
        }

        /// <summary>Down (true) or up (false) with the player - only on a change.</summary>
        private void SetCrouched(bool crouched)
        {
            if (crouched == m_Crouched || m_Animator == null || m_Animator.runtimeAnimatorController == null)
                return;

            int state = Animator.StringToHash(crouched ? CrouchState : StandState);
            if (!m_Animator.HasState(0, state))
                return;

            m_Crouched = crouched;
            m_Animator.CrossFadeInFixedTime(state, 0.2f, 0);
        }

        private void Switch(Held held)
        {
            Release();
            Current = held;
            if (held == Held.Hammer || held == Held.WaterGun || held == Held.DartBlaster)
                DrawModel(held);
        }

        /// <summary>Puts away what it held: the model hides, the arms are free again.</summary>
        private void Release()
        {
            if (m_Actions != null)
                m_Actions.HoldInRightHand(null);
            if (m_Model != null)
                m_Model.gameObject.SetActive(false);
            Current = Held.Nothing;
        }

        /// <summary>Finds the weapons of <paramref name="player"/>.</summary>
        private void Watch(PlayerController player)
        {
            if (player == m_Player)
                return;

            m_Player = player;
            m_Fists = player != null ? player.GetComponent<PlayerFists>() : null;
            m_Bat = player != null ? player.GetComponent<PlayerBat>() : null;
            m_WaterGun = player != null ? player.GetComponent<PlayerWaterGun>() : null;
            m_DartBlaster = player != null ? player.GetComponent<PlayerDartBlaster>() : null;
        }

        /// <summary>The figure's arms and upper body in the pose of the player's invisible body (after both animated).</summary>
        private void CopyFistPose()
        {
            PlayerFistBody body = m_Fists != null ? m_Fists.Body : null;
            Animator source = body != null && body.IsBuilt && body.IsActive ? body.Animator : null;
            if (source == null || m_Animator == null)
                return;

            if (source != m_PoseSource)
            {
                FindBones(source, m_BodyBones);
                m_PoseSource = source;
            }

            for (int i = 0; i < CopiedBones.Length; i++)
            {
                if (m_FigureBones[i] != null && m_BodyBones[i] != null)
                    m_FigureBones[i].localRotation = m_BodyBones[i].localRotation;
            }

            BoxArms(source, body.PunchNormalized >= 0f);
        }

        /// <summary>
        /// How much of a punch an arm shows, from 0 (its guard) to 1 (the fist all the way out,
        /// #3579): by how far its fist is from its shoulder - <paramref name="distance"/> - between
        /// the guard's <paramref name="guardDistance"/> and <paramref name="peakDistance"/>, as far
        /// as the punch goes. The body's own punch never quite straightens the arm.
        /// </summary>
        public static float PunchExtension(float distance, float guardDistance, float peakDistance)
        {
            return peakDistance - guardDistance > 1e-4f ? Mathf.Clamp01((distance - guardDistance) / (peakDistance - guardDistance)) : 0f;
        }

        /// <summary>
        /// Where the punching fist (the middle of the mitten) of the arm at
        /// <paramref name="shoulder"/> goes, all the way out (#3579, the figure's Visual space):
        /// straight ahead, towards the middle at the height of <paramref name="chin"/>, the wrist
        /// PunchReachShare of <paramref name="reach"/> from the shoulder and the mitten beyond it.
        /// </summary>
        public static Vector3 PunchGoal(Vector3 shoulder, float reach, Vector3 chin)
        {
            Vector3 aim = new Vector3(0f, chin.y, Mathf.Max(shoulder.z, chin.z) + 3f * Mathf.Max(0.1f, reach));
            Vector3 direction = (aim - shoulder).normalized;
            return shoulder + direction * (reach * PunchReachShare + HumanRig.MittenOffset);
        }

        /// <summary>
        /// <paramref name="fist"/> (the middle of a fist, in the chest bone's space: the body's
        /// axis along y, the front along +z) moved in front of the body if it is in it (#3579):
        /// forward until it is <paramref name="radius"/> + FistClearance off the axis. On the capsule
        /// the guard's fists - by the chin, a little in from the shoulders - came out at 0.43 from
        /// the axis, deep in the 0.5 of the body, and so did every punch as it started.
        /// </summary>
        public static Vector3 InFrontOfBody(Vector3 fist, float radius)
        {
            float need = radius + FistClearance;
            if (new Vector2(fist.x, fist.z).sqrMagnitude >= need * need)
                return fist;

            if (fist.z < 0f)
            {
                // Behind the shoulders (never in the boxing, but safe): straight out to the side.
                return new Vector3(Mathf.Sign(fist.x == 0f ? 1f : fist.x) * need, fist.y, fist.z);
            }

            return new Vector3(fist.x, fist.y, Mathf.Sqrt(need * need - fist.x * fist.x));
        }

        /// <summary>The figure's arms boxing (#3579): fists by the chin, the punching one straight out as far as the body's is.</summary>
        private void BoxArms(Animator body, bool punching)
        {
            Transform visual = m_Animator.transform;
            Transform head = m_Animator.GetBoneTransform(HumanBodyBones.Head);
            Transform chest = m_Animator.GetBoneTransform(HumanBodyBones.Chest);
            Transform hips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
            if (head == null || chest == null || hips == null)
                return;

            var landmarks = new HumanEmote.Landmarks
            {
                RightShoulder = Local(visual, m_Animator.GetBoneTransform(HumanBodyBones.RightUpperArm)),
                LeftShoulder = Local(visual, m_Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm)),
                Chest = Local(visual, chest),
                Hips = Local(visual, hips),
            };
            Transform eyes = head.Find("Eyes");
            landmarks.Eyes = eyes != null ? Local(visual, eyes) : Local(visual, head) + new Vector3(0f, 0.24f, HumanMeshBuilder.Radius);

            for (int s = 0; s < 2; s++)
            {
                bool right = s == 1;
                float side = right ? 1f : -1f;
                Transform upper = m_Animator.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                Transform lower = m_Animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                Transform hand = m_Animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                if (upper == null || lower == null || hand == null)
                    continue;

                Vector3 shoulder = Local(visual, upper);
                float reach = Vector3.Distance(shoulder, Local(visual, lower)) + Vector3.Distance(Local(visual, lower), Local(visual, hand));
                landmarks.Reach = reach;
                if (!HumanEmote.HandFor(HandPose.Fists, side, landmarks, Time.time, out Vector3 goal, out Vector3 hint))
                    continue;

                float extension = BodyExtension(body, right, punching);
                if (extension > 0f)
                    goal = Vector3.Lerp(goal, PunchGoal(shoulder, reach, landmarks.Eyes + Vector3.down * 0.3f), extension);

                // Never in the belly, at any width: in front of the body, where the chest is now.
                goal = visual.InverseTransformPoint(chest.TransformPoint(InFrontOfBody(chest.InverseTransformPoint(visual.TransformPoint(goal)), HumanMeshBuilder.Radius)));
                Reach(visual, upper, lower, hand, shoulder, goal, hint);

                // The mitten sits along the forearm, not along the line from the shoulder: where it
                // came out, it may still touch the body - then further out by as much, and again.
                for (int pass = 0; pass < 3; pass++)
                {
                    Vector3 mitten = chest.InverseTransformPoint(hand.TransformPoint(new Vector3(side * HumanRig.MittenOffset, 0f, 0f)));
                    Vector3 shift = InFrontOfBody(mitten, HumanMeshBuilder.Radius) - mitten;
                    if (shift.sqrMagnitude < 1e-6f)
                        break;
                    goal += visual.InverseTransformVector(chest.TransformVector(shift));
                    Reach(visual, upper, lower, hand, shoulder, goal, hint);
                }
            }
        }

        /// <summary>The arm at <paramref name="shoulder"/> reaching for <paramref name="goal"/> (the middle of the fist; Visual space).</summary>
        private static void Reach(Transform visual, Transform upper, Transform lower, Transform hand, Vector3 shoulder, Vector3 goal, Vector3 hint)
        {
            // The mitten sits beyond the wrist (HumanRig.MittenOffset): the wrist stops short of the goal.
            Vector3 toGoal = goal - shoulder;
            Vector3 wrist = toGoal.sqrMagnitude > 1e-6f ? goal - toGoal.normalized * HumanRig.MittenOffset : goal;
            HumanActions.SolveArm(shoulder, Local(visual, lower), Local(visual, hand), wrist, hint, out Vector3 elbow, out Vector3 reached);
            Turn(visual, upper, Local(visual, lower) - shoulder, elbow - shoulder);
            Turn(visual, lower, Local(visual, hand) - Local(visual, lower), reached - Local(visual, lower));
        }

        /// <summary>How far the body's fist on that side is out (PunchExtension); the guard's distance is learnt while it does not punch.</summary>
        private float BodyExtension(Animator body, bool right, bool punching)
        {
            Transform upper = body.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform lower = body.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform hand = body.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null)
                return 0f;

            float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            float distance = Vector3.Distance(upper.position, hand.position);
            int index = right ? 1 : 0;
            if (!punching || m_GuardDistance[index] < 0f)
                m_GuardDistance[index] = distance;

            float guard = m_GuardDistance[index];
            if (m_PeakDistance[index] < 0f)
                m_PeakDistance[index] = guard + (reach - guard) * FirstPeakShare;
            if (punching)
                m_PeakDistance[index] = Mathf.Max(m_PeakDistance[index], distance);

            return PunchExtension(distance, guard, m_PeakDistance[index]);
        }

        private static Vector3 Local(Transform visual, Transform bone)
        {
            return visual.InverseTransformPoint(bone.position);
        }

        /// <summary>Turns <paramref name="bone"/> so that <paramref name="from"/> points along <paramref name="to"/> (both Visual space).</summary>
        private static void Turn(Transform visual, Transform bone, Vector3 from, Vector3 to)
        {
            Quaternion delta = Quaternion.FromToRotation(from, to);
            bone.rotation = visual.rotation * (delta * (Quaternion.Inverse(visual.rotation) * bone.rotation));
        }

        private static void FindBones(Animator animator, Transform[] bones)
        {
            for (int i = 0; i < CopiedBones.Length; i++)
                bones[i] = animator != null && animator.isHuman ? animator.GetBoneTransform(CopiedBones[i]) : null;
        }

        /// <summary>
        /// The copy of the drawn weapon's model, hung from the first-person pivot (HeldPivot) on
        /// the mirror's layer, and its grip in the figure's right hand.
        /// </summary>
        private void DrawModel(Held held)
        {
            Transform pivot = PivotOf(held, out GameObject prefab, out Vector3 grip);
            if (pivot == null)
                return;

            if (m_Model == null || m_ModelKind != held || m_ModelPivot != pivot)
            {
                DestroyModel();
                m_Model = new GameObject("Mirror " + held).transform;
                m_Model.SetParent(pivot, false);
                ToolModels.CreateHeld(prefab, m_Model, false, null);
                m_Grip = new GameObject("Grip").transform;
                m_Grip.SetParent(m_Model, false);
                m_Grip.localPosition = grip;
                SetLayer(m_Model);
                m_ModelKind = held;
                m_ModelPivot = pivot;
            }

            m_Model.gameObject.SetActive(true);
            if (m_Actions != null)
                m_Actions.HoldInRightHand(m_Grip);
        }

        /// <summary>
        /// The copy sits where the first-person model is - or nearer the figure's shoulder by as
        /// much as its arm is too short (ReachShift) - and the hand takes it now, after the
        /// figure was placed for this frame.
        /// </summary>
        private void HoldModel()
        {
            if (m_Model == null || m_Grip == null)
                return;

            m_Model.localPosition = Vector3.zero;
            Transform shoulder = m_Animator != null ? m_Animator.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            if (shoulder != null && m_Actions != null)
            {
                float reach = m_Actions.ArmLength + HumanRig.MittenOffset * Mathf.Abs(m_Animator.transform.lossyScale.x);
                m_Model.position += ReachShift(shoulder.position, m_Grip.position, reach);
                m_Actions.HoldNow();
            }
        }

        /// <summary>The first-person pivot of <paramref name="held"/>, its model and where the hand holds it (pivot space).</summary>
        private Transform PivotOf(Held held, out GameObject prefab, out Vector3 grip)
        {
            ToolModels models = ToolModels.Instance;
            switch (held)
            {
                case Held.Hammer:
                    prefab = models != null ? models.SqueakyHammer : null;
                    grip = PlayerBat.HandGrip;
                    return m_Bat != null ? m_Bat.HeldPivot : null;
                case Held.WaterGun:
                    prefab = m_WaterGun != null ? m_WaterGun.HeldModel : null;
                    grip = m_WaterGun != null ? m_WaterGun.HandGrip : Vector3.zero;
                    return m_WaterGun != null ? m_WaterGun.HeldPivot : null;
                case Held.DartBlaster:
                    prefab = m_DartBlaster != null ? m_DartBlaster.HeldModel : null;
                    grip = m_DartBlaster != null ? m_DartBlaster.HandGrip : Vector3.zero;
                    return m_DartBlaster != null ? m_DartBlaster.HeldPivot : null;
                default:
                    prefab = null;
                    grip = Vector3.zero;
                    return null;
            }
        }

        private void DestroyModel()
        {
            if (m_Model != null)
                Object.Destroy(m_Model.gameObject);
            m_Model = null;
            m_Grip = null;
            m_ModelPivot = null;
            m_ModelKind = Held.Nothing;
        }

        private void SetLayer(Transform root)
        {
            if (root != null)
                ToolModels.SetLayer(root.gameObject, m_Layer);
        }
    }
}
