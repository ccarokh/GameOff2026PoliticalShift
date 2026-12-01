using System.Collections.Generic;
using Interaction;
using Player;
using PoliticalShift.Hud;
using UnityEngine;

namespace PoliticalShift.GuardRoom
{
    /**
     * The carton of eggs on the pallet by the roller door in the management office (#3660). Eggs
     * bought at the upgrade computer are delivered here: the carton stands on the pallet as long as
     * there are any (the eggs owned, UpgradeEffects.Eggs) and shows them in its cups, a dozen at
     * most. E takes one into the pocket (GameManager.Egg) - one at a time: with an egg in the pocket
     * it says so and keeps the rest. The microwave in the guard room takes it from the pocket.
     *
     * A purchase while the level runs is announced once as a LIVE line (Delivered). The carton is
     * made here; the prefab only gives the spot on the pallet (this transform, on its top).
     */
    public class EggCarton : Interactable
    {
        private const float CupSpacingX = 0.052f;
        private const float CupSpacingZ = 0.056f;
        private const float TrayHeight = 0.045f;
        private const float LidOpenDegrees = 110f;

        /// <summary>A real carton is lost on the big pallet: it is shown somewhat larger, to be seen from the room.</summary>
        private const float ModelScale = 1.4f;

        private static readonly Color Cardboard = new(0.74f, 0.7f, 0.62f);
        private static readonly Color Shell = new(0.95f, 0.9f, 0.8f);
        private static readonly Color CupShade = new(0.63f, 0.6f, 0.53f);

        private readonly List<GameObject> m_Eggs = new();
        private HudTexts m_Texts;
        private GameObject m_Model;
        private BoxCollider m_Collider;
        private int m_Shown = -1;
        private int m_LastCarton = -1;

        /// <summary>Eggs have been delivered while the level runs (bought at the upgrade computer).</summary>
        public static event System.Action Delivered;

        /// <summary>Raised when the player takes an egg out of the carton.</summary>
        public static event System.Action Taken;

        private HudTexts Texts => m_Texts ??= new HudTexts();

        private static GameManager Manager => GameManager.Instance;

        /// <summary>Eggs in the carton: the eggs owned.</summary>
        public static int Count
        {
            get
            {
                GameManager manager = Manager;
                return manager != null ? PoliticalShift.Shop.UpgradeEffects.Eggs(manager.Shop) : 0;
            }
        }

        private static bool InPocket
        {
            get
            {
                GameManager manager = Manager;
                return manager != null && manager.Egg.HasEgg;
            }
        }

        /// <summary>Whether the carton stands on the pallet right now.</summary>
        public bool IsShown => m_Model != null && m_Model.activeSelf;

        /// <summary>How many eggs lie in its cups.</summary>
        public int EggsShown => m_Shown < 0 ? 0 : m_Shown;

        public override string Prompt => Texts.Get(EggTexts.TakeKey, Count);

        public override string BlockedReason => EggRules.CanTake(Count, InPocket) == EggTake.PocketFull && Count > 0
            ? Texts.Get(EggTexts.PocketFullKey)
            : string.Empty;

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && EggRules.CanTake(Count, InPocket) == EggTake.Ok;
        }

        private void Awake()
        {
            Build();
            Refresh(Count);
        }

        private void OnDestroy()
        {
            m_Texts?.Dispose();
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            GameManager manager = Manager;
            if (manager == null || !manager.Egg.TryTake(manager.Shop))
            {
                return;
            }

            Sounds.Sfx.Play(Sounds.SfxSound.PaperTake, transform.position);
            m_LastCarton = Count;
            Refresh(m_LastCarton);
            Taken?.Invoke();
        }

        private void Update()
        {
            int carton = Count;
            if (m_LastCarton >= 0 && carton > m_LastCarton && Manager != null && !Manager.IsInMainMenu)
            {
                Delivered?.Invoke();
            }

            m_LastCarton = carton;
            Refresh(carton);
        }

        /// <summary>Shows the carton while there are eggs, with as many in its cups as fit.</summary>
        private void Refresh(int carton)
        {
            bool shown = EggRules.CartonShown(carton);
            if (m_Model != null && m_Model.activeSelf != shown)
            {
                m_Model.SetActive(shown);
            }

            if (m_Collider != null)
            {
                m_Collider.enabled = shown;
            }

            int eggs = EggRules.EggsShown(carton);
            if (eggs == m_Shown)
            {
                return;
            }

            m_Shown = eggs;
            for (int i = 0; i < m_Eggs.Count; i++)
            {
                m_Eggs[i].SetActive(i < eggs);
            }
        }

        #region Looks

        /// <summary>The trigger the player aims at, the tray with its cups, the open lid and a dozen eggs.</summary>
        private void Build()
        {
            float length = CupSpacingX * 6f + 0.02f;
            float depth = CupSpacingZ * 2f + 0.016f;

            m_Collider = gameObject.AddComponent<BoxCollider>();
            m_Collider.isTrigger = true;
            m_Collider.center = new Vector3(0f, 0.09f, 0f) * ModelScale;
            m_Collider.size = new Vector3(length + 0.12f, 0.18f, depth + 0.16f) * ModelScale;

            m_Model = new GameObject("Carton");
            m_Model.transform.SetParent(transform, false);
            m_Model.transform.localScale = Vector3.one * ModelScale;

            Part(PrimitiveType.Cube, "Tray", m_Model.transform, new Vector3(0f, TrayHeight * 0.5f, 0f), new Vector3(length, TrayHeight, depth), Cardboard);

            // The lid stands open behind the eggs, on its hinge at the back edge.
            var hinge = new GameObject("Lid Hinge").transform;
            hinge.SetParent(m_Model.transform, false);
            hinge.localPosition = new Vector3(0f, TrayHeight, depth * 0.5f);
            hinge.localRotation = Quaternion.Euler(LidOpenDegrees, 0f, 0f);
            Part(PrimitiveType.Cube, "Lid", hinge, new Vector3(0f, 0.006f, -depth * 0.5f), new Vector3(length, 0.012f, depth), Cardboard);

            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 6; column++)
                {
                    Vector3 cup = new((column - 2.5f) * CupSpacingX, TrayHeight, (row - 0.5f) * CupSpacingZ);
                    Part(PrimitiveType.Cylinder, "Cup", m_Model.transform, cup + Vector3.up * 0.002f, new Vector3(0.046f, 0.002f, 0.046f), CupShade);
                    m_Eggs.Add(Part(PrimitiveType.Sphere, "Egg", m_Model.transform, cup + Vector3.up * 0.022f, new Vector3(0.042f, 0.054f, 0.042f), Shell));
                }
            }
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 size, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            Collider collider = part.GetComponent<Collider>();
            if (Application.isPlaying)
            {
                Destroy(collider);
            }
            else
            {
                DestroyImmediate(collider);
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            // URP's Lit (#3660): the primitive's own Standard material draws nothing in the player.
            LitPaint.Paint(part.GetComponent<Renderer>(), color);
            return part;
        }

        #endregion
    }

    /// <summary>The texts of the egg carton (#3660), Hud table.</summary>
    public static class EggTexts
    {
        /// <summary>"Take an egg ({0} in the carton)".</summary>
        public const string TakeKey = "egg_take";

        /// <summary>"You already have an egg – one at a time".</summary>
        public const string PocketFullKey = "egg_pocket_full";

        /// <summary>"Egg 1/1" in the pocket chip of the HUD.</summary>
        public const string PocketChipKey = "paper_egg";

        /// <summary>The LIVE line when eggs are delivered.</summary>
        public const string DeliveredKey = "msg_eggs_delivered";
    }
}
