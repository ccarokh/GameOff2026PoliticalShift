using PoliticalShift.Characters;
using PoliticalShift.Tools;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * A dart blaster in a voter's hands: the voter with the blaster carries one all the time
     * (low, pointing at the floor); in a dart battle (Flashmob) everybody who joins pulls one
     * out, raises it and shoots foam darts at the others and at the player - darts of the
     * voter (FoamDart.Launch with the voter as shooter), which never count as the player's.
     *
     * The upper body plays Quaternius' pistol clips (#3556, HumanActions): the blaster held
     * low (PistolIdle) while carried, aimed (PistolAim) in the battle, a recoil on every shot
     * (PistolShoot) and a reload after every ReloadAfter darts (PistolReload), with no shot
     * meanwhile. The blaster sits in the right hand: after the animation it is put at the
     * mitten, pointing at the floor while carried and at the target while aimed. Disarm
     * takes it away (the supervisor collects it) and lets the voter carry on.
     */
    public class VoterBlaster : MonoBehaviour
    {
        /// <summary>Darts of a voter fly slower than the player's: a battle you can follow.</summary>
        public const float DartSpeed = 13f;

        /// <summary>Seconds a battle dart stays in the world.</summary>
        public const float DartLifetime = 6f;

        private static readonly Vector3 MuzzleTip = new(0f, 0.1f, 0.44f);

        /// <summary>Darts between two reloads.</summary>
        public const int ReloadAfter = 6;

        private const float ShootSeconds = 0.4f;
        private const float ReloadSeconds = 1.5f;

        /// <summary>The grip's middle lies this far below the model's origin (m, along its up).</summary>
        private const float GripDrop = 0.05f;

        private VoterNpc m_Voter;
        private Transform m_Pivot;
        private Transform m_Muzzle;
        private Transform m_Hand;
        private Transform m_Forearm;
        private Transform m_Visual;
        private Vector2 m_ShotSeconds = new(0.7f, 1.6f);
        private float m_NextShot;
        private System.Func<Vector3?> m_PickTarget;
        private Vector3 m_AimAt;
        private bool m_HasAim;

        /// <summary>It is out and raised, the voter shoots.</summary>
        public bool IsShooting { get; private set; }

        /// <summary>Taken away (Disarm): no blaster any more.</summary>
        public bool IsDisarmed { get; private set; }

        public VoterNpc Voter => m_Voter;

        /// <summary>Darts shot so far.</summary>
        public int Shots { get; private set; }

        #region Unity Event Functions

        private void Awake()
        {
            m_Voter = GetComponent<VoterNpc>();
            Build();
        }

        private void LateUpdate()
        {
            if (m_Pivot == null)
            {
                return;
            }

            if (!IsShooting)
            {
                // Carried low, pointing at the floor ahead.
                Hold(Quaternion.LookRotation(Quaternion.AngleAxis(40f, transform.right) * transform.forward, Vector3.up));
                return;
            }

            // Raised and aimed: the whole voter turns to the target, the blaster pitches to it.
            if (m_HasAim)
            {
                Vector3 flat = Vector3.ProjectOnPlane(m_AimAt - transform.position, Vector3.up);
                if (flat.sqrMagnitude > 1e-4f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 360f * Time.deltaTime);
                }
            }

            Vector3 to = m_HasAim ? m_AimAt - m_Pivot.position : transform.forward;
            Hold(Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to : transform.forward, Vector3.up));

            m_NextShot -= Time.deltaTime;
            if (m_NextShot <= 0f)
            {
                m_NextShot = FlashmobRules.NextShotSeconds(Random.value, m_ShotSeconds.x, m_ShotSeconds.y);
                Shoot();
                if (Shots % ReloadAfter == 0)
                {
                    // Out of darts: reload, and no shot meanwhile.
                    Actions?.PlayAction(HumanActions.PistolReloadState, ReloadSeconds, 0.12f);
                    m_NextShot = Mathf.Max(m_NextShot, ReloadSeconds + 0.1f);
                }
            }
        }

        private void OnDestroy()
        {
            if (m_Pivot != null)
            {
                Destroy(m_Pivot.gameObject);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Raises the blaster and starts shooting after <paramref name="delay"/> s, at whatever
        /// <paramref name="pickTarget"/> names before each shot (null = nobody, no shot).
        /// </summary>
        public void StartShooting(float delay, System.Func<Vector3?> pickTarget)
        {
            if (IsDisarmed)
            {
                return;
            }

            IsShooting = true;
            m_PickTarget = pickTarget;
            m_NextShot = Mathf.Max(0f, delay);
            m_HasAim = false;
            Actions?.SetLoop(HumanActions.PistolAimState);
            AimAtNext();
        }

        /// <summary>The blaster is taken away: gone from the hands, the voter carries on.</summary>
        public void Disarm()
        {
            if (IsDisarmed)
            {
                return;
            }

            IsDisarmed = true;
            IsShooting = false;
            HumanActions actions = Actions;
            if (actions != null && (actions.Loop == HumanActions.PistolIdleState || actions.Loop == HumanActions.PistolAimState))
            {
                actions.SetLoop(null);
            }
            if (m_Pivot != null)
            {
                Destroy(m_Pivot.gameObject);
                m_Pivot = null;
            }

            m_Voter?.SetHeld(false);
        }

        #endregion

        #region Private Methods

        private HumanActions Actions => m_Voter != null ? m_Voter.Actions : null;

        private void Build()
        {
            m_Pivot = new GameObject("Voter Blaster").transform;
            m_Pivot.SetParent(transform, false);
            ToolModels models = ToolModels.Instance;
            ToolModels.CreateHeld(models != null ? models.DartBlaster : null, m_Pivot, true, null);

            m_Muzzle = new GameObject("Muzzle").transform;
            m_Muzzle.SetParent(m_Pivot, false);
            m_Muzzle.localPosition = MuzzleTip;

            HumanActions actions = Actions;
            if (actions != null)
            {
                var animator = actions.GetComponent<Animator>();
                m_Visual = actions.transform;
                m_Hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                m_Forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                actions.SetLoop(HumanActions.PistolIdleState);
            }
        }

        /// <summary>
        /// The blaster in the right hand, turned to <paramref name="rotation"/>: its grip on the
        /// mitten (the forearm carried on by the mitten's offset). Without a skeleton it sits
        /// at the right side of the body.
        /// </summary>
        private void Hold(Quaternion rotation)
        {
            m_Pivot.rotation = rotation;
            if (m_Hand == null || m_Forearm == null || m_Visual == null)
            {
                Vector2 size = m_Voter != null ? m_Voter.Size : new Vector2(0.6f, 1.7f);
                m_Pivot.position = transform.TransformPoint(new Vector3(0.15f, size.y * 0.5f, size.x * 0.5f + 0.1f));
                return;
            }

            Vector3 along = m_Hand.position - m_Forearm.position;
            float scale = Mathf.Abs(m_Visual.lossyScale.x);
            Vector3 mitten = m_Hand.position + (along.sqrMagnitude > 1e-6f ? along.normalized : transform.forward) * HumanRig.MittenOffset * scale;
            m_Pivot.position = mitten - m_Pivot.up * GripDrop;
        }

        private void AimAtNext()
        {
            Vector3? target = m_PickTarget?.Invoke();
            m_HasAim = target.HasValue;
            if (target.HasValue)
            {
                Vector3 from = m_Muzzle != null ? m_Muzzle.position : transform.position + Vector3.up;
                m_AimAt = FlashmobRules.AimPoint(from, target.Value, DartSpeed, Physics.gravity.y);
            }
        }

        private void Shoot()
        {
            if (!m_HasAim || m_Muzzle == null)
            {
                AimAtNext();
                return;
            }

            ToolModels models = ToolModels.Instance;
            // A little spread: a battle, not a firing squad.
            Vector3 direction = (m_AimAt - m_Muzzle.position).normalized + Random.insideUnitSphere * 0.04f;
            FoamDart.Launch(models != null ? models.FoamDart : null, m_Muzzle.position, direction.normalized * DartSpeed, m_Voter,
                DartLifetime);
            Shots++;
            Actions?.PlayAction(HumanActions.PistolShootState, ShootSeconds);
            AimAtNext();
        }

        #endregion
    }
}
