using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PoliticalShift.Tools
{
    /**
     * The player's invisible body for the fists (#3552): a humanoid figure like the voters', in
     * the look the player wears right now (today's own clothes, #3557, or the costume - as in the
     * mirror), with all of its renderers off. What shows are two ball fists - like the Miis - on
     * the hand bones, a short cuff and the arms in the sleeve colour: the forearm on the forearm
     * bone (wrist to elbow) and the upper arm from the elbow down to a shoulder below the view
     * (ShoulderAnchor), so the arms go along with every punch and always run out of the picture
     * at the bottom. A punch is real mocap: the guard (GuardClip; without one the first frame of
     * the jab, which is a boxing guard), the jab with the left fist and the cross with the right
     * one (UAL Punch_Jab / Punch_Cross).
     *
     * The body hangs from the player camera: shrunk (BodyScale) and placed by its head
     * (HeadOffset), so the fists sit low left and right in the view in guard; the punches of the
     * clips go out at an angle, so the body slides a little sideways with each one (JabShift,
     * CrossShift) and up (JabLift, CrossLift) and the fist lands in the middle of the view. A slide, not a turn: the other
     * fist keeps its distance from the eye. The camera stays where it is.
     *
     * The punch only goes PunchReach of the way of the clip, and after the animation (LateTick)
     * the body is pulled back so that no fist is ever more than MaxReach in front of the eye -
     * nor in a wall or a voter: a sphere of the fist's size, cast from the eye to the fist,
     * stops it at the first surface (ReachLimit).
     *
     * Crouched (#3570, SetCrouch) the legs of the body play the crouch (ToolModels.Crouch) on a
     * layer of their own; the camera, and with it the body, is lower anyway.
     *
     * Every part is on ToolModels.FirstPersonLayer: the mirror doesn't show it - the figure in
     * the mirror takes the body's pose instead (MirrorFigureWeapons).
     *
     * Cost: one Animator with one PlayableGraph and two sphere casts a frame, only while the
     * fists are up.
     */
    public class PlayerFistBody
    {
        /// <summary>Uniform scale of the body: its hands, close to the camera, stay small in the view.</summary>
        public const float BodyScale = 0.5f;

        /// <summary>
        /// How tall the body stands before BodyScale (m, #3630): every look as tall as the fists
        /// were made with. Until VoterNpc.FitBody measured the height right, it shrank every body
        /// to about this - the fists, the arms and the reach keep that size.
        /// </summary>
        public const float FitHeight = 1.667f;

        /// <summary>Where the head of the body sits in camera space: a little in front of and below the eye.</summary>
        public static readonly Vector3 HeadOffset = new(0f, 0.07f, 0.31f);

        /// <summary>How far (m, camera x) the body slides with the jab and the cross at full extension.</summary>
        public const float JabShift = 0.19f;
        public const float CrossShift = -0.14f;

        /// <summary>How far (m, camera y) the body rises with the jab and the cross: the right fist guards lower, so the cross more.</summary>
        public const float JabLift = 0.04f;
        public const float CrossLift = 0.11f;

        /// <summary>How much of the clip's punch is played over the guard (weight of the punch clip): a shorter reach.</summary>
        public const float PunchReach = 0.55f;

        /// <summary>No fist goes further than this in front of the eye (m, camera z).</summary>
        public const float MaxReach = 0.5f;

        /// <summary>Pulled back, the nearest fist still stays this far in front of the eye (m, camera z).</summary>
        public const float MinReach = 0.14f;

        /// <summary>World diameter of a ball fist (m) and of its cuff: big enough to tell how near it is.</summary>
        public const float FistDiameter = 0.11f;
        public const float CuffDiameter = 0.065f;

        /// <summary>World diameter of the forearm and of the upper arm (m).</summary>
        public const float ForearmDiameter = 0.05f;
        public const float UpperArmDiameter = 0.06f;

        /// <summary>Where the right upper arm ends, in camera space - well below the view (the left one mirrored).</summary>
        public static readonly Vector3 ShoulderAnchor = new(0.2f, -0.45f, 0.08f);

        private const float FadeSeconds = 0.07f;

        private readonly Transform m_Camera;
        private readonly CharacterPartCatalog m_Catalog;
        private readonly RaycastHit[] m_Hits = new RaycastHit[8];
        private GameObject m_Root;
        private CharacterAppearance m_Appearance;
        private Animator m_Animator;
        private PlayableGraph m_Graph;
        private AnimationMixerPlayable m_Mixer;
        private AnimationLayerMixerPlayable m_Layers;
        private AvatarMask m_LegsMask;
        private AnimationClipPlayable m_Guard, m_Jab, m_Cross;
        private Vector3 m_HeadInRoot;
        private readonly System.Collections.Generic.List<Mesh> m_Meshes = new();
        private Material m_Material;
        private float m_PunchTime = -1f;
        private bool m_PunchLeft;
        private float m_Speed = 1f;
        private int m_Seed;
        private Arm m_LeftArm, m_RightArm;

        /// <summary>The visible parts of one arm: the bones they follow and the two sleeves.</summary>
        private struct Arm
        {
            public Transform Hand, Elbow;
            public Transform Forearm, ElbowBall, UpperArm;
            public Vector3 Shoulder;
        }

        public PlayerFistBody(Transform camera, CharacterPartCatalog catalog)
        {
            m_Camera = camera;
            m_Catalog = catalog;
        }

        public bool IsBuilt => m_Root != null && m_Animator != null;

        /// <summary>Up and animating (the fists are drawn).</summary>
        public bool IsActive => m_Root != null && m_Root.activeInHierarchy;

        /// <summary>The body's animator (humanoid), null before it is built - the mirror figure copies its pose.</summary>
        public Animator Animator => m_Animator;

        public Transform LeftFist { get; private set; }

        public Transform RightFist { get; private set; }

        /// <summary>The seed of the look it was built with.</summary>
        public int Seed => m_Seed;

        /// <summary>Seconds into the running punch (scaled by the clip speed), -1 if none runs.</summary>
        public float PunchTime => m_PunchTime;

        /// <summary>How far (0..1) the clip of the running punch is - from the clip itself, so it keeps step with the animation; -1 if none runs.</summary>
        public float PunchNormalized { get; private set; } = -1f;

        /// <summary>How far (m, camera z) the body was pulled back this frame (reach, wall).</summary>
        public float PulledBack { get; private set; }

        /// <summary>Camera space of a point of the body given relative to its head (body units), the body slid by <paramref name="shift"/> and raised by <paramref name="lift"/> (m).</summary>
        public static Vector3 ViewOf(Vector3 fromHead, float shift, float lift = 0f)
        {
            return HeadOffset + new Vector3(shift, lift, 0f) + fromHead * BodyScale;
        }

        /// <summary>How far (m) the body has slid with a punch at <paramref name="normalized"/> (0..1) of its clip.</summary>
        public static float ShiftAt(bool left, float normalized)
        {
            return (left ? JabShift : CrossShift) * PunchOut(normalized);
        }

        /// <summary>How far (m) the body has risen with a punch at <paramref name="normalized"/> (0..1) of its clip.</summary>
        public static float LiftAt(bool left, float normalized)
        {
            return (left ? JabLift : CrossLift) * PunchOut(normalized);
        }

        /// <summary>0..1: how far the fist is out at <paramref name="normalized"/> of the clip.</summary>
        private static float PunchOut(float normalized)
        {
            // With the fist: out between 0.08 and 0.23 of the clip (measured), back from 0.35 on.
            float t = Mathf.Clamp01(normalized);
            return Mathf.SmoothStep(0f, 1f, (t - 0.08f) / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.3f));
        }

        /// <summary>
        /// How far (m, camera z) a fist at <paramref name="z"/> in front of the eye may go:
        /// MaxReach, and with something in the way (a sphere of the fist's size cast from the
        /// eye towards the fist, <paramref name="distance"/> m away, stopped after
        /// <paramref name="free"/> m; negative = nothing in the way) only up to that surface.
        /// </summary>
        public static float ReachLimit(float z, float distance, float free)
        {
            float limit = MaxReach;
            if (free >= 0f && distance > 1e-4f && free < distance)
                limit = Mathf.Min(limit, z * free / distance);
            return limit;
        }

        /// <summary>
        /// How far (m) the body is pulled back for fists at <paramref name="leftZ"/> and
        /// <paramref name="rightZ"/> with these limits (ReachLimit) - never so far that a fist
        /// comes nearer than MinReach.
        /// </summary>
        public static float PullBack(float leftZ, float leftLimit, float rightZ, float rightLimit)
        {
            float pull = Mathf.Max(0f, Mathf.Max(leftZ - leftLimit, rightZ - rightLimit));
            float room = Mathf.Max(0f, Mathf.Min(leftZ, rightZ) - MinReach);
            return Mathf.Min(pull, room);
        }

        /// <summary>
        /// Builds the body in the look of <paramref name="seed"/> (again, if it was there), the
        /// clips of <paramref name="models"/>. False without a catalog, a humanoid look or clips.
        /// </summary>
        public bool Build(int seed, ToolModels models)
        {
            return Build(m_Catalog != null ? CharacterGenome.Generate(m_Catalog, seed) : null, models);
        }

        /// <summary>As above, in the look of <paramref name="genome"/> - the player's character (#3666).</summary>
        public bool Build(CharacterGenome genome, ToolModels models)
        {
            Destroy();
            if (genome == null || m_Catalog == null || m_Camera == null || models == null || models.FistJab == null || models.FistCross == null)
                return false;

            m_Seed = genome.Seed;
            m_Root = new GameObject("Fist Body (invisible)");
            m_Root.transform.SetParent(m_Camera, false);
            m_Appearance = m_Root.AddComponent<CharacterAppearance>();
            m_Appearance.Initialize(m_Catalog, genome.Seed);
            m_Appearance.Apply(genome);
            Vector2 fitted = VoterNpc.FitBody(m_Root.transform, m_Appearance, m_Catalog, VoterBodySize.Default);
            Transform look = m_Root.transform.Find("Visual");
            if (look != null && fitted.y > 0f)
            {
                look.localScale *= FitHeight / fitted.y;
            }

            m_Appearance.BuildAvatar();
            m_Root.transform.localScale = Vector3.one * BodyScale;

            Transform visual = m_Root.transform.Find("Visual");
            m_Animator = visual != null ? visual.GetComponent<Animator>() : null;
            if (m_Animator == null || !m_Animator.isHuman)
            {
                Destroy();
                return false;
            }

            // Only the fists and arms show: no renderer of the body, none of the voters' scripts on it.
            foreach (Renderer renderer in m_Root.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            m_Appearance.enabled = false;
            m_Animator.runtimeAnimatorController = null;
            m_Animator.applyRootMotion = false;
            m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            BuildGraph(models);
            BuildFists();
            ToolModels.SetLayer(m_Root, ToolModels.FirstPersonLayer(m_Camera.gameObject.layer));

            // The head in root space in guard, measured once: the body is placed by it.
            m_Graph.Evaluate(0f);
            m_HeadInRoot = m_Root.transform.InverseTransformPoint(m_Animator.GetBoneTransform(HumanBodyBones.Head).position);
            Place(0f, Vector3.zero);
            return true;
        }

        /// <summary>Up (true): the body animates; down (false): it stops and is hidden.</summary>
        public void SetActive(bool active)
        {
            if (m_Root == null)
                return;

            if (m_Root.activeSelf != active)
                m_Root.SetActive(active);
            if (m_Animator != null)
                m_Animator.enabled = active;
            if (!m_Graph.IsValid())
                return;

            if (active && !m_Graph.IsPlaying())
                m_Graph.Play();
            else if (!active && m_Graph.IsPlaying())
                m_Graph.Stop();
        }

        /// <summary>Starts a punch: the jab with the left fist, the cross with the right one, at <paramref name="speed"/>.</summary>
        public void Punch(bool left, float speed)
        {
            if (!m_Graph.IsValid())
                return;

            m_PunchLeft = left;
            m_Speed = Mathf.Max(0.1f, speed);
            m_PunchTime = 0f;
            PunchNormalized = 0f;
            AnimationClipPlayable clip = left ? m_Jab : m_Cross;
            clip.SetTime(0f);
            clip.SetSpeed(m_Speed);
        }

        /// <summary>Where the clip of the running (or last) punch is (s of the clip) and how fast it plays.</summary>
        public Vector2 PunchClip
        {
            get
            {
                if (!m_Graph.IsValid())
                    return Vector2.zero;
                AnimationClipPlayable clip = m_PunchLeft ? m_Jab : m_Cross;
                return new Vector2((float)clip.GetTime(), (float)clip.GetSpeed());
            }
        }

        /// <summary>Length (s, at clip speed 1) of the punch of that hand.</summary>
        public float ClipLength(bool left)
        {
            if (!m_Graph.IsValid())
                return 0f;
            AnimationClipPlayable clip = left ? m_Jab : m_Cross;
            return clip.GetAnimationClip() != null ? clip.GetAnimationClip().length : 0f;
        }

        /// <summary>One frame: the weights of guard and punch, the slide into the punch, the drop while drawing (camera space).</summary>
        public void Tick(float dt, Vector3 drop)
        {
            if (!m_Graph.IsValid())
                return;

            float punchWeight = 0f;
            float shift = 0f;
            float lift = 0f;
            if (m_PunchTime >= 0f)
            {
                m_PunchTime += dt;
                float clipLength = ClipLength(m_PunchLeft);
                float length = clipLength / m_Speed;
                AnimationClipPlayable clip = m_PunchLeft ? m_Jab : m_Cross;
                float normalized = clipLength > 0f ? (float)clip.GetTime() / clipLength : 1f;
                PunchNormalized = Mathf.Clamp01(normalized);
                if (normalized >= 1f)
                {
                    m_PunchTime = -1f;
                    PunchNormalized = -1f;
                }
                else
                {
                    float played = normalized * length;
                    float fadeIn = Mathf.Clamp01(played / FadeSeconds + 0.25f);
                    float fadeOut = Mathf.Clamp01((length - played) / FadeSeconds);
                    punchWeight = Mathf.Min(fadeIn, fadeOut) * PunchReach;
                    shift = ShiftAt(m_PunchLeft, normalized);
                    lift = LiftAt(m_PunchLeft, normalized);
                }
            }

            m_Mixer.SetInputWeight(0, 1f - punchWeight);
            m_Mixer.SetInputWeight(1, m_PunchLeft ? punchWeight : 0f);
            m_Mixer.SetInputWeight(2, m_PunchLeft ? 0f : punchWeight);
            Place(shift, drop + Vector3.up * lift);
        }

        /// <summary>
        /// After the animation: pulls the body back so that no fist is further than MaxReach
        /// in front of the eye or in a wall (ReachLimit), then lays the sleeves along the arms.
        /// </summary>
        public void LateTick()
        {
            if (!IsBuilt || !m_Root.activeInHierarchy || LeftFist == null || RightFist == null)
                return;

            Vector3 left = m_Camera.InverseTransformPoint(LeftFist.position);
            Vector3 right = m_Camera.InverseTransformPoint(RightFist.position);
            PulledBack = PullBack(left.z, Limit(LeftFist.position, left.z), right.z, Limit(RightFist.position, right.z));
            if (PulledBack > 0f)
                m_Root.transform.localPosition -= Vector3.forward * PulledBack;

            LaySleeves(ref m_LeftArm);
            LaySleeves(ref m_RightArm);
        }

        /// <summary>How far (0..1) the legs crouch (#3570): the weight of the crouch layer.</summary>
        public void SetCrouch(float weight)
        {
            if (m_Layers.IsValid() && m_Layers.GetInputCount() > 1)
                m_Layers.SetInputWeight(1, Mathf.Clamp01(weight));
        }

        /// <summary>How far the legs crouch right now (0..1).</summary>
        public float Crouch => m_Layers.IsValid() && m_Layers.GetInputCount() > 1 ? m_Layers.GetInputWeight(1) : 0f;

        public void Destroy()
        {
            if (m_Graph.IsValid())
                m_Graph.Destroy();
            if (m_LegsMask != null)
                Object.Destroy(m_LegsMask);
            m_LegsMask = null;
            if (m_Root != null)
                Object.Destroy(m_Root);
            foreach (Mesh mesh in m_Meshes)
                if (mesh != null)
                    Object.Destroy(mesh);
            m_Meshes.Clear();
            m_Root = null;
            m_Animator = null;
            LeftFist = RightFist = null;
            m_LeftArm = m_RightArm = default;
            m_PunchTime = -1f;
        }

        /// <summary>The root so that the head sits at HeadOffset (plus the drop), slid sideways by <paramref name="shift"/>.</summary>
        private void Place(float shift, Vector3 drop)
        {
            m_Root.transform.localRotation = Quaternion.identity;
            m_Root.transform.localPosition = HeadOffset + drop + Vector3.right * shift - m_HeadInRoot * BodyScale;
        }

        /// <summary>ReachLimit for a fist at <paramref name="fist"/> (world), <paramref name="z"/> in front of the eye.</summary>
        private float Limit(Vector3 fist, float z)
        {
            Vector3 eye = m_Camera.position;
            Vector3 to = fist - eye;
            float distance = to.magnitude;
            float free = -1f;
            if (distance > 1e-3f)
            {
                // The sphere starts at the eye: what it starts in (the player's own capsule) doesn't count.
                int count = Physics.SphereCastNonAlloc(eye, FistDiameter * 0.5f, to / distance, m_Hits, distance, ToolModels.SolidMask,
                    QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    if (m_Hits[i].distance <= 0f)
                        continue;
                    free = free < 0f ? m_Hits[i].distance : Mathf.Min(free, m_Hits[i].distance);
                }
            }

            return ReachLimit(z, distance, free);
        }

        private void BuildGraph(ToolModels models)
        {
            m_Graph = PlayableGraph.Create("Fist Body");
            m_Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(m_Graph, "Fist Body", m_Animator);
            m_Mixer = AnimationMixerPlayable.Create(m_Graph, 3);

            // Over the fists, the legs crouched (#3570) - weight 0 while standing.
            m_Layers = AnimationLayerMixerPlayable.Create(m_Graph, models.Crouch != null ? 2 : 1);
            m_Graph.Connect(m_Mixer, 0, m_Layers, 0);
            m_Layers.SetInputWeight(0, 1f);
            if (models.Crouch != null)
            {
                var crouch = AnimationClipPlayable.Create(m_Graph, models.Crouch);
                crouch.SetApplyFootIK(false);
                m_Graph.Connect(crouch, 0, m_Layers, 1);
                m_Layers.SetInputWeight(1, 0f);
                m_LegsMask = LegsMask();
                m_Layers.SetLayerMaskFromAvatarMask(1, m_LegsMask);
            }

            output.SetSourcePlayable(m_Layers);

            // The guard: its own clip (a boxing stance later), or the first frame of the jab, held.
            AnimationClip guardClip = models.FistGuard != null ? models.FistGuard : models.FistJab;
            m_Guard = AnimationClipPlayable.Create(m_Graph, guardClip);
            m_Guard.SetApplyFootIK(false);
            if (models.FistGuard == null)
            {
                m_Guard.SetTime(0f);
                m_Guard.SetSpeed(0f);
            }

            m_Jab = AnimationClipPlayable.Create(m_Graph, models.FistJab);
            m_Cross = AnimationClipPlayable.Create(m_Graph, models.FistCross);
            m_Jab.SetApplyFootIK(false);
            m_Cross.SetApplyFootIK(false);
            m_Graph.Connect(m_Guard, 0, m_Mixer, 0);
            m_Graph.Connect(m_Jab, 0, m_Mixer, 1);
            m_Graph.Connect(m_Cross, 0, m_Mixer, 2);
            m_Mixer.SetInputWeight(0, 1f);
        }

        /// <summary>A humanoid mask of just the legs (made at runtime - no asset).</summary>
        private static AvatarMask LegsMask()
        {
            var mask = new AvatarMask { name = "Fist Body Legs" };
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftLeg || part == AvatarMaskBodyPart.RightLeg
                                                     || part == AvatarMaskBodyPart.LeftFootIK || part == AvatarMaskBodyPart.RightFootIK);
            }

            return mask;
        }

        /// <summary>A ball on each hand, a little beyond the wrist like the voters' mittens, a cuff behind it and the arm.</summary>
        private void BuildFists()
        {
            (PaletteColor sleeve, PaletteColor hand) = SleeveParts.ColoursOf(m_Appearance.Genome, m_Catalog);

            m_Material = m_Catalog.PaletteMaterial;
            // The cuff and the arm in the colour of the sleeve (the shirt, or the costume's arms): it tells the fist from the sleeve.
            RightFist = BuildFist(HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm, 1f, hand, sleeve, "Right Fist", ref m_RightArm);
            LeftFist = BuildFist(HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm, -1f, hand, sleeve, "Left Fist", ref m_LeftArm);
        }

        private Transform BuildFist(HumanBodyBones handBone, HumanBodyBones lowerArm, float side, PaletteColor colour, PaletteColor cuffColour, string fistName,
            ref Arm armParts)
        {
            Transform hand = m_Animator.GetBoneTransform(handBone);
            Transform arm = m_Animator.GetBoneTransform(lowerArm);
            if (hand == null)
                return null;

            // Beyond the wrist along the hand bone (the bones are built without rotation, T-pose).
            var fist = new GameObject(fistName).transform;
            fist.SetParent(hand, false);
            fist.localPosition = Vector3.right * (side * HumanRig.MittenOffset);
            fist.localRotation = Quaternion.identity;
            AddPart(fist, "Ball", PrimitiveType.Sphere, colour, Vector3.one * FistDiameter);

            if (arm != null)
            {
                var cuff = new GameObject("Cuff").transform;
                cuff.SetParent(hand, false);
                Vector3 toArm = hand.InverseTransformPoint(arm.position).normalized;
                cuff.localPosition = toArm * (CuffDiameter * 0.5f / Mathf.Max(1e-4f, hand.lossyScale.x));
                cuff.localRotation = Quaternion.FromToRotation(Vector3.forward, toArm);
                AddPart(cuff, "Cuff", PrimitiveType.Sphere, cuffColour, new Vector3(1f, 1f, 1.25f) * CuffDiameter);

                // The arm: laid along the bones every frame (LaySleeves), under the root so it hides with the body.
                armParts.Hand = hand;
                armParts.Elbow = arm;
                armParts.Shoulder = new Vector3(ShoulderAnchor.x * side, ShoulderAnchor.y, ShoulderAnchor.z);
                armParts.Forearm = AddPart(m_Root.transform, fistName + " Forearm", PrimitiveType.Cylinder, cuffColour, Vector3.one);
                armParts.ElbowBall = AddPart(m_Root.transform, fistName + " Elbow", PrimitiveType.Sphere, cuffColour, Vector3.one);
                armParts.UpperArm = AddPart(m_Root.transform, fistName + " Upper Arm", PrimitiveType.Cylinder, cuffColour, Vector3.one);
            }

            return fist;
        }

        /// <summary>The forearm from the wrist to the elbow, the upper arm from there to the shoulder below the view.</summary>
        private void LaySleeves(ref Arm arm)
        {
            if (arm.Forearm == null)
                return;

            Vector3 wrist = arm.Hand.position;
            Vector3 elbow = arm.Elbow.position;
            Vector3 shoulder = m_Camera.TransformPoint(arm.Shoulder);
            // World sizes, scaled like the camera (1 in the game); the parts hang under the root.
            float scale = m_Camera.lossyScale.x;
            float root = Mathf.Max(1e-4f, m_Root.transform.lossyScale.x);
            SleeveParts.Lay(arm.Forearm, wrist, elbow, ForearmDiameter * scale, root);
            SleeveParts.Lay(arm.UpperArm, elbow, shoulder, UpperArmDiameter * scale, root);
            arm.ElbowBall.position = elbow;
            arm.ElbowBall.localScale = Vector3.one * (Mathf.Lerp(ForearmDiameter, UpperArmDiameter, 0.5f) * scale / root);
        }

        /// <summary>A sphere or cylinder in <paramref name="colour"/> of the palette under <paramref name="parent"/>, <paramref name="size"/> m in the world.</summary>
        private Transform AddPart(Transform parent, string partName, PrimitiveType shape, PaletteColor colour, Vector3 size)
        {
            return SleeveParts.AddPart(parent, partName, shape, colour, size, m_Material, m_Meshes);
        }
    }
}
