using System.Collections;
using System.Collections.Generic;
using Interaction;
using Player;
using PoliticalShift.Guard;
using PoliticalShift.Hud;
using UnityEngine;

namespace PoliticalShift.GuardRoom
{
    /// <summary>What the microwave in the guard room is doing (#3567).</summary>
    public enum MicrowaveState
    {
        /// <summary>Clean and closed: an egg can go in.</summary>
        Idle,

        /// <summary>An egg cooks: light on, plate turning, the countdown running.</summary>
        Cooking,

        /// <summary>Popped: the door is open, egg everywhere - until the supervisor has cleaned it up.</summary>
        Popped,
    }

    /// <summary>Why no egg can go in right now (#3567).</summary>
    public enum MicrowaveBlock
    {
        None,

        /// <summary>No egg in the pocket (#3660: fetched from the carton in the management office).</summary>
        NoEggs,

        /// <summary>One cooks, or the last one still sticks to the walls: a second one keeps nobody longer.</summary>
        Busy,

        /// <summary>The polling station is closed: at night the supervisor sits right here.</summary>
        NotNow,
    }

    /// <summary>When an egg can go into the microwave, and what its display shows (#3567). Pure C#: tested in DistractionTests.</summary>
    public static class MicrowaveRules
    {
        public static MicrowaveBlock BlockOf(int eggs, MicrowaveState state, bool pollingStationOpen)
        {
            if (eggs <= 0)
            {
                return MicrowaveBlock.NoEggs;
            }

            if (state != MicrowaveState.Idle)
            {
                return MicrowaveBlock.Busy;
            }

            return pollingStationOpen ? MicrowaveBlock.None : MicrowaveBlock.NotNow;
        }

        /// <summary>
        /// What the microwave tells the player who can't put one in (#3660): with eggs in the
        /// carton but none in the pocket, why one couldn't go in anyway comes first (Busy, NotNow);
        /// only a microwave ready for it sends the player for one (NoEggs). None bought at all:
        /// NoEggs, which says nothing.
        /// </summary>
        public static MicrowaveBlock ReasonOf(bool inPocket, int carton, MicrowaveState state, bool pollingStationOpen)
        {
            if (!inPocket && carton <= 0)
            {
                return MicrowaveBlock.NoEggs;
            }

            MicrowaveBlock withAnEgg = BlockOf(1, state, pollingStationOpen);
            return withAnEgg == MicrowaveBlock.None && !inPocket ? MicrowaveBlock.NoEggs : withAnEgg;
        }

        /// <summary>The seconds on the display: rounded up, never below 0.</summary>
        public static int Countdown(float secondsLeft) => Mathf.Max(0, Mathf.CeilToInt(secondsLeft));

        /// <summary>
        /// Whether the mess is cleaned up: when the supervisor is done with it - or, if nobody came
        /// (he was after the player, it is not his day), once its game minutes are over anyway.
        /// </summary>
        public static bool Cleaned(bool supervisorDone, float nowMinute, float poppedMinute, float busyGameMinutes)
        {
            return supervisorDone || nowMinute >= poppedMinute + Mathf.Max(0f, busyGameMinutes);
        }
    }

    /**
     * The microwave in the guard room (#3567): E puts the egg from the player's pocket in and starts
     * it (#3660: bought eggs are delivered in a carton to the management office, taken one at a time,
     * EggCarton, GameManager.Egg). The light goes on, the plate turns, a countdown of a few seconds runs - time
     * to get out - then it pops: the door flies open, egg on the walls. The pop draws the election
     * supervisor (Distractions, GuardDistraction): he walks over and cleans up for his game minutes,
     * seeing nothing of the corridor. The guard on his post stays where he is.
     *
     * The pop is anonymous and makes no noise a guard turns to (#3577 - the egg replaces it).
     * Seen putting it in - in any guard's drawn view with a free line to the head - the player is
     * caught as with any catch; so is one seen in the guard room while the supervisor cleans up.
     * A second egg while the mess is there keeps nobody longer: it doesn't go in. At night (the
     * polling station closed) the supervisor sits right here: no eggs then.
     *
     * Everything that moves - plate, light, display, door, the egg - is made here; the prefab
     * only gives the body, the door window and the display. Sound placeholders come with M5.
     */
    public class Microwave : Interactable
    {
        [Tooltip("Countdown, how long it keeps the supervisor, what being seen costs. Empty = the built-in defaults.")]
        [SerializeField]
        private DistractionSettings m_Settings;

