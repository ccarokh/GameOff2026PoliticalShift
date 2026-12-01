using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * The models of the hand-held tools (#3547). PlayerBat and VoterBat are added at
     * runtime (PlayerTools, VoterNpc), so they have no inspector to drag a model into:
     * they load this asset from Resources/ToolModels instead.
     *
     * The hammer is held at its grip end, the handle along +Y, the head striking along +Z;
     * the water pistol and the dart blaster at the top of their grip, the barrel along +Z;
     * a foam dart at its tail, along +Z; a fist at its wrist, punching along +Z. Also here:
     * the material of the water effects (WaterEffects, also the darts' trail), so it is part
     * of every build, the settings of the fists (#3552) and the damage of every weapon (#3678).
     *
     * The models in the player's hands go on the first-person layer (FirstPersonLayer, #3552),
     * which the dressing mirror doesn't show.
     */
    [CreateAssetMenu(fileName = ResourceName, menuName = "Political Shift/Tool Models")]
    public class ToolModels : ScriptableObject
    {
        /// <summary>Resources.Load name of the asset.</summary>
        public const string ResourceName = "ToolModels";

        [Tooltip("The squeaky hammer the player and fighting voters swing (replaces the baseball bat).")]
        [SerializeField]
        private GameObject m_SqueakyHammer;

        [Tooltip("The water pistol (#3548). Held at the grip, the barrel along +Z.")]
        [SerializeField]
        private GameObject m_WaterGun;

        [Tooltip("The foam dart blaster (#3550). Held at the grip, the barrel along +Z.")]
        [SerializeField]
        private GameObject m_DartBlaster;

        [Tooltip("A foam dart (#3550): the blaster's projectile, its tail at the origin, along +Z.")]
        [SerializeField]
        private GameObject m_FoamDart;

        [Tooltip("The player's guard with the fists up (#3552): a looping boxing stance. Empty = the first frame of the jab, held.")]
        [SerializeField]
        private AnimationClip m_FistGuard;

        [Tooltip("The jab with the left fist (#3552, UAL Punch_Jab).")]
        [SerializeField]
        private AnimationClip m_FistJab;

        [Tooltip("The cross with the right fist (#3552, UAL Punch_Cross).")]
        [SerializeField]
        private AnimationClip m_FistCross;

        [Tooltip("The player's invisible body crouched (#3570, UAL Crouch_Idle_Loop): its legs play it while the player crouches.")]
        [SerializeField]
        private AnimationClip m_Crouch;

        [Tooltip("The catalog of the player's invisible body for the fists (#3552): its looks are the voters'.")]
        [SerializeField]
        private PoliticalShift.Characters.CharacterPartCatalog m_PlayerCatalog;

        [Tooltip("What the fists do (#3552) - not decided yet, so all of it is here.")]
        [SerializeField]
        private PoliticalShift.Voters.FistSettings m_Fists = new();

        [Tooltip("What one hit of each weapon does to a voter (#3678), in points of its health (60 small to 140 big).")]
        [SerializeField]
        private WeaponDamage m_Damage = new();

        [Tooltip("The squeaks of the squeaky hammer (#3569, the team's own recording): one of them at random on every hit.")]
        [SerializeField]
        private AudioClip[] m_HammerSqueaks = new AudioClip[0];

        [Tooltip("Material of the water droplets: the pistol's stream, splashes, a wet voter's drips.")]
        [SerializeField]
        private Material m_WaterMaterial;

        private static ToolModels s_Instance;

        public GameObject SqueakyHammer => m_SqueakyHammer;

        public GameObject WaterGun => m_WaterGun;

        public Material WaterMaterial => m_WaterMaterial;

        /// <summary>The squeaks of the squeaky hammer (#3569); empty = silent.</summary>
        public AudioClip[] HammerSqueaks => m_HammerSqueaks;

        public GameObject DartBlaster => m_DartBlaster;

        public AnimationClip FistGuard => m_FistGuard;

        public AnimationClip FistJab => m_FistJab;

        public AnimationClip FistCross => m_FistCross;

        /// <summary>The body crouched (#3570); null = it stays standing.</summary>
        public AnimationClip Crouch => m_Crouch;

        public PoliticalShift.Characters.CharacterPartCatalog PlayerCatalog => m_PlayerCatalog;

        public PoliticalShift.Voters.FistSettings Fists => m_Fists;

        /// <summary>The damage of one hit of every weapon (#3678).</summary>
        public WeaponDamage Damage => m_Damage;

        public GameObject FoamDart => m_FoamDart;

        /// <summary>
        /// Layer of what only the player's own camera shows (#3552): the first-person models of
        /// the weapons, the fists and arms. The dressing mirror's camera leaves it out - the
        /// figure in the mirror holds its own weapon instead.
        /// </summary>
        public const string FirstPersonLayerName = "FirstPerson";

        /// <summary>The first-person layer, <paramref name="fallback"/> if the project has none.</summary>
        public static int FirstPersonLayer(int fallback = 0)
        {
            int layer = LayerMask.NameToLayer(FirstPersonLayerName);
            return layer >= 0 ? layer : fallback;
        }

        /// <summary>
        /// What a weapon's stream, a fist or a cast treats as solid (#3552): everything but the
        /// layers no one can touch - Ignore Raycast (darts, the player's interaction helpers),
        /// UI, the mirror figure (MirrorOnly) and the first-person models.
        /// </summary>
        public static int SolidMask => SolidMaskOf(LayerMask.NameToLayer("Ignore Raycast"), LayerMask.NameToLayer("UI"),
            LayerMask.NameToLayer("MirrorOnly"), LayerMask.NameToLayer(FirstPersonLayerName));

        /// <summary>All layers but the given ones (a negative one - a missing layer - is skipped).</summary>
        public static int SolidMaskOf(params int[] notSolid)
        {
            int mask = ~0;
            foreach (int layer in notSolid)
            {
                if (layer >= 0)
                {
                    mask &= ~(1 << layer);
                }
            }

            return mask;
        }

        /// <summary>Puts <paramref name="root"/> and everything below it on <paramref name="layer"/>.</summary>
        public static void SetLayer(GameObject root, int layer)
        {
            if (root == null || layer < 0)
            {
                return;
            }

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = layer;
            }
        }

        /// <summary>The asset in Resources; null (with a warning) if it is missing.</summary>
        public static ToolModels Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    s_Instance = Resources.Load<ToolModels>(ResourceName);
                    if (s_Instance == null)
                    {
                        Debug.LogWarning($"{nameof(ToolModels)}: Resources/{ResourceName} is missing - tools have no model.");
                    }
                }

                return s_Instance;
            }
        }

        /// <summary>
        /// A copy of <paramref name="prefab"/> under <paramref name="parent"/> for a hand:
        /// no colliders (it must not block rays or be hit itself) and, if
        /// <paramref name="castShadows"/> is false, no shadows. With a
        /// <paramref name="materials"/> list its renderers get their own materials, added to
        /// that list so the owner can tint and destroy them; without one they share the
        /// prefab's. Null if there is no prefab.
        /// </summary>
        public static GameObject CreateHeld(GameObject prefab, Transform parent, bool castShadows, System.Collections.Generic.List<Material> materials)
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject model = Instantiate(prefab, parent, false);
            model.name = prefab.name;
            foreach (Collider modelCollider in model.GetComponentsInChildren<Collider>(true))
            {
                modelCollider.enabled = false;
                Destroy(modelCollider);
            }

            foreach (Renderer modelRenderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!castShadows)
                {
                    modelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    modelRenderer.receiveShadows = false;
                }

                if (materials != null)
                {
                    materials.AddRange(modelRenderer.materials);
                }
            }

            return model;
        }
    }
}
