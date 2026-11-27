using System;
using PoliticalShift.Characters;
using PoliticalShift.Tools;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>What an attack on a guard himself leads to (#3561). Pure C#: tested in GuardHitTests.</summary>
    public static class GuardHitRules
    {
        /// <summary>Seconds he stumbles after a punch or a hammer blow.</summary>
        public const float StaggerSeconds = 0.55f;

        /// <summary>Seconds he flinches after a foam dart.</summary>
        public const float FlinchSeconds = 0.3f;

        /// <summary>Seconds the "!" and the stern face stay after the attack.</summary>
        public const float AlarmSeconds = 4f;

        /// <summary>Seconds he drips after the water stream.</summary>
        public const float DripSeconds = 8f;

        /// <summary>
        /// Whether an attack on him is an arrest: the player's own (a voter's dart is not), not
        /// during a truce, while the election runs and the player is not arrested already. He
        /// can't miss being hit, so his view does not matter - from behind it counts too.
        /// </summary>
        public static bool Arrests(bool truce, bool byPlayer, bool electionRunning, bool alreadyArrested)
        {
            return PlayerWeapons.CountsAsAttack(truce, byPlayer) && electionRunning && !alreadyArrested;
        }

        /// <summary>Whether the attack makes him stumble or flinch (the water only wets him).</summary>
        public static bool Staggers(PlayerAttack attack) => attack != PlayerAttack.Water;

        /// <summary>How long he stumbles or flinches after <paramref name="attack"/> (0 = not at all).</summary>
        public static float StaggerFor(PlayerAttack attack)
        {
            switch (attack)
            {
                case PlayerAttack.Punch:
                case PlayerAttack.Hammer:
                    return StaggerSeconds;
                case PlayerAttack.Dart:
                    return FlinchSeconds;
                default:
                    return 0f;
            }
        }
    }

    /**
     * Makes a guard - the election supervisor or a guard at his post - something the player's
     * weapons hit (#3561, IPlayerAttackTarget): a capsule round his body (without it fists,
     * hammer, water and darts went right through him), and when he is hit he shows it - a
     * stumble after a punch or a blow, a flinch after a dart, dripping after the water - and
     * the red "!" over his head with the stern face (GuardSight.Alarm). What it means for the
     * player is up to the guard: Attacked is raised with the player's eye.
     *
     * Added by the guard scripts themselves (Apply), like the guards' walk.
     */
    [DisallowMultipleComponent]
    public class GuardHitTarget : MonoBehaviour, IPlayerAttackTarget
    {
        /// <summary>His body if no look is built (m): width and height.</summary>
        private static readonly Vector2 DefaultBody = new(0.55f, 1.8f);

        private CapsuleCollider m_Capsule;
        private GuardSight m_Sight;

        /// <summary>Raised with what hit him and the player's eye - after his reaction showed.</summary>
        public event Action<PlayerAttack, Vector3> Attacked;

        /// <summary>The capsule the weapons hit.</summary>
        public CapsuleCollider Capsule => m_Capsule;

        /// <summary>How often he was hit.</summary>
        public int Hits { get; private set; }

        /// <summary>Gives <paramref name="guard"/> a GuardHitTarget (once) that calls <paramref name="attacked"/> when the player hits him.</summary>
        public static GuardHitTarget Apply(Component guard, Action<PlayerAttack, Vector3> attacked)
        {
            if (guard == null)
            {
                return null;
            }

            if (!guard.TryGetComponent(out GuardHitTarget target))
            {
                target = guard.gameObject.AddComponent<GuardHitTarget>();
            }

            target.FitCapsule();
            if (attacked != null)
            {
                target.Attacked += attacked;
            }

            return target;
        }

        public void TakePlayerAttack(PlayerAttack attack, Vector3 playerEye, Vector3 point)
        {
            if (PlayerWeapons.Truce)
            {
                return;
            }

            Hits++;
            ShowHit(attack, playerEye);
            Attacked?.Invoke(attack, playerEye);
        }

        /// <summary>The capsule round the body, sized by the look (its bones) - one capsule, like a voter's.</summary>
        public void FitCapsule()
        {
            if (m_Capsule == null && !TryGetComponent(out m_Capsule))
            {
                m_Capsule = gameObject.AddComponent<CapsuleCollider>();
            }

            Vector2 body = BodyOfLook();
            m_Capsule.radius = body.x * 0.5f;
            m_Capsule.height = Mathf.Max(body.x, body.y);
            m_Capsule.center = new Vector3(0f, m_Capsule.height * 0.5f, 0f);
        }

        private void Awake()
        {
            TryGetComponent(out m_Sight);
        }

        /// <summary>
        /// Width and height of his body (m, in his own scale) from the humanoid bones of his look -
        /// up to the top of the head, as wide as the shoulders and a bit; DefaultBody without a look.
        /// </summary>
        private Vector2 BodyOfLook()
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
            {
                return DefaultBody;
            }

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            float scale = Mathf.Max(0.01f, transform.lossyScale.y);
            if (head == null || left == null || right == null)
            {
                return DefaultBody;
            }

            float shoulders = Vector3.Distance(left.position, right.position) / scale;
            float headBase = (head.position.y - transform.position.y) / scale;
            // The head bone sits at the neck: the head (and the cap) reach about a third above it.
            float height = headBase * 1.3f;
            if (height < 0.8f || height > 3f)
            {
                return DefaultBody;
            }

            return new Vector2(Mathf.Clamp(shoulders * 1.4f, 0.35f, 0.8f), height);
        }

        private void Start()
        {
            // Added in the guard's Start, maybe before his look is built: fit once more now.
            FitCapsule();
        }

        private void ShowHit(PlayerAttack attack, Vector3 playerEye)
        {
            HumanActions actions = GetComponentInChildren<HumanActions>();
            float stagger = GuardHitRules.StaggerFor(attack);
            if (actions != null && stagger > 0f)
            {
                actions.PlayStagger(stagger, attack == PlayerAttack.Dart || UnityEngine.Random.value < 0.5f);
            }

            if (attack == PlayerAttack.Water)
            {
                WaterEffects.AddDrips(transform, m_Capsule != null ? m_Capsule.height : DefaultBody.y);
                Transform drips = transform.Find("Water Drips");
                if (drips != null && Application.isPlaying)
                {
                    // He stays at his post: the drips stop after a while (and may start again).
                    Destroy(drips.gameObject, GuardHitRules.DripSeconds);
                }
            }

            if (m_Sight == null)
            {
                TryGetComponent(out m_Sight);
            }

            if (m_Sight != null)
            {
                m_Sight.Alarm(GuardHitRules.AlarmSeconds);
            }
        }
    }
}
