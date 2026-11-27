using System.Collections;
using Interaction;
using Player;
using PoliticalShift.Hud;
using UnityEngine;

namespace PoliticalShift.Cola
{
    /// <summary>Where the vending machine's can is (#3571).</summary>
    public enum ColaPhase
    {
        /// <summary>Nothing on its way: the buttons sell.</summary>
        Ready,

        /// <summary>Paid: the can drops into the tray.</summary>
        Dropping,

        /// <summary>The can lies in the tray behind the flap until the player takes it out.</summary>
        InTray,

        /// <summary>Taken out: the player drinks it.</summary>
        Drinking,
    }

    /**
     * The order of a purchase at the vending machine (#3571), as pure rules: press a button,
     * the money goes, the can drops into the tray and stays there; only taking it out (E at
     * the flap) lets the player drink it - then its effect starts. While a can lies in the
     * tray both buttons are locked ("take the can out first"); while one drops or is drunk
     * they simply wait. A can left in the tray until the level ends is lost, money and all.
     * Tested in ColaRulesTests.
     */
    public class ColaDispenser
    {
        public ColaPhase Phase { get; private set; } = ColaPhase.Ready;

        /// <summary>The colour of the can on its way, in the tray or being drunk.</summary>
        public ColaFlavor Flavor { get; private set; }

        /// <summary>Whether a button may be pressed: nothing on its way and enough money.</summary>
        public bool CanPress(int balance, int price) => Phase == ColaPhase.Ready && ColaRules.CanBuy(balance, price);

        /// <summary>Whether the can can be taken out of the tray right now.</summary>
        public bool CanTake => Phase == ColaPhase.InTray;

        /// <summary>
        /// Why a button can't be pressed, for its hint: a can in the tray, else too little money;
        /// None while one drops or is drunk (the buttons only wait a moment then) or if it can.
        /// </summary>
        public ColaLock LockOf(int balance, int price)
        {
            if (Phase == ColaPhase.InTray)
            {
                return ColaLock.CanInTray;
            }

            return Phase == ColaPhase.Ready && !ColaRules.CanBuy(balance, price) ? ColaLock.TooPoor : ColaLock.None;
        }

        /// <summary>A button was pressed and paid for: the can of <paramref name="flavor"/> drops. False if it may not.</summary>
        public bool Press(ColaFlavor flavor)
        {
            if (Phase != ColaPhase.Ready)
            {
                return false;
            }

            Flavor = flavor;
            Phase = ColaPhase.Dropping;
            return true;
        }

        /// <summary>The can has landed in the tray. False if none was dropping.</summary>
        public bool Landed()
        {
            if (Phase != ColaPhase.Dropping)
            {
                return false;
            }

            Phase = ColaPhase.InTray;
            return true;
        }

        /// <summary>The player takes the can out: he drinks it now. False if there is none.</summary>
        public bool Take()
        {
            if (Phase != ColaPhase.InTray)
            {
                return false;
            }

            Phase = ColaPhase.Drinking;
            return true;
        }

        /// <summary>Drunk: the machine sells again. False if nobody was drinking.</summary>
        public bool Drunk()
        {
            if (Phase != ColaPhase.Drinking)
            {
                return false;
            }

            Phase = ColaPhase.Ready;
            return true;
        }
    }

    /// <summary>Why the buttons are locked (#3571).</summary>
    public enum ColaLock
    {
        None,

        /// <summary>Too little money for a can.</summary>
        TooPoor,

        /// <summary>A can still lies in the tray.</summary>
        CanInTray,
    }

