using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * The ragdoll of a humanoid capsule character (#3495): built from the skeleton of
     * CharacterAppearance the first time it is needed, 11 bodies - hips, chest, head,
     * upper and lower arms and legs - with colliders and character joints. Hands, feet,
     * spine and neck follow their bodies.
     *
     * - Fall: the animator stops, the bodies get physics and a push (the hit's direction).
     *   The colliders never touch their own ragdoll, other ragdolls or the colliders handed
     *   in (the player, the voters): a body on the floor is no obstacle, and several of
     *   them on top of each other don't fight.
     * - Once it has settled (or after MaxFallSeconds) the pose freezes: no twitching.
     * - Recover: the character's root moves to where the hips lie - the body stays where it
     *   is - and the animator takes over again, blended from the lying pose over a moment.
     *   That is the getting up, without a jump.
     *
     * Lives on "Visual", next to the Animator.
     */
    public class HumanRagdoll : MonoBehaviour
    {
        enum Phase { Off, Falling, Frozen, Recovering }

        const float SettleSpeed = 0.08f;
        const float MinFallSeconds = 0.8f;
        const float MaxFallSeconds = 3f;

        static readonly List<HumanRagdoll> s_Down = new();

        // Body definitions: bone, parent body (index into this list, -1 = none), mass.
        static readonly (int bone, int parent, float mass)[] Bodies =
        {
            (HumanRig.Hips, -1, 12f),
            (HumanRig.Chest, 0, 12f),
            (HumanRig.Head, 1, 5f),
            (HumanRig.LeftUpperArm, 1, 2f),
            (HumanRig.LeftLowerArm, 3, 1.5f),
            (HumanRig.RightUpperArm, 1, 2f),
            (HumanRig.RightLowerArm, 5, 1.5f),
            (HumanRig.LeftUpperLeg, 0, 5f),
            (HumanRig.LeftLowerLeg, 7, 3f),
            (HumanRig.RightUpperLeg, 0, 5f),
            (HumanRig.RightLowerLeg, 9, 3f),
        };

        Transform[] m_Bones;
        Rigidbody[] m_Bodies;
        Collider[] m_Colliders;
        Animator m_Animator;
        Phase m_Phase;
        float m_PhaseTime;
        float m_BlendSeconds;
        Quaternion[] m_FrozenRotations;
        Vector3 m_FrozenHipsPosition;

        /// <summary>True from Fall until the getting up is over.</summary>
        public bool IsDown => m_Phase == Phase.Falling || m_Phase == Phase.Frozen;

        /// <summary>True while the animator blends back in after Recover.</summary>
        public bool IsRecovering => m_Phase == Phase.Recovering;

        public IReadOnlyList<Rigidbody> RigidBodies => m_Bodies;

        public IReadOnlyList<Collider> Colliders => m_Colliders;

        /// <summary>The ragdoll of <paramref name="appearance"/>, built on first use; null for a look without skeleton.</summary>
        public static HumanRagdoll Ensure(CharacterAppearance appearance)
        {
            if (appearance == null || appearance.Bones == null || appearance.TPose == null)
                return null;

            Transform visual = appearance.Bones[HumanRig.Hips].parent;
            if (visual.TryGetComponent(out HumanRagdoll ragdoll))
                return ragdoll;

            ragdoll = visual.gameObject.AddComponent<HumanRagdoll>();
            ragdoll.Build(appearance);
            return ragdoll;
        }

        /// <summary>Lets <paramref name="other"/> pass through every ragdoll that is down right now, e.g. a voter that just came in.</summary>
        public static void IgnoreForAllDown(Collider other)
        {
            if (other == null)
                return;
            foreach (HumanRagdoll ragdoll in s_Down)
                ragdoll.Ignore(other);
        }

        /// <summary>
        /// Falls over: physics on, <paramref name="push"/> (velocity change, m/s) on hips and
        /// chest. <paramref name="ignore"/>: colliders the body must not collide with.
        /// </summary>
        public void Fall(Vector3 push, IEnumerable<Collider> ignore)
        {
            if (m_Animator != null)
                m_Animator.enabled = false;

            foreach (Collider part in m_Colliders)
                part.enabled = true;

            if (ignore != null)
            {
                foreach (Collider other in ignore)
                    Ignore(other);
            }

            foreach (HumanRagdoll other in s_Down)
            {
                if (other == this)
                    continue;
                foreach (Collider part in other.m_Colliders)
                    Ignore(part);
            }

            for (int i = 0; i < m_Bodies.Length; i++)
            {
                Rigidbody body = m_Bodies[i];
                body.isKinematic = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            m_Bodies[0].AddForce(push, ForceMode.VelocityChange);
            m_Bodies[1].AddForce(push * 1.2f, ForceMode.VelocityChange);

            if (!s_Down.Contains(this))
                s_Down.Add(this);
            m_Phase = Phase.Falling;
            m_PhaseTime = 0f;
        }

        /// <summary>
        /// Gets up: the root of the character (the parent of "Visual") moves under the hips,
        /// the body stays in place, and the animator blends in over <paramref name="seconds"/>.
        /// Returns the root's new position.
        /// </summary>
        public Vector3 Recover(float seconds)
        {
            Freeze();
            foreach (Collider part in m_Colliders)
                part.enabled = false;
            s_Down.Remove(this);

            Transform root = transform.parent != null ? transform.parent : transform;
            Vector3 hips = m_Bones[HumanRig.Hips].position;
            var target = new Vector3(hips.x, root.position.y, hips.z);

            // Move the root, but keep every bone where it lies.
            var positions = new Vector3[m_Bones.Length];
            var rotations = new Quaternion[m_Bones.Length];
            for (int i = 0; i < m_Bones.Length; i++)
            {
                positions[i] = m_Bones[i].position;
                rotations[i] = m_Bones[i].rotation;
            }

            root.position = target;
            for (int i = 0; i < m_Bones.Length; i++)
                m_Bones[i].SetPositionAndRotation(positions[i], rotations[i]);

            m_FrozenRotations = new Quaternion[m_Bones.Length];
            for (int i = 0; i < m_Bones.Length; i++)
                m_FrozenRotations[i] = m_Bones[i].localRotation;
            m_FrozenHipsPosition = m_Bones[HumanRig.Hips].localPosition;

            if (m_Animator != null)
                m_Animator.enabled = true;
            m_BlendSeconds = Mathf.Max(0.01f, seconds);
            m_Phase = Phase.Recovering;
            m_PhaseTime = 0f;
            return target;
        }

        void FixedUpdate()
        {
            if (m_Phase != Phase.Falling)
                return;

            m_PhaseTime += Time.fixedDeltaTime;
            if (m_PhaseTime < MinFallSeconds)
                return;

            bool settled = true;
            foreach (Rigidbody body in m_Bodies)
            {
                if (body.linearVelocity.sqrMagnitude > SettleSpeed * SettleSpeed)
                {
                    settled = false;
                    break;
                }
            }

            if (settled || m_PhaseTime >= MaxFallSeconds)
                Freeze();
        }

        void LateUpdate()
        {
            if (m_Phase != Phase.Recovering)
                return;

            // After the animator: from the frozen lying pose to the animated one.
            m_PhaseTime += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_PhaseTime / m_BlendSeconds));
            for (int i = 0; i < m_Bones.Length; i++)
                m_Bones[i].localRotation = Quaternion.Slerp(m_FrozenRotations[i], m_Bones[i].localRotation, t);
            Transform hips = m_Bones[HumanRig.Hips];
            hips.localPosition = Vector3.Lerp(m_FrozenHipsPosition, hips.localPosition, t);

            if (t >= 1f)
                m_Phase = Phase.Off;
        }

        void OnDisable()
        {
            s_Down.Remove(this);
        }

        void Freeze()
        {
            foreach (Rigidbody body in m_Bodies)
                body.isKinematic = true;
            if (m_Phase == Phase.Falling)
                m_Phase = Phase.Frozen;
        }

        void Ignore(Collider other)
        {
            if (other == null)
                return;
            foreach (Collider part in m_Colliders)
            {
                if (part != other)
                    Physics.IgnoreCollision(part, other, true);
            }
        }

        void Build(CharacterAppearance appearance)
        {
            m_Animator = GetComponent<Animator>();
            m_Bones = new Transform[HumanRig.BoneCount];
            for (int i = 0; i < HumanRig.BoneCount; i++)
                m_Bones[i] = appearance.Bones[i];
            IReadOnlyList<Vector3> pose = appearance.TPose;

            m_Bodies = new Rigidbody[Bodies.Length];
            m_Colliders = new Collider[Bodies.Length];
            for (int i = 0; i < Bodies.Length; i++)
            {
                (int bone, int parent, float mass) = Bodies[i];
                GameObject go = m_Bones[bone].gameObject;
                Collider part = AddCollider(go, bone, pose);
                part.enabled = false;
                m_Colliders[i] = part;

                Rigidbody body = go.AddComponent<Rigidbody>();
                body.mass = mass;
                body.isKinematic = true;
                body.linearDamping = 0.3f;
                body.angularDamping = 1.5f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.solverIterations = 12;
                body.solverVelocityIterations = 4;
                body.maxDepenetrationVelocity = 1f;
                m_Bodies[i] = body;

                if (parent >= 0)
                    AddJoint(go, bone, m_Bodies[parent]);
            }

            // A ragdoll never collides with itself: neighbouring parts overlap at the joints.
            for (int a = 0; a < m_Colliders.Length; a++)
            {
                for (int b = a + 1; b < m_Colliders.Length; b++)
                    Physics.IgnoreCollision(m_Colliders[a], m_Colliders[b], true);
            }
        }

        /// <summary>The collider of a body, sized from the T-pose (kit units, in the bone's space).</summary>
        static Collider AddCollider(GameObject go, int bone, IReadOnlyList<Vector3> pose)
        {
            switch (bone)
            {
                case HumanRig.Hips:
                {
                    var sphere = go.AddComponent<SphereCollider>();
                    sphere.radius = 0.46f;
                    sphere.center = new Vector3(0f, 0.08f, 0f);
                    return sphere;
                }
                case HumanRig.Chest:
                {
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.radius = 0.45f;
                    capsule.height = 0.95f;
                    capsule.center = new Vector3(0f, -0.05f, 0f);
                    return capsule;
                }
                case HumanRig.Head:
                {
                    var sphere = go.AddComponent<SphereCollider>();
                    sphere.radius = 0.45f;
                    sphere.center = new Vector3(0f, 0.2f, 0f);
                    return sphere;
                }
                case HumanRig.LeftUpperArm:
                case HumanRig.RightUpperArm:
                case HumanRig.LeftLowerArm:
                case HumanRig.RightLowerArm:
                {
                    int next = bone + 1; // lower arm after upper arm, hand after lower arm
                    float length = Vector3.Distance(pose[bone], pose[next]) + (bone == HumanRig.LeftLowerArm || bone == HumanRig.RightLowerArm ? 0.12f : 0f);
                    float side = pose[next].x < pose[bone].x ? -1f : 1f;
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.direction = 0;
                    capsule.radius = 0.08f;
                    capsule.height = length + 0.16f;
                    capsule.center = new Vector3(side * length * 0.5f, 0f, 0f);
                    return capsule;
                }
                default:
                {
                    // Upper and lower legs: down to the next bone (the foot gets its shoe added).
                    int next = bone + 1;
                    float length = Vector3.Distance(pose[bone], pose[next]) + (bone == HumanRig.LeftLowerLeg || bone == HumanRig.RightLowerLeg ? 0.06f : 0f);
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.radius = 0.1f;
                    capsule.height = length + 0.2f;
                    capsule.center = new Vector3(0f, -length * 0.5f, 0f);
                    return capsule;
                }
            }
        }

        /// <summary>A character joint to the parent body with limits that keep the pose human (T-pose axes).</summary>
        static void AddJoint(GameObject go, int bone, Rigidbody parent)
        {
            var joint = go.AddComponent<CharacterJoint>();
            joint.connectedBody = parent;
            joint.enableProjection = true;
            joint.projectionDistance = 0.05f;
            joint.enablePreprocessing = false;

            Vector3 axis, swing;
            float low, high, swing1, swing2;
            switch (bone)
            {
                case HumanRig.Chest:
                case HumanRig.Head:
                    axis = Vector3.right; swing = Vector3.forward; low = -25f; high = 25f; swing1 = 20f; swing2 = 20f;
                    break;
                case HumanRig.LeftUpperArm:
                case HumanRig.RightUpperArm:
                    axis = bone == HumanRig.LeftUpperArm ? Vector3.left : Vector3.right; swing = Vector3.forward; low = -30f; high = 30f; swing1 = 80f; swing2 = 80f;
                    break;
                case HumanRig.LeftLowerArm:
                case HumanRig.RightLowerArm:
                    axis = Vector3.up; swing = Vector3.forward; low = bone == HumanRig.LeftLowerArm ? -110f : 0f; high = bone == HumanRig.LeftLowerArm ? 0f : 110f; swing1 = 5f; swing2 = 5f;
                    break;
                case HumanRig.LeftUpperLeg:
                case HumanRig.RightUpperLeg:
                    axis = Vector3.right; swing = Vector3.forward; low = -80f; high = 30f; swing1 = 25f; swing2 = 15f;
                    break;
                default:
                    // Knees bend one way only.
                    axis = Vector3.right; swing = Vector3.forward; low = 0f; high = 110f; swing1 = 5f; swing2 = 5f;
                    break;
            }

            joint.axis = axis;
            joint.swingAxis = swing;
            joint.lowTwistLimit = new SoftJointLimit { limit = low };
            joint.highTwistLimit = new SoftJointLimit { limit = high };
            joint.swing1Limit = new SoftJointLimit { limit = swing1 };
            joint.swing2Limit = new SoftJointLimit { limit = swing2 };
        }
    }
}
