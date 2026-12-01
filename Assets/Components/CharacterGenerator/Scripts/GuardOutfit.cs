using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The guard: a figure of the character generator with a fixed look instead of a rolled
    /// one. Face, hair and build come from the seed like every voter's; the clothes are a
    /// uniform in black and dark gray - never a party colour (#3506) - and on top of it he
    /// wears a peaked cap, a badge, a radio and a belt with a flashlight.
    ///
    /// Builds the figure on Awake, before the CharacterAppearance next to it would roll one
    /// of its own. The gear prefabs: the cap is modelled in kit space (feet at 0, head top
    /// at 2), badge, radio and belt around their own origin - they are put on the body here.
    /// </summary>
    [RequireComponent(typeof(CharacterAppearance))]
    public class GuardOutfit : MonoBehaviour
    {
        const float BodyRadius = 0.5f;

        /// <summary>Height of the belt band below the shirt.</summary>
        public const float BeltWidth = 0.08f;

        [SerializeField]
        CharacterPartCatalog m_Catalog;

        [Tooltip("Face, hair and build of the guard. The same seed always gives the same man.")]
        [SerializeField]
        int m_Seed = 7;

        [Tooltip("Builds the humanoid avatar as well, so he idles and walks like the voters. Off for a figure another script animates.")]
        [SerializeField]
        bool m_BuildAvatar = true;

        [Header("Gear")]
        [Tooltip("Peaked cap, modelled in kit space.")]
        [SerializeField]
        GameObject m_Cap;

        [Tooltip("On the left of the chest. Its back at the origin, looking along +Z.")]
        [SerializeField]
        GameObject m_Badge;

        [Tooltip("On the right of the chest. Its back at the origin, looking along +Z.")]
        [SerializeField]
        GameObject m_Radio;

        [Tooltip("A ring around the body, modelled around the height 0.")]
        [SerializeField]
        GameObject m_Belt;

        public CharacterAppearance Appearance { get; private set; }

        void Awake() => Build();

        /// <summary>For code that creates a guard: set everything before Build.</summary>
        public void Initialize(CharacterPartCatalog catalog, int seed, GameObject cap, GameObject badge, GameObject radio, GameObject belt)
        {
            m_Catalog = catalog;
            m_Seed = seed;
            m_Cap = cap;
            m_Badge = badge;
            m_Radio = radio;
            m_Belt = belt;
        }

        /// <summary>
        /// For code that creates another guard in the same uniform and gear as <paramref name="model"/>
        /// (#3652), with the face of <paramref name="seed"/>: before Build.
        /// </summary>
        public void Initialize(GuardOutfit model, int seed)
        {
            CharacterPartCatalog catalog = model.m_Catalog != null ? model.m_Catalog : model.GetComponent<CharacterAppearance>().Catalog;
            Initialize(catalog, seed, model.m_Cap, model.m_Badge, model.m_Radio, model.m_Belt);
        }

        /// <summary>Builds the guard (again): the figure in uniform, then the gear on its bones.</summary>
        public void Build()
        {
            Appearance = GetComponent<CharacterAppearance>();
            CharacterPartCatalog catalog = m_Catalog != null ? m_Catalog : Appearance.Catalog;
            if (catalog == null)
            {
                Debug.LogError($"{nameof(GuardOutfit)} on {name} has no catalog.", this);
                return;
            }

            CharacterGenome genome = CharacterGenome.Generate(catalog, m_Seed);
            Uniform(genome);
            Appearance.Initialize(catalog, m_Seed);
            Appearance.Apply(genome);

            if (!genome.Human.Enabled || Appearance.Bones == null || Appearance.Bones.Count < HumanRig.BoneCount)
            {
                Debug.LogWarning($"{nameof(GuardOutfit)} on {name}: seed {m_Seed} gives no human body - the guard stays without gear.", this);
                return;
            }

            HumanLook look = genome.Human;
            float beltY = look.ShirtBottom - BeltWidth * 0.5f;
            Attach(m_Cap, "Guard Cap", HumanRig.Head, Vector3.zero, Quaternion.identity, catalog);
            Attach(m_Belt, "Guard Belt", HumanRig.Hips, new Vector3(0f, beltY, 0f), Quaternion.identity, catalog);
            AttachOnBody(m_Badge, "Guard Badge", -0.2f, look.ShirtTop - 0.17f, catalog);
            AttachOnBody(m_Radio, "Guard Radio", 0.23f, look.ShirtTop - 0.19f, catalog);

            if (m_BuildAvatar)
                Appearance.BuildAvatar();
        }

        /// <summary>
        /// Dresses <paramref name="genome"/> as a guard: uniform colours, long sleeves, a belt
        /// band, no hat and no glasses of the kit - the cap lies on flat hair.
        /// </summary>
        public static void Uniform(CharacterGenome genome)
        {
            genome.Slots[(int)CharacterSlot.Headwear] = new SlotChoice { Part = -1, Scale = 1f };
            genome.Slots[(int)CharacterSlot.Eyewear] = new SlotChoice { Part = -1, Scale = 1f };

            HumanLook look = genome.Human;
            look.Shirt = Gray(0.2f);
            look.Pants = Gray(0.09f);
            look.StripeTop = Gray(0.12f);       // collar
            look.StripeTopWidth = 0.04f;
            look.StripeBottom = Gray(0.03f);    // belt
            look.StripeBottomWidth = BeltWidth;
            look.Shoes = Gray(0.04f);
            look.LongSleeves = true;
            look.Capped = true;
            look.Outfit = Outfit.None;
            genome.Human = look;
        }

        static PaletteColor Gray(float shade) => new() { Gray = true, Shade = shade };

        /// <summary>On the front of the body at <paramref name="x"/> and <paramref name="y"/>, looking away from it.</summary>
        void AttachOnBody(GameObject prefab, string partName, float x, float y, CharacterPartCatalog catalog)
        {
            float z = Mathf.Sqrt(Mathf.Max(0f, BodyRadius * BodyRadius - x * x));
            var onBody = new Vector3(x, y, z);
            // On the bone that carries the body at that height, so the part stays on it while he moves (#3564).
            Attach(prefab, partName, HumanRig.CarryingBone(y), onBody, Quaternion.LookRotation(new Vector3(x, 0f, z).normalized, Vector3.up), catalog);
        }

        /// <summary><paramref name="position"/> in capsule space (before the lift onto the legs).</summary>
        void Attach(GameObject prefab, string partName, int bone, Vector3 position, Quaternion rotation, CharacterPartCatalog catalog)
        {
            if (prefab == null)
                return;

            // The bones carry no rotation in the T-pose the figure was just built in: Visual space = bone space minus its position.
            Transform parent = Appearance.Bones[bone];
            GameObject part = Instantiate(prefab, parent, false);
            part.name = partName;
            part.transform.localPosition = position + Vector3.up * Appearance.Genome.Human.LegLift - Appearance.TPose[bone];
            part.transform.localRotation = rotation;

            foreach (Transform child in part.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = gameObject.layer;
            if (catalog.PaletteMaterial == null)
                return;
            foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                var shared = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < shared.Length; i++)
                    shared[i] = catalog.PaletteMaterial;
                renderer.sharedMaterials = shared;
            }
        }
    }
}