        [Tooltip("The body of the microwave (its size gives the collider and the inside).")]
        [SerializeField]
        private Renderer m_Body;

        [Tooltip("The door window: springs open when the egg pops.")]
        [SerializeField]
        private Transform m_Door;

        [Tooltip("The handle on the door: opens with it.")]
        [SerializeField]
        private Transform m_Handle;

        [Tooltip("The display: shows the countdown.")]
        [SerializeField]
        private Renderer m_Display;

        private const string Source = "microwave";
        private const float DoorOpenDegrees = 105f;
        private const float DoorSeconds = 0.18f;
        private const float PlateDegreesPerSecond = 90f;

        private readonly List<GameObject> m_Mess = new();
        private HudTexts m_Texts;
        private MicrowaveState m_State = MicrowaveState.Idle;
        private float m_SecondsLeft;
        private float m_PoppedMinute;
        private bool m_SupervisorDone;
        private Transform m_Plate;
        private Transform m_CookingEgg;
        private Renderer m_DoorRenderer;
        private Material m_DoorMaterial;
        private Material m_GlowMaterial;
        private float m_PlateTurn;
        private Light m_Light;

        /// <summary>The hum while it runs (#3593), null until it first runs.</summary>
        private AudioSource m_Hum;
        private TextMesh m_DisplayText;
        private Vector3 m_DoorPosition;
        private Quaternion m_DoorRotation;
        private Vector3 m_HandlePosition;
        private Quaternion m_HandleRotation;

        public DistractionSettings Settings => m_Settings != null ? m_Settings : m_Settings = DistractionSettings.CreateDefault();

        public MicrowaveState State => m_State;

        /// <summary>Seconds until the egg pops (while it cooks).</summary>
        public float SecondsLeft => m_SecondsLeft;

        private HudTexts Texts => m_Texts ??= new HudTexts();

        /// <summary>The spot in front of the door where the supervisor stands to clean up (on the floor).</summary>
        public Vector3 CleaningSpot
        {
            get
            {
                Vector3 centre = Centre;
                return new Vector3(centre.x, FloorY(centre), centre.z) + DoorSide * 0.75f;
            }
        }

        private Vector3 Centre => m_Body != null ? m_Body.bounds.center : transform.position;

        /// <summary>Where the door faces (flat): from the body to the door window.</summary>
        private Vector3 DoorSide
        {
            get
            {
                Vector3 d = m_Door != null ? m_Door.position - Centre : -transform.forward;
                d.y = 0f;
                return d.sqrMagnitude > 1e-6f ? d.normalized : -transform.forward;
            }
        }

