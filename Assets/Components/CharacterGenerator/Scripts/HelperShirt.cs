using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The shirt of an election helper: a figure of the character generator in a plain
    /// T-shirt or pullover of one colour with a slogan on the chest ("I LIKE HELPING").
    /// Face, hair, build and trousers stay those of the CharacterAppearance's seed.
    ///
    /// Builds the figure on Awake, before the CharacterAppearance next to it would roll
    /// its own. The lettering prefab is modelled around the body (radius 0.5) with its
    /// middle at the height 0 - see Tools/CharacterModels/lettering.py. It hangs on the bone
    /// that carries the shirt at its height (HumanRig.CarryingBone), so it stays on the
    /// shirt when the figure gets an avatar and moves (#3564).
    /// </summary>
    [RequireComponent(typeof(CharacterAppearance))]
    public class HelperShirt : MonoBehaviour
    {
        /// <summary>The shirt is at least this long, so two lines of lettering fit on it.</summary>
        public const float MinLength = 0.34f;

        /// <summary>The middle of the lettering lies this far below the upper edge of the shirt.</summary>
        public const float LetteringDrop = 0.16f;

        [Tooltip("Colour of the shirt. Party red and blue move to the neighbouring hue (#3506). Pick one the lettering shows on: white letters need a strong colour, dark letters a light one.")]
        [SerializeField]
        PaletteColor m_Colour = new() { Hue = 0.47f, Shade = 0.42f };

        [Tooltip("On: a pullover with long sleeves. Off: a T-shirt.")]
        [SerializeField]
        bool m_LongSleeves;

        [Tooltip("The slogan on the chest, bent around the body with its middle at the height 0.")]
        [SerializeField]
        GameObject m_Lettering;

        public CharacterAppearance Appearance { get; private set; }

        void Awake() => Build();

        /// <summary>For code that creates a helper: set everything before Build.</summary>
        public void Initialize(PaletteColor colour, bool longSleeves, GameObject lettering)
        {
            m_Colour = colour;
            m_LongSleeves = longSleeves;
            m_Lettering = lettering;
        }

        /// <summary>For code that creates another helper in the shirt of <paramref name="model"/> (#3652): before Build.</summary>
        public void Initialize(HelperShirt model)
        {
            Initialize(model.m_Colour, model.m_LongSleeves, model.m_Lettering);
        }

        /// <summary>Builds the helper (again): the figure in the shirt, then the lettering on its chest.</summary>
        public void Build()
        {
            Appearance = GetComponent<CharacterAppearance>();
            CharacterPartCatalog catalog = Appearance.Catalog;
            if (catalog == null)
            {
                Debug.LogError($"{nameof(HelperShirt)} on {name}: the {nameof(CharacterAppearance)} has no catalog.", this);
                return;
            }

            CharacterGenome genome = CharacterGenome.Generate(catalog, Appearance.Seed);
            Dress(genome, catalog, m_Colour, m_LongSleeves);
            Appearance.Apply(genome);

            if (m_Lettering == null || !genome.Human.Enabled || Appearance.Bones == null || Appearance.Bones.Count < HumanRig.BoneCount)
                return;

            // On the bone that carries the shirt where the lettering sits (#3564: on the chest it
            // sank into the shirt once the figure was animated). The bones carry no rotation in
            // the T-pose the figure was just built in: bone space = visual space minus its position.
            HumanLook look = genome.Human;
            float height = look.ShirtTop - LetteringDrop;
            int bone = HumanRig.CarryingBone(height);
            GameObject lettering = Instantiate(m_Lettering, Appearance.Bones[bone], false);
            lettering.name = "Shirt Lettering";
            lettering.transform.localPosition = Vector3.up * (height + look.LegLift) - Appearance.TPose[bone];
            foreach (Transform child in lettering.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = gameObject.layer;
            foreach (Renderer renderer in lettering.GetComponentsInChildren<Renderer>(true))
            {
                // Flat on the shirt: no shadow to see.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (catalog.PaletteMaterial != null)
                    renderer.sharedMaterial = catalog.PaletteMaterial;
            }
        }

        /// <summary>
        /// Dresses <paramref name="genome"/> in a plain shirt of <paramref name="colour"/>: no
        /// stripes, no outfit, no costume around the body, and long enough for the lettering.
        /// </summary>
        public static void Dress(CharacterGenome genome, CharacterPartCatalog catalog, PaletteColor colour, bool longSleeves)
        {
            SlotChoice hat = genome[CharacterSlot.Headwear];
            PartSlot headwear = catalog.Headwear;
            if (!hat.IsEmpty && hat.Part < headwear.Parts.Count && headwear.Parts[hat.Part].Costume)
                genome.Slots[(int)CharacterSlot.Headwear] = new SlotChoice { Part = -1, Scale = 1f };

            HumanLook look = HumanLook.Dressed(genome.Human, Outfit.None);
            look.Shirt = ReservedColors.Avoid(colour);
            look.StripeTopWidth = 0f;
            look.StripeBottomWidth = 0f;
            look.ShirtBottom = Mathf.Min(look.ShirtBottom, look.ShirtTop - MinLength);
            look.LongSleeves = longSleeves;
            genome.Human = look;

            // Out of the rolled outfit: the eyes for the hat worn now (#3679).
            CharacterGenome.FitEyesToHeadwear(catalog, genome);
        }
    }
}
