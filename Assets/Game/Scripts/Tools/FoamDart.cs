using System;
using Player;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * A foam dart in flight and on the floor (#3550): a real projectile with a Rigidbody,
     * shot by the dart blaster (PlayerDartBlaster) - or by anything else that calls Launch.
     *
     * - It flies visibly, nose first, with a short trail, and falls a little.
     * - The first thing it touches decides: a voter is nerfed (VoterNpc.TakeNerf - annoyed,
     *   it walks home); anything else just stops it. After that first touch the dart is
     *   spent: it bounces off, rolls and lies there, and does nothing more.
     * - Every first touch is announced (Hit - the dart, what it touched, the voter or null,
     *   the reaction), so other code can listen for dart hits. A hit that nerfed somebody is
     *   reported like a hammer blow (PlayerWeapons.ReportAttack) if the player shot it.
     * - Something on the voter may take the hit instead (IDartHitHandler), and during a truce
     *   (PlayerWeapons.Truce) a dart nerfs nobody.
     * - It despawns after its Lifetime (ProjectileRules.IsDue), and at most MaxLying darts
     *   exist at once (ProjectileLitter): a new one beyond that removes the oldest.
     *
     * The model is the FoamDart prefab (ToolModels); this component, the collider and the
     * Rigidbody are added at runtime. Darts sit on the "Ignore Raycast" layer, so lying ones
     * never block the player's interaction ray.
     */
    [RequireComponent(typeof(Rigidbody))]
    public class FoamDart : MonoBehaviour
    {
        /// <summary>Default seconds a dart stays in the world.</summary>
        public const float DefaultLifetime = 10f;

        /// <summary>Default most darts in the world at once.</summary>
        public const int DefaultMaxLying = 20;

        /// <summary>How much bigger than the model (7 cm) a dart is shown - small things fly by unseen.</summary>
        public const float Scale = 1.6f;

        private const float TrailSeconds = 0.18f;

        private static readonly ProjectileLitter<FoamDart> s_Litter = new(DefaultMaxLying);
        private static PhysicsMaterial s_Bouncy;

        private Rigidbody m_Body;
        private TrailRenderer m_Trail;
        private Component m_Shooter;
        private bool m_ShotByPlayer;
        private float m_Age;

        /// <summary>Seconds until it despawns (from the launch).</summary>
        public float Lifetime { get; private set; } = DefaultLifetime;

        /// <summary>True after the first touch: it does nothing more.</summary>
        public bool IsSpent { get; private set; }

        /// <summary>Who shot it (the player, a voter, or null).</summary>
        public Component Shooter => m_Shooter;

        /// <summary>The player shot it.</summary>
        public bool IsShotByPlayer => m_ShotByPlayer;

        /// <summary>Darts in the world right now.</summary>
        public static int LyingCount => s_Litter.Count;

        /// <summary>The most darts in the world at once (at least 1); more push out the oldest.</summary>
        public static int MaxLying
        {
            get => s_Litter.Cap;
            set => s_Litter.Cap = value;
        }

        /// <summary>Raised on the first touch of every dart: the dart, what it touched, the voter (or null) and the voter's reaction.</summary>
        public static event Action<FoamDart, Collider, VoterNpc, HitReaction> Hit;

        #region Public Methods

        /// <summary>
        /// A new dart from <paramref name="prefab"/> at <paramref name="position"/>, flying with
        /// <paramref name="velocity"/>, gone after <paramref name="lifetime"/> s. Collisions
        /// with <paramref name="shooter"/>'s colliders are ignored. Returns the dart.
        /// </summary>
        public static FoamDart Launch(GameObject prefab, Vector3 position, Vector3 velocity, Component shooter, float lifetime)
        {
            Quaternion rotation = velocity.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(velocity) : Quaternion.identity;
            GameObject go = prefab != null ? Instantiate(prefab, position, rotation) : new GameObject("FoamDart");
            go.name = "FoamDart";
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * Scale;
            go.layer = LayerMask.NameToLayer("Ignore Raycast");

            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.02f;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // A little thicker than the foam: a forgiving aim.
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = 0.012f;
            capsule.height = 0.074f;
            capsule.center = new Vector3(0f, 0f, 0.037f);
            capsule.sharedMaterial = Bouncy;

            var dart = go.AddComponent<FoamDart>();
            dart.m_Body = body;
            dart.m_Shooter = shooter;
            dart.m_ShotByPlayer = shooter is PlayerController;
            dart.Lifetime = lifetime;
            if (shooter != null)
            {
                foreach (Collider own in shooter.GetComponentsInChildren<Collider>())
                {
                    Physics.IgnoreCollision(capsule, own);
                }
            }

            dart.AddTrail();
            body.linearVelocity = velocity;

            foreach (FoamDart old in s_Litter.Add(dart))
            {
                if (old != null)
                {
                    Destroy(old.gameObject);
                }
            }

            return dart;
        }

        /// <summary>Removes every dart from the world (e.g. a new level).</summary>
        public static void ClearAll()
        {
            foreach (FoamDart dart in FindObjectsByType<FoamDart>(FindObjectsSortMode.None))
            {
                Destroy(dart.gameObject);
            }

            s_Litter.Clear();
        }

        #endregion

        #region Unity Event Functions

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Litter.Clear();
            s_Litter.Cap = DefaultMaxLying;
            Hit = null;
        }

        private void Update()
        {
            m_Age += Time.deltaTime;
            if (ProjectileRules.IsDue(m_Age, Lifetime))
            {
                Destroy(gameObject);
            }
        }

        private void FixedUpdate()
        {
            // In flight it points where it flies, like a dart with fins.
            if (!IsSpent && m_Body != null && m_Body.linearVelocity.sqrMagnitude > 1f)
            {
                m_Body.MoveRotation(Quaternion.LookRotation(m_Body.linearVelocity));
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsSpent)
            {
                return;
            }

            IsSpent = true;
            if (m_Trail != null)
            {
                m_Trail.emitting = false;
            }

            Collider other = collision.collider;
            VoterNpc voter = other != null ? other.GetComponentInParent<VoterNpc>() : null;
            HitReaction reaction = HitReaction.Ignored;
            // Something on the voter may handle the hit itself; during a truce a dart nerfs nobody.
            bool handled = voter != null && voter.TryGetComponent(out IDartHitHandler handler) && handler.HandleDartHit(this);
            if (voter != null && !handled && !PlayerWeapons.Truce)
            {
                Vector3 from = m_Shooter != null ? m_Shooter.transform.position : transform.position - transform.forward;
                reaction = voter.TakeNerf(from);
                if (m_ShotByPlayer)
                {
                    PlayerCamera eye = ((PlayerController)m_Shooter).Camera;
                    PlayerWeapons.ReportAttack(voter, reaction, eye != null ? eye.transform.position : from, PlayerAttack.Dart);
                }
            }

            if (voter == null && m_ShotByPlayer)
            {
                // Not a voter: maybe a guard himself (#3561). A voter's dart is no attack of the player.
                var player = m_Shooter as PlayerController;
                PlayerCamera eye = player != null ? player.Camera : null;
                Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
                PlayerWeapons.AttackTarget(other, PlayerAttack.Dart, eye != null ? eye.transform.position : transform.position, point);
            }

            Hit?.Invoke(this, other, voter, reaction);
        }

        private void OnDestroy()
        {
            s_Litter.Remove(this);
        }

        #endregion

        #region Private Methods

        private static PhysicsMaterial Bouncy => s_Bouncy ??= new PhysicsMaterial("Foam Dart")
        {
            bounciness = 0.35f,
            dynamicFriction = 0.6f,
            staticFriction = 0.7f,
            bounceCombine = PhysicsMaterialCombine.Maximum,
        };

        /// <summary>A short orange streak behind the dart, so its flight can be followed.</summary>
        private void AddTrail()
        {
            ToolModels models = ToolModels.Instance;
            Material material = models != null ? models.WaterMaterial : null;
            if (material == null)
            {
                return;
            }

            m_Trail = gameObject.AddComponent<TrailRenderer>();
            m_Trail.sharedMaterial = material;
            m_Trail.time = TrailSeconds;
            m_Trail.minVertexDistance = 0.03f;
            m_Trail.widthMultiplier = 0.035f;
            m_Trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            m_Trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.6f, 0.2f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.6f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            m_Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Trail.receiveShadows = false;
        }

        #endregion
    }
}