        /// <summary>Eggs at hand (#3660): the one in the pocket, or none.</summary>
        private static int Eggs
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && manager.Egg.HasEgg ? 1 : 0;
            }
        }

        /// <summary>Eggs still in the carton in the management office (#3660).</summary>
        private static int Carton
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null ? PoliticalShift.Shop.UpgradeEffects.Eggs(manager.Shop) : 0;
            }
        }

        private static bool PollingStationOpen
        {
            get
            {
                GameManager manager = GameManager.Instance;
                return manager != null && !manager.IsInMainMenu && !manager.IsElectionOver && manager.Schedule.Voting.IsOpen;
            }
        }

        public MicrowaveBlock Block => MicrowaveRules.BlockOf(Eggs, m_State, PollingStationOpen);

        public override string Prompt => Texts.Get(MicrowaveTexts.PutKey);

        public override string BlockedReason => MicrowaveRules.ReasonOf(Eggs > 0, Carton, m_State, PollingStationOpen) switch
        {
            MicrowaveBlock.Busy => Texts.Get(MicrowaveTexts.BusyKey),
            MicrowaveBlock.NotNow => Texts.Get(MicrowaveTexts.NotNowKey),
            // No egg in the pocket but some in the carton: fetch one (#3660). None bought: nothing
            // to say - the microwave is only a microwave then.
            MicrowaveBlock.NoEggs when EggRules.AsksForEgg(Eggs > 0, Carton) => Texts.Get(MicrowaveTexts.GetEggKey),
            _ => string.Empty,
        };

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && Block == MicrowaveBlock.None;
        }

        private void Awake()
        {
            if (m_Door != null)
            {
                m_DoorPosition = m_Door.localPosition;
                m_DoorRotation = m_Door.localRotation;
            }

            if (m_Handle != null)
            {
                m_HandlePosition = m_Handle.localPosition;
                m_HandleRotation = m_Handle.localRotation;
            }

            Build();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GuardDistraction.Finished += OnDistractionFinished;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            GuardDistraction.Finished -= OnDistractionFinished;
            Sounds.Sfx.SetLoop(ref m_Hum, Sounds.SfxSound.MicrowaveHum, transform, false);
        }

        private void OnDestroy()
        {
            m_Texts?.Dispose();
            if (m_GlowMaterial != null)
            {
                Destroy(m_GlowMaterial);
            }
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || Block != MicrowaveBlock.None || !manager.Egg.TryUse())
            {
                return;
            }

            CatchIfSeen(manager);
            StartCoroutine(Cook());
        }

        private void Update()
        {
            if (m_State == MicrowaveState.Cooking && m_CookingEgg != null && m_Plate != null)
            {
                // The plate turns: seen through the window, the egg on it goes to and fro.
                m_PlateTurn += PlateDegreesPerSecond * Time.deltaTime;
                Vector3 side = Vector3.Cross(Vector3.up, DoorSide).normalized;
                float halfWidth = m_Plate.lossyScale.x * 0.35f;
                m_CookingEgg.position = m_Plate.position + Vector3.up * 0.025f + side * (Mathf.Sin(m_PlateTurn * Mathf.Deg2Rad) * halfWidth);
            }

            if (m_State == MicrowaveState.Popped)
            {
                GameManager manager = GameManager.Instance;
                float now = manager != null ? manager.Clock.ElapsedMinutes : float.PositiveInfinity;
                if (MicrowaveRules.Cleaned(m_SupervisorDone, now, m_PoppedMinute, Settings.EggBusyGameMinutes))
                {
                    CleanUp();
                }
            }
        }

        /// <summary>The egg cooks: light, plate, countdown - then it pops.</summary>
        private IEnumerator Cook()
        {
            m_State = MicrowaveState.Cooking;
            m_SecondsLeft = Settings.EggCountdownSeconds;

            // It hums while it runs (#3593).
            Sounds.Sfx.SetLoop(ref m_Hum, Sounds.SfxSound.MicrowaveHum, transform, true);
            m_PlateTurn = 0f;
            SetLight(true);
            if (m_Plate != null)
            {
                m_Plate.gameObject.SetActive(true);
                m_CookingEgg = MakeBlob(m_Plate.position + Vector3.up * 0.025f, new Vector3(0.04f, 0.05f, 0.01f), EggWhite, Quaternion.LookRotation(DoorSide)).transform;
                m_Mess.Add(m_CookingEgg.gameObject);
            }
            while (m_SecondsLeft > 0f)
            {
                SetDisplay(MicrowaveRules.Countdown(m_SecondsLeft).ToString());
                m_SecondsLeft -= Time.deltaTime;
                yield return null;
            }

            Pop();
        }

        /// <summary>Pop: the door flies open, egg everywhere, and the supervisor is called.</summary>
        private void Pop()
        {
            // The hum stops, the egg pops (#3593).
            Sounds.Sfx.SetLoop(ref m_Hum, Sounds.SfxSound.MicrowaveHum, transform, false);
            Sounds.Sfx.Play(Sounds.SfxSound.EggPop, Centre);
            SetLight(false);
            SetDisplay("--");
            ClearMess();
            Splatter();
            StartCoroutine(OpenDoor());
            m_State = MicrowaveState.Popped;
            m_SupervisorDone = false;
            GameManager manager = GameManager.Instance;
            m_PoppedMinute = manager != null ? manager.Clock.ElapsedMinutes : 0f;

            // Anonymous, and no noise for the guards' ears (#3577): only the supervisor's errand.
            Distractions.Raise(new Distraction(Source, CleaningSpot, Centre, Settings.EggBusyGameMinutes, DistractedGuards.Supervisor,
                Settings.GuardRoomRadius, Settings.SeenSuspicion));
        }

        private void OnDistractionFinished(Distraction distraction)
        {
            if (distraction.Source == Source && m_State == MicrowaveState.Popped)
            {
                m_SupervisorDone = true;
            }
        }

        /// <summary>Cleaned up: the door shut, the egg gone, ready for the next one.</summary>
        private void CleanUp()
        {
            ClearMess();
            if (m_Door != null)
            {
                m_Door.SetLocalPositionAndRotation(m_DoorPosition, m_DoorRotation);
            }

            if (m_Handle != null)
            {
                m_Handle.SetLocalPositionAndRotation(m_HandlePosition, m_HandleRotation);
            }

            SetDisplay(string.Empty);
            m_State = MicrowaveState.Idle;
        }

        /// <summary>Seen putting the egg in by any guard who watches: caught, as with any catch.</summary>
        private void CatchIfSeen(GameManager manager)
        {
            if (manager.Player == null)
            {
                return;
            }

            Vector3 player = manager.Player.transform.position;
            foreach (GuardSight sight in FindObjectsByType<GuardSight>(FindObjectsSortMode.None))
            {
                if (DistractionRules.CatchesPlayer(sight.Active, sight.Contains(player), sight.HasLineToPlayer(), false))
                {
                    sight.Alarm(GuardHitRules.AlarmSeconds);
                    manager.Suspicion.Add(GuardDistraction.SuspicionFor(Settings.SeenSuspicion, manager));
                    return;
                }
            }
        }

        #region Looks

        private static readonly Color EggWhite = new(0.97f, 0.96f, 0.9f);
        private static readonly Color EggYolk = new(1f, 0.78f, 0.12f);

        /// <summary>The trigger the player aims at, the plate, the light and the display text.</summary>
        private void Build()
        {
            Bounds body = m_Body != null ? m_Body.bounds : new Bounds(transform.position + Vector3.up * 0.14f, new Vector3(0.46f, 0.28f, 0.34f));
            var box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = transform.InverseTransformPoint(body.center);
            box.size = new Vector3(body.size.x / Mathf.Max(1e-4f, transform.lossyScale.x), body.size.y / Mathf.Max(1e-4f, transform.lossyScale.y),
                body.size.z / Mathf.Max(1e-4f, transform.lossyScale.z) + 0.04f);

            // The window: glows warm while it cooks (the light inside); the plate and the egg on it
            // show as a silhouette just in front of the glass - the body has no inside to look into.
            Bounds window = m_Door != null && m_Door.GetComponent<Renderer>() != null ? m_Door.GetComponent<Renderer>().bounds : body;
            m_DoorRenderer = m_Door != null ? m_Door.GetComponent<Renderer>() : null;
            if (m_DoorRenderer != null)
            {
                m_DoorMaterial = m_DoorRenderer.sharedMaterial;
                m_GlowMaterial = new Material(m_DoorMaterial) { name = "Microwave Window (on)" };
                Color glow = new(1f, 0.78f, 0.35f);
                m_GlowMaterial.color = glow;
                if (m_GlowMaterial.HasProperty("_BaseColor"))
                    m_GlowMaterial.SetColor("_BaseColor", glow);
                m_GlowMaterial.EnableKeyword("_EMISSION");
                if (m_GlowMaterial.HasProperty("_EmissionColor"))
                    m_GlowMaterial.SetColor("_EmissionColor", glow * 1.5f);
            }

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(transform, true);
            plate.transform.SetPositionAndRotation(window.center + Vector3.down * (window.extents.y * 0.65f) + DoorSide * (window.extents.z + 0.004f),
                Quaternion.LookRotation(DoorSide));
            plate.transform.localScale = new Vector3(window.size.x * 0.7f / transform.lossyScale.x, 0.012f / transform.lossyScale.y, 0.004f / transform.lossyScale.z);
            // URP's Lit (#3660): the primitive's own Standard material draws nothing in the player.
            LitPaint.Paint(plate.GetComponent<Renderer>(), new Color(0.55f, 0.5f, 0.42f, 1f));
            plate.SetActive(false);
            m_Plate = plate.transform;

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = window.center + DoorSide * 0.08f;
            light.type = LightType.Point;
            light.range = 0.6f;
            light.intensity = 2.5f;
            light.color = new Color(1f, 0.85f, 0.55f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            m_Light = light;

            if (m_Display != null)
            {
                var text = new GameObject("Countdown").AddComponent<TextMesh>();
                text.transform.SetParent(transform, false);
                text.transform.position = m_Display.bounds.center + DoorSide * 0.006f;
                text.transform.rotation = Quaternion.LookRotation(-DoorSide, Vector3.up);
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontSize = 48;
                text.characterSize = 0.0045f;
                text.color = new Color(0.04f, 0.12f, 0.1f);
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
                text.text = string.Empty;
                m_DisplayText = text;
            }
        }

        /// <summary>The light inside: the window glows warm and lights the counter; the plate shows through it.</summary>
        private void SetLight(bool on)
        {
            if (m_Light != null)
            {
                m_Light.enabled = on;
            }

            if (m_DoorRenderer != null && m_GlowMaterial != null)
            {
                m_DoorRenderer.sharedMaterial = on ? m_GlowMaterial : m_DoorMaterial;
            }

            if (m_Plate != null && !on)
            {
                m_Plate.gameObject.SetActive(false);
            }
        }

        private void SetDisplay(string text)
        {
            if (m_DisplayText != null)
            {
                m_DisplayText.text = text;
            }
        }

        /// <summary>The door swings open on its hinge side (away from the panel), fast.</summary>
        private IEnumerator OpenDoor()
        {
            if (m_Door == null)
            {
                yield break;
            }

            Vector3 hinge = HingePoint();
            Vector3 doorPos = m_Door.position;
            Quaternion doorRot = m_Door.rotation;
            Vector3 handlePos = m_Handle != null ? m_Handle.position : Vector3.zero;
            Quaternion handleRot = m_Handle != null ? m_Handle.rotation : Quaternion.identity;
            for (float t = 0f; t <= DoorSeconds; t += Time.deltaTime)
            {
                float angle = DoorOpenDegrees * Mathf.SmoothStep(0f, 1f, t / DoorSeconds);
                Swing(m_Door, doorPos, doorRot, hinge, angle);
                if (m_Handle != null)
                {
                    Swing(m_Handle, handlePos, handleRot, hinge, angle);
                }

                yield return null;
            }

            Swing(m_Door, doorPos, doorRot, hinge, DoorOpenDegrees);
            if (m_Handle != null)
            {
                Swing(m_Handle, handlePos, handleRot, hinge, DoorOpenDegrees);
            }
        }

        private static void Swing(Transform part, Vector3 position, Quaternion rotation, Vector3 hinge, float angle)
        {
            part.SetPositionAndRotation(position, rotation);
            part.RotateAround(hinge, Vector3.up, angle);
        }

        /// <summary>The door's hinge: its edge on the side away from the control panel.</summary>
        private Vector3 HingePoint()
        {
            Bounds door = m_Door.GetComponent<Renderer>() != null ? m_Door.GetComponent<Renderer>().bounds : new Bounds(m_Door.position, Vector3.one * 0.3f);
            Vector3 side = Vector3.Cross(Vector3.up, DoorSide).normalized;
            Vector3 panel = m_Display != null ? m_Display.bounds.center : door.center + side;
            // The side of the door away from the panel.
            if (Vector3.Dot(panel - door.center, side) > 0f)
            {
                side = -side;
            }

            return door.center + side * Mathf.Max(door.extents.x, door.extents.z);
        }

        /// <summary>Egg on the plate, on the walls and on the inside of the door.</summary>
        private void Splatter()
        {
            Bounds body = m_Body != null ? m_Body.bounds : new Bounds(Centre, new Vector3(0.46f, 0.28f, 0.34f));
            var random = new System.Random(3567);
            Vector3 side = Vector3.Cross(Vector3.up, DoorSide).normalized;
            for (int i = 0; i < 9; i++)
            {
                float x = (float)(random.NextDouble() * 2 - 1) * body.extents.x * 0.7f;
                float y = (float)(random.NextDouble() * 2 - 1) * body.extents.y * 0.7f;
                float size = 0.03f + (float)random.NextDouble() * 0.04f;
                if (i % 2 == 0 && m_Door != null)
                {
                    // On the inside of the door: it swings open with it.
                    Vector3 onDoor = m_Door.position + side * x * 0.8f + Vector3.up * y * 0.8f - DoorSide * 0.006f;
                    GameObject blob = MakeBlob(onDoor, new Vector3(size, size, size * 0.3f), i % 3 == 0 ? EggYolk : EggWhite, Quaternion.LookRotation(DoorSide));
                    blob.transform.SetParent(m_Door, true);
                    m_Mess.Add(blob);
                    continue;
                }

                // On the front of the inside, where the door was.
                Vector3 at = body.center + side * x + Vector3.up * y + DoorSide * (body.extents.z + 0.004f);
                m_Mess.Add(MakeBlob(at, new Vector3(size, size, size * 0.3f), i % 3 == 0 ? EggYolk : EggWhite, Quaternion.LookRotation(DoorSide)));
            }

            // A few drops in front on the counter.
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = body.center + DoorSide * (body.extents.z + 0.06f + 0.05f * i) + side * (0.08f * (i - 1.5f)) + Vector3.down * (body.extents.y - 0.005f);
                m_Mess.Add(MakeBlob(at, new Vector3(0.035f, 0.008f, 0.03f), i % 2 == 0 ? EggWhite : EggYolk));
            }
        }

        private GameObject MakeBlob(Vector3 at, Vector3 size, Color color, Quaternion? rotation = null)
        {
            var blob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            blob.name = "Egg";
            Destroy(blob.GetComponent<Collider>());
            blob.transform.SetParent(transform, true);
            blob.transform.SetPositionAndRotation(at, rotation ?? Quaternion.identity);
            blob.transform.localScale = new Vector3(size.x / transform.lossyScale.x, size.y / transform.lossyScale.y, size.z / transform.lossyScale.z);
            var renderer = blob.GetComponent<Renderer>();
            LitPaint.Paint(renderer, color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return blob;
        }

        private void ClearMess()
        {
            foreach (GameObject blob in m_Mess)
            {
                if (blob != null)
                {
                    Destroy(blob);
                }
            }

            m_Mess.Clear();
        }

        /// <summary>The floor under <paramref name="point"/>; the microwave's own height if nothing is there.</summary>
        private float FloorY(Vector3 point)
        {
            return UnityEngine.AI.NavMesh.SamplePosition(point + DoorSide * 0.75f, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas)
                ? hit.position.y
                : 0f;
        }

        #endregion
    }

    /// <summary>The texts of the microwave (#3567), Hud table.</summary>
    public static class MicrowaveTexts
    {
        /// <summary>"Put the egg in the microwave" (#3660: the one from the pocket).</summary>
        public const string PutKey = "microwave_put";

        /// <summary>"Get an egg from the management office" (#3660): none in the pocket, some in the carton.</summary>
        public const string GetEggKey = "microwave_get_egg";

        /// <summary>"Not now - it's not clean yet".</summary>
        public const string BusyKey = "microwave_busy";

        /// <summary>"Not tonight - the supervisor sits right here".</summary>
        public const string NotNowKey = "microwave_not_now";
    }
}