    /**
     * The vending machine in the corridor (#3571): "THIRSTY FOR CHANGE?", Red Cola and Blue
     * Cola at 2 either way. Its red and its blue key on the keypad are the two buttons
     * (ColaButton, made here on Awake round the keys): looking at one says "Red Cola – 2",
     * with too little money it says so and stays locked. A press pays from the wallet and a
     * can of that colour drops into the tray behind the flap, where it stays (ColaDispenser).
     * The flap is the tray's own hint ("Take the can", ColaTray): E swings it open, the can
     * comes out into the player's hand and he drinks it - then its effect is rolled
     * (ColaRules, ColaEffects) and named on the HUD. Nobody knows beforehand what a can does,
     * the colour only tips the odds.
     *
     * Each duel (#3512) dresses the machine for its two candidates: the cans of a side take
     * the candidate's colour (DuelCandidate.CanColor) - on the shelves, falling into the tray
     * and in the hand - and carry his name ("Black Cola", ColaHud.FlavorKey). The keys stay
     * red and blue: they are the places, like on the ballot. The shelf labels are ColaShelfLabels.
     *
     * Sits on the machine in the corridor prefab; the values are in ColaSettings.
     */
    public class ColaMachine : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Tooltip("Price, durations, strengths, weights. Empty = the built-in defaults.")]
        [SerializeField]
        private ColaSettings m_Settings;

        [Tooltip("The red key on the keypad: the Red Cola button.")]
        [SerializeField]
        private Renderer m_RedKey;

        [Tooltip("The blue key on the keypad: the Blue Cola button.")]
        [SerializeField]
        private Renderer m_BlueKey;

        [Tooltip("The flap of the tray at the bottom: the can drops in behind it and is taken out there.")]
        [SerializeField]
        private Transform m_Flap;

        [Tooltip("The bodies of the red side's cans on the shelves: they take the colour of the duel's red candidate.")]
        [SerializeField]
        private Renderer[] m_RedCans = new Renderer[0];

        [Tooltip("The bodies of the blue side's cans on the shelves: they take the colour of the duel's blue candidate.")]
        [SerializeField]
        private Renderer[] m_BlueCans = new Renderer[0];

        // The buttons cover a half of the keypad each, from the key's height up and down (m).
        private static readonly Vector3 ButtonSize = new(0.085f, 0.3f, 0.06f);
        private const float ButtonUp = 0.1f;

        // The can falls this long and this far; the flap swings this far open and back this fast.
        private const float DropSeconds = 0.45f;
        private const float DropDistance = 0.18f;
        private const float FlapOpenDegrees = 65f;
        private const float FlapSeconds = 0.45f;

        // The can in the player's hand: low on the right of the view, then up to the mouth.
        private static readonly Vector3 HandCan = new(0.2f, -0.22f, 0.42f);
        private static readonly Vector3 MouthCan = new(0.07f, -0.07f, 0.26f);

        private readonly ColaDispenser m_Dispenser = new();
        private HudTexts m_Texts;
        private GameObject m_Can;

        public ColaSettings Settings => m_Settings != null ? m_Settings : m_Settings = ColaSettings.CreateDefault();

        /// <summary>Where the can is.</summary>
        public ColaDispenser Dispenser => m_Dispenser;

        /// <summary>A can is on its way, lies in the tray or is being drunk: the buttons don't sell.</summary>
        public bool IsDispensing => m_Dispenser.Phase != ColaPhase.Ready;

        /// <summary>The texts of the buttons and the tray (Hud table).</summary>
        public HudTexts Texts => m_Texts ??= new HudTexts();

        public ColaButton RedButton { get; private set; }

        public ColaButton BlueButton { get; private set; }

        /// <summary>The flap's hint: "Take the can".</summary>
        public ColaTray Tray { get; private set; }

        /// <summary>The can in the tray (or falling into it), null if none.</summary>
        public GameObject CanInTray => m_Dispenser.Phase is ColaPhase.Dropping or ColaPhase.InTray ? m_Can : null;

        private void Awake()
        {
            RedButton = MakeButton(ColaFlavor.Red, m_RedKey);
            BlueButton = MakeButton(ColaFlavor.Blue, m_BlueKey);
            Tray = MakeTray();
        }

        private void Start()
        {
            // The duel is drawn before the scene starts (GameManager.SetUpScene).
            Tint(m_RedCans, ColaFlavor.Red);
            Tint(m_BlueCans, ColaFlavor.Blue);
        }

        /// <summary>The bodies of a side's shelf cans.</summary>
        public System.Collections.Generic.IReadOnlyList<Renderer> CansOf(ColaFlavor flavor)
        {
            return flavor == ColaFlavor.Red ? m_RedCans : m_BlueCans;
        }

        /// <summary>The colour a can of <paramref name="flavor"/> takes in the running duel; false without a duel.</summary>
        public static bool TryCanColor(ColaFlavor flavor, out UnityEngine.Color color)
        {
            Duels.DuelCandidate candidate = GameManager.CandidateOf(flavor == ColaFlavor.Red ? Party.Red : Party.Blue);
            color = candidate != null ? candidate.CanColor : UnityEngine.Color.white;
            return candidate != null;
        }

        /// <summary>Gives <paramref name="cans"/> the duel's colour of <paramref name="flavor"/>; nothing without a duel.</summary>
        private static void Tint(System.Collections.Generic.IEnumerable<Renderer> cans, ColaFlavor flavor)
        {
            if (cans == null || !TryCanColor(flavor, out UnityEngine.Color color))
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            foreach (Renderer can in cans)
            {
                if (can == null)
                {
                    continue;
                }

                can.GetPropertyBlock(block);
                block.SetColor(BaseColorId, color);
                block.SetColor(ColorId, color);
                can.SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            m_Texts?.Dispose();
        }

        private static bool ElectionRuns
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && !manager.IsInMainMenu && !manager.IsElectionOver;
            }
        }

        private int Balance => GameManager.Instance != null ? GameManager.Instance.Wallet.Balance : 0;

        /// <summary>Whether a can can be bought right now: the election runs, enough money, nothing on its way or in the tray.</summary>
        public bool CanBuy => ElectionRuns && m_Dispenser.CanPress(Balance, Settings.CanPrice);

        /// <summary>Why the buttons are locked right now (None: they sell, or only wait a moment).</summary>
        public ColaLock Lock => GameManager.Instance != null ? m_Dispenser.LockOf(Balance, Settings.CanPrice) : ColaLock.None;

        /// <summary>Whether the can can be taken out of the tray right now.</summary>
        public bool CanTake => ElectionRuns && m_Dispenser.CanTake;

        /// <summary>Buys a can of <paramref name="flavor"/>: pays, and it drops into the tray. False if it can't.</summary>
        public bool Buy(ColaFlavor flavor)
        {
            GameManager manager = GameManager.Instance;
            if (!CanBuy || !manager.Wallet.TrySpend(Settings.CanPrice))
            {
                return false;
            }

            // Spent like the shop's money: the end screen's account has to match the wallet (#3622).
            manager.Stats?.RecordMachinePurchase(Settings.CanPrice);
            m_Dispenser.Press(flavor);
            Renderer key = flavor == ColaFlavor.Red ? m_RedKey : m_BlueKey;
            Sounds.Sfx.Play(Sounds.SfxSound.CoinIn, key != null ? key.bounds.center : transform.position);
            StartCoroutine(Drop(flavor));
            return true;
        }

        /// <summary>Takes the can out of the tray: the flap swings open, the player drinks it, its effect starts. False if there is none.</summary>
        public bool TakeCan()
        {
            if (!CanTake || !m_Dispenser.Take())
            {
                return false;
            }

            StartCoroutine(Drink(m_Dispenser.Flavor));
            return true;
        }

        /// <summary>The can drops into the tray behind the flap and stays there.</summary>
        private IEnumerator Drop(ColaFlavor flavor)
        {
            m_Can = MakeCan(flavor);
            if (m_Can != null)
            {
                Vector3 top = m_Can.transform.position;
                Vector3 bottom = top + Vector3.down * DropDistance;
                for (float t = 0f; t < DropSeconds; t += Time.deltaTime)
                {
                    float k = t / DropSeconds;
                    m_Can.transform.position = Vector3.Lerp(top, bottom, k * k);
                    yield return null;
                }

                m_Can.transform.position = bottom;
            }
            else
            {
                yield return new WaitForSeconds(DropSeconds);
            }

            // It lands in the tray behind the flap (#3593).
            Sounds.Sfx.Play(Sounds.SfxSound.CanDrop, m_Flap != null ? m_Flap.position : transform.position);
            m_Dispenser.Landed();
        }

        /// <summary>Out of the tray into the hand, up to the mouth - drunk, and the effect starts.</summary>
        private IEnumerator Drink(ColaFlavor flavor)
        {
            if (m_Can != null)
            {
                Destroy(m_Can);
                m_Can = null;
            }

            StartCoroutine(SwingFlap());
            GameObject hand = MakeHandCan(flavor);

            // Opened in the player's hand: "pssht" (#3593).
            Sounds.Sfx.Play(Sounds.SfxSound.CanOpen, hand != null ? hand.transform.position : transform.position);
            float seconds = Mathf.Max(0.05f, Settings.DrinkDelay);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (hand != null)
                {
                    PoseHandCan(hand.transform, t / seconds);
                }

                yield return null;
            }

            if (hand != null)
            {
                Destroy(hand);
            }

            m_Dispenser.Drunk();
            ColaEffects.GetOrCreate().Drink(flavor, Settings, Random.value);
        }

        /// <summary>The flap swings open on its top edge and falls shut again.</summary>
        private IEnumerator SwingFlap()
        {
            if (m_Flap == null)
            {
                yield break;
            }

            Vector3 position = m_Flap.position;
            Quaternion rotation = m_Flap.rotation;
            Vector3 hinge = position + m_Flap.up * (m_Flap.lossyScale.y * 0.5f);
            Vector3 axis = m_Flap.right;
            for (float t = 0f; t < FlapSeconds; t += Time.deltaTime)
            {
                // Open fast, close a little slower.
                float k = t / FlapSeconds;
                float open = k < 0.3f ? Mathf.SmoothStep(0f, 1f, k / 0.3f) : Mathf.SmoothStep(1f, 0f, (k - 0.3f) / 0.7f);
                m_Flap.SetPositionAndRotation(position, rotation);
                m_Flap.RotateAround(hinge, axis, -FlapOpenDegrees * open);
                yield return null;
            }

            m_Flap.SetPositionAndRotation(position, rotation);
        }

        /// <summary>A can of <paramref name="flavor"/> in the colour of its key, just above the tray.</summary>
        private GameObject MakeCan(ColaFlavor flavor)
        {
            if (m_Flap == null)
            {
                return null;
            }

            GameObject can = MakeCanMesh(flavor);
            can.transform.SetParent(transform, true);
            can.transform.position = m_Flap.position + Vector3.up * 0.14f - m_Flap.forward * 0.05f;
            can.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * m_Flap.rotation;
            return can;
        }

        /// <summary>The can in the player's hand, on his camera; null without a player.</summary>
        private GameObject MakeHandCan(ColaFlavor flavor)
        {
            GameManager manager = GameManager.Instance;
            Transform camera = manager != null && manager.Player != null && manager.Player.Camera != null ? manager.Player.Camera.transform : null;
            if (camera == null)
            {
                return null;
            }

            GameObject can = MakeCanMesh(flavor);
            can.name += " (in hand)";
            can.transform.SetParent(camera, false);
            can.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PoseHandCan(can.transform, 0f);
            return can;
        }

        /// <summary>The can in the hand <paramref name="progress"/> (0..1) into drinking: up to the mouth, tipped.</summary>
        private static void PoseHandCan(Transform can, float progress)
        {
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.4f));
            float tip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - 0.3f) / 0.5f));
            can.localPosition = Vector3.Lerp(HandCan, MouthCan, up);
            can.localRotation = Quaternion.Euler(-10f - 70f * tip, 0f, 12f * (1f - up));
        }

        private GameObject MakeCanMesh(ColaFlavor flavor)
        {
            var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            can.name = flavor == ColaFlavor.Red ? "Red Cola" : "Blue Cola";
            Destroy(can.GetComponent<Collider>());
            can.transform.localScale = new Vector3(0.066f, 0.06f, 0.066f);

            // The material of the shelf cans of that side, in the duel's colour (#3512) - else the key's.
            Renderer renderer = can.GetComponent<Renderer>();
            Renderer[] shelf = flavor == ColaFlavor.Red ? m_RedCans : m_BlueCans;
            Renderer source = shelf != null && shelf.Length > 0 && shelf[0] != null ? shelf[0]
                : flavor == ColaFlavor.Red ? m_RedKey : m_BlueKey;
            if (source != null)
            {
                renderer.sharedMaterial = source.sharedMaterial;
            }

            Tint(new[] { renderer }, flavor);
            return can;
        }

        /// <summary>The button round <paramref name="key"/>: a trigger over its half of the keypad.</summary>
        private ColaButton MakeButton(ColaFlavor flavor, Renderer key)
        {
            if (key == null)
            {
                return null;
            }

            var go = new GameObject(flavor == ColaFlavor.Red ? "Button Red Cola" : "Button Blue Cola");
            go.transform.SetParent(key.transform.parent, false);
            go.transform.SetPositionAndRotation(key.transform.position + key.transform.parent.up * ButtonUp, key.transform.rotation);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = ButtonSize;
            var button = go.AddComponent<ColaButton>();
            button.Bind(this, flavor);
            return button;
        }

        /// <summary>The tray's hint: a trigger over the flap (not a child of it - the flap is scaled and swings).</summary>
        private ColaTray MakeTray()
        {
            if (m_Flap == null)
            {
                return null;
            }

            var go = new GameObject("Tray Take Can");
            go.transform.SetParent(m_Flap.parent, false);
            go.transform.SetPositionAndRotation(m_Flap.position, m_Flap.rotation);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            Vector3 size = m_Flap.lossyScale;
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 0.08f);
            var tray = go.AddComponent<ColaTray>();
            tray.Bind(this);
            return tray;
        }
    }

    /**
     * One of the two buttons of the vending machine (#3571): Red or Blue, a press buys a can.
     * Its hint is "Red Cola – 2" (the price from the settings); with too little money, or while
     * a can still lies in the tray, it names that instead and can't be pressed.
     */
    public class ColaButton : Interactable
    {
        private ColaMachine m_Machine;
        private ColaFlavor m_Flavor;

        public ColaFlavor Flavor => m_Flavor;

        public void Bind(ColaMachine machine, ColaFlavor flavor)
        {
            m_Machine = machine;
            m_Flavor = flavor;
        }

        public override string Prompt
        {
            get
            {
                if (m_Machine == null)
                {
                    return string.Empty;
                }

                HudTexts texts = m_Machine.Texts;
                // The price as money in the player's format ("2 €"), not a bare number (#3625).
                return texts.Get(ColaMachineRules.PromptKey, texts.Get(ColaHud.FlavorKey(m_Flavor)), texts.Money(m_Machine.Settings.CanPrice));
            }
        }

        public override string BlockedReason
        {
            get
            {
                string key = m_Machine != null ? ColaMachineRules.LockKey(m_Machine.Lock) : null;
                return key != null ? m_Machine.Texts.Get(key) : string.Empty;
            }
        }

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && m_Machine != null && m_Machine.CanBuy;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            if (m_Machine != null)
            {
                m_Machine.Buy(m_Flavor);
            }
        }
    }

    /// <summary>The flap of the vending machine's tray (#3571): "Take the can" while one lies there; E takes it out.</summary>
    public class ColaTray : Interactable
    {
        private ColaMachine m_Machine;

        public void Bind(ColaMachine machine)
        {
            m_Machine = machine;
        }

        public override string Prompt => m_Machine != null ? m_Machine.Texts.Get(ColaMachineRules.TakeKey) : string.Empty;

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && m_Machine != null && m_Machine.CanTake;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            if (m_Machine != null)
            {
                m_Machine.TakeCan();
            }
        }
    }

    /// <summary>The texts of the vending machine's buttons and tray (#3571).</summary>
    public static class ColaMachineRules
    {
        /// <summary>"{0} – {1}": the colour, the price.</summary>
        public const string PromptKey = "cola_buy";

        /// <summary>"Not enough money for a can".</summary>
        public const string TooPoorKey = "cola_too_poor";

        /// <summary>"Take the can out first" - the buttons while a can lies in the tray.</summary>
        public const string TakeFirstKey = "cola_take_first";

        /// <summary>"Take the can" - the tray's hint.</summary>
        public const string TakeKey = "cola_take";

        /// <summary>The hint text key for <paramref name="lockReason"/>; null if the buttons are not locked.</summary>
        public static string LockKey(ColaLock lockReason) => lockReason switch
        {
            ColaLock.TooPoor => TooPoorKey,
            ColaLock.CanInTray => TakeFirstKey,
            _ => null,
        };
    }
}
