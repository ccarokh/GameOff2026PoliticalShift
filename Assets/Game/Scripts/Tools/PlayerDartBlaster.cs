using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Tools
{
    /**
     * The foam dart blaster (#3550), slot 4 of the tool bar once bought at the upgrade
     * computer (Weapons tab, ShopEffect.DartBlaster). A gun (PlayerGun): the Interact button
     * shoots a real foam dart (FoamDart) out of the muzzle, at the crosshair.
     *
     * A voter the dart hits is nerfed: annoyed, it leaves the queue and walks home - no KO,
     * that is the hammer's (VoterNpc.TakeNerf, NerfRules). Nerfed once, it doesn't react to
     * darts again. A dart that nerfs somebody is reported like a swing: in a guard's view
     * that is an arrest.
     *
     * The magazine holds MagazineDarts; empty, the blaster clicks and the slot bar says to
     * reload: R (gamepad X) takes ReloadSeconds, the blaster dips while the darts go in.
     * Darts lie around for DartLifetime seconds, at most MaxDarts at once.
     */
    public class PlayerDartBlaster : PlayerGun
    {
        public const int MagazineDarts = 6;

        /// <summary>Key of the hint when the magazine is empty (Hud table).</summary>
        public const string EmptyHintKey = "dartblaster_empty";

        /// <summary>Key of the hint while reloading (Hud table).</summary>
        public const string ReloadingHintKey = "dartblaster_reloading";

        [Tooltip("Speed of a dart leaving the muzzle (m/s).")]
        [SerializeField, Min(1f)]
        private float m_DartSpeed = 18f;

        [Tooltip("Seconds a dart stays in the world before it despawns.")]
        [SerializeField, Min(0.1f)]
        private float m_DartLifetime = FoamDart.DefaultLifetime;

        [Tooltip("The most darts in the world at once - a new one beyond that removes the oldest.")]
        [SerializeField, Min(1)]
        private int m_MaxDarts = FoamDart.DefaultMaxLying;

        [Tooltip("Seconds between two shots.")]
        [SerializeField, Min(0f)]
        private float m_Cooldown = 0.35f;

        [Tooltip("Seconds a reload takes.")]
        [SerializeField, Min(0.1f)]
        private float m_ReloadSeconds = 1.6f;

        // Held in the right hand, low and a little away, the barrel at the middle of the view.
        // Public for the tests (PlayerDartBlasterPoseTests).
        public static readonly Vector3 GripPosition = new(0.22f, -0.28f, 0.72f);
        public static readonly Vector3 PutAwayGripPosition = new(0.22f, -1.3f, 0.6f);
        public static readonly Quaternion GripRotation = Quaternion.Euler(-3f, -6f, 0f);

        /// <summary>The muzzle's end in model space (Tools/CharacterModels/dartblaster.py), a little in front of it.</summary>
        public static readonly Vector3 MuzzleTip = new(0f, 0.1f, 0.44f);

        // Slot icon colours, as the model's.
        private static readonly Color BodyColor = new(0.2f, 0.35f, 0.8f);
        private static readonly Color FrontColor = new(0.97f, 0.55f, 0.16f);
        private static readonly Color GripColor = new(0.85f, 0.85f, 0.85f);

        public override string ToolName => "DartBlaster";

        public override int Capacity => MagazineDarts;

        public override float Cooldown => m_Cooldown;

        public float DartSpeed => m_DartSpeed;

        public float DartLifetime
        {
            get => m_DartLifetime;
            set => m_DartLifetime = Mathf.Max(0.1f, value);
        }

        public int MaxDarts
        {
            get => m_MaxDarts;
            set
            {
                m_MaxDarts = Mathf.Max(1, value);
                FoamDart.MaxLying = m_MaxDarts;
            }
        }

        protected override GameObject ModelPrefab
        {
            get
            {
                ToolModels models = ToolModels.Instance;
                return models != null ? models.DartBlaster : null;
            }
        }

        protected override Vector3 HoldPosition => GripPosition;

        protected override Vector3 PutAwayPosition => PutAwayGripPosition;

        protected override Quaternion HoldRotation => GripRotation;

        protected override Vector3 MuzzleOffset => MuzzleTip;

        /// <summary>The middle of the pistol grip in model space (dartblaster.py), where the hand holds it (#3579).</summary>
        public override Vector3 HandGrip => GripHold;

        public static readonly Vector3 GripHold = new(0f, -0.05f, -0.12f);

        protected override float ReloadSeconds => m_ReloadSeconds;

        #region Public Methods

        /// <summary>Slot bar icon: a little blaster, blue body, orange front and drum, light grip.</summary>
        public override void BuildIcon(RectTransform box)
        {
            var icon = new GameObject("Dart Blaster Icon", typeof(RectTransform)).GetComponent<RectTransform>();
            icon.SetParent(box, false);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = Vector2.zero;

            AddIconPart(icon, "Body", new Vector2(-6f, 5f), new Vector2(24f, 12f), BodyColor, 0f);
            AddIconPart(icon, "Front", new Vector2(14f, 4f), new Vector2(16f, 11f), FrontColor, 0f);
            AddIconPart(icon, "Drum", new Vector2(2f, -5f), new Vector2(12f, 12f), FrontColor, 0f);
            AddIconPart(icon, "Grip", new Vector2(-12f, -8f), new Vector2(8f, 15f), GripColor, -16f);
        }

        #endregion

        #region Protected Methods

        protected override void Start()
        {
            base.Start();
            FoamDart.MaxLying = m_MaxDarts;
        }

        protected override void Fire(Transform view)
        {
            Transform muzzle = Muzzle != null ? Muzzle : view;
            Vector3 start = muzzle.position;
            Vector3 direction = muzzle.forward;

            // Right at a wall the muzzle may stick into it: then the dart starts at the eye.
            if (Physics.Linecast(view.position, start, out RaycastHit blocked, ~0, QueryTriggerInteraction.Ignore)
                && !blocked.collider.transform.IsChildOf(transform))
            {
                start = view.position;
                direction = view.forward;
            }

            // The plop of the dart leaving the barrel (#3590).
            PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.BlasterShot, start);

            ToolModels models = ToolModels.Instance;
            FoamDart.Launch(models != null ? models.FoamDart : null, start, direction * m_DartSpeed, Player, m_DartLifetime);
        }

        #endregion

        #region Private Methods

        private static void AddIconPart(RectTransform parent, string partName, Vector2 position, Vector2 size, Color color, float angle)
        {
            var part = new GameObject(partName, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            part.SetParent(parent, false);
            part.anchoredPosition = position;
            part.sizeDelta = size;
            part.localRotation = Quaternion.Euler(0f, 0f, angle);
            var image = part.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        #endregion
    }
}
