using System.Collections.Generic;
using Player;
using PoliticalShift.Automation;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.DebugTools;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace PoliticalShift.Voters
{
    /**
     * Builds the NavMesh of the level when it starts and runs the honest voters
     * (VoterNpc): the queue at the barrier inside, the queue outside the entrance and
     * who gets a booth.
     *
     * The NavMesh comes from the physics colliders of the whole scene (NavMeshSurface
     * on this object, CollectObjects.All), built at runtime in Awake - so it always
     * matches the current level, nothing has to be baked by hand. The player and the
     * voters are left out.
     *
     * The day follows the opening hours of the polling station (GameManager.Schedule,
     * Voting window; without a GameManager it is open the whole time):
     * - At the opening the queue inside is full - every place taken - and 3-6 more wait
     *   outside the entrance (StartOutside - never more than there are places; #3507). The
     *   opening is when the Voting window opens - at the level start with the default
     *   times, later if an upgrade moves it.
     * - New voters keep the queue full. With street ends (#3563) they appear at the far ends
     *   of the sidewalk, out of sight of the building, every StreetInterval seconds while
     *   fewer than StreetWalkers are on their way and there are places left for them
     *   (VoterRules.ShouldSendWalker), and walk along the sidewalk to the gate; there they
     *   line up at the back - inside if nobody waits outside and the queue has room, else
     *   outside the door, else in the line on the sidewalk in front of the gate (StreetPlaces),
     *   which a voter coming from the far side joins as soon as it reaches its back. The line
     *   moves up through the gate whenever the queue outside the door has room. The way from
     *   the far ends is long, so the line is long too: its places are what lets enough voters
     *   be on their way at once to keep the booths busy. Without street ends a new one comes
     *   in at the spawn point inside the entrance door (right half) whenever the queue has a
     *   free place and nobody is waiting outside (VoterRules.ShouldSpawn), at most every
     *   DispatchInterval seconds.
     *   Nobody walks past the queue to a booth.
     * - Every voter goes home the way it came: out of the building, through the gate and
     *   along the sidewalk to its street end, where it disappears (after voting, fleeing, a
     *   fight, and the queue outside at closing time).
     * - At the closing nobody new comes in. The queue inside still gets to vote, like at a
     *   real election; the queue outside goes home (to their street ends, or without them
     *   to OutsideLeavePoint, or they simply disappear without one).
     * - Whenever the queue inside has room, the front voter outside comes in through the
     *   automatic door and lines up at the back.
     * - Every BoothInterval seconds (random, 1-3 by default) the front voter of the queue
     *   gets a random free booth - as long as KeepFreeBooths booths are still free
     *   afterwards (VoterRules.ShouldSendToBooth); with 10 booths and 2 kept free at most 8
     *   voters have one. From then on the next one only goes when a voter leaves a booth.
     *   The others move up one place and face forward (#3507).
     * - A waiting voter that is knocked out or flees leaves the queue; the gap closes.
     *
     * Every voter also gets health from its body size (MinHp/MaxHp, BonkRules.HpFor) and a
     * type (FearfulShare): a fearful one runs at the first hit, everybody else answers
     * according to what is left of them (#3484). Neither is visible - the player reads the
     * health off the body and finds out the rest by swinging.
     *
     * The places of both queues are the children of a marker object each (front first),
     * so their number follows the markers in the scene. The walkways (VoterRoute) keep
     * the voters to the left wall. Whom a voter leans to and votes is drawn at the spawn
     * from a shuffle bag (VoterLeaningBag, #3522): over a day the shares really are the
     * weights below (55 : 45 : 20 = 45 % of the votes for the player's party), while the
     * order of the voters stays random.
     *
     * All timers run in scaled time, so nothing happens while the game is paused. The
     * debug key (editor and development builds) or the context menu sends a voter in
     * right away, still by the same rules.
     */
    [RequireComponent(typeof(NavMeshSurface))]
    public class VoterSpawner : MonoBehaviour
    {
        [SerializeField]
        private CharacterPartCatalog m_Catalog;

        [Tooltip("Where new voters come in (VoterSpawn, inside the entrance door, in its right half). Empty = this object.")]
        [SerializeField]
        private Transform m_SpawnPoint;

        [Tooltip("Only without an Outside Leave Point: where leaving voters disappear (VoterExit, inside the entrance door, in its left half seen from inside). Empty = the spawn point.")]
        [SerializeField]
        private Transform m_ExitPoint;

        [Tooltip("Where every leaving voter disappears, outside and out of sight of the entrance (VoterLeaveOutside, #3502) - after voting, fleeing, a fight, and the queue outside when the polling station closes. Empty = inside at the Exit Point, the queue outside where it stands.")]
        [SerializeField]
        private Transform m_OutsideLeavePoint;

        [Tooltip("Where voters come from and go back to (#3563): the far ends of the sidewalk, out of sight of the building. Each end's children are the waypoints from the gate to it, in order. Empty = new voters come in at the Spawn Point and leave to the Outside Leave Point.")]
        [SerializeField]
        private Transform[] m_StreetEnds = System.Array.Empty<Transform>();

        [Tooltip("With street ends: how many voters may be on their way along the sidewalk at once (#3563). The walk takes one to two minutes, so it takes a good number to keep the queue going.")]
        [SerializeField, Min(1)]
        private int m_StreetWalkers = 26;

        [Tooltip("With street ends: seconds between two voters setting off (random between x and y), so they are spread along the sidewalk.")]
        [SerializeField]
        private Vector2 m_StreetInterval = new(1.5f, 4f);

        [Tooltip("The walkways along the left wall. Empty = straight over the NavMesh.")]
        [SerializeField]
        private VoterRoute m_Route;

        [Header("Queues")]
        [Tooltip("Parent of the places of the queue inside (front first), along the barrier.")]
        [SerializeField]
        private Transform m_QueuePlaces;

        [Tooltip("Parent of the places of the queue outside the entrance door (front first).")]
        [SerializeField]
        private Transform m_OutsidePlaces;

        [Tooltip("With street ends (#3563): parent of the places of the line on the sidewalk in front of the gate (front first, the one next to the gate) - where voters wait who find no place in the queues behind the gate.")]
        [SerializeField]
        private Transform m_StreetPlaces;

        [Tooltip("Voters outside the entrance at the opening: random between x and y, at most the number of places.")]
        [SerializeField]
        private Vector2Int m_StartOutside = new(3, 6);

        [Tooltip("Booths always kept free for the player: a voter only gets a booth if this many are still free afterwards.")]
        [SerializeField, Min(0)]
        private int m_KeepFreeBooths = VoterRules.DefaultKeepFreeBooths;

        [Tooltip("Seconds between two voters leaving the queue for a booth: random between x and y (#3507). Once only the kept-free booths are left, the next one goes when a booth is left.")]
        [SerializeField]
        private Vector2 m_BoothInterval = new(1f, 3f);

        [Tooltip("Seconds between two voters joining the queue - from outside, or new ones at the entrance - so they don't crowd the door.")]
        [SerializeField, Min(0f)]
        private float m_DispatchInterval = 1.2f;

        [Header("Spawning")]
        [Tooltip("Spawn new voters to keep the queue full (off = no new voters; the queues at the opening still come).")]
        [SerializeField]
        private bool m_Spawning = true;

        [Header("Voting")]
        // New names (#3511): the old m_VoteDuration of 3-5 s emptied the booths every half
        // second, so nobody ever stood in the queue.
        [Tooltip("Seconds a voter needs at the booth: between min (x) and max (y), most around the typical time.")]
        [SerializeField]
        private Vector2 m_VoteSeconds = new(8f, 40f);

        [Tooltip("The time (s) most voters need at the booth; some are quicker, few much slower.")]
        [SerializeField, Min(0f)]
        private float m_TypicalVoteSeconds = 18f;

        // Whom new voters lean to (#3506), as weights relative to the player's party - the
        // player may choose either party. Drawn from a shuffle bag (#3522), so a day really
        // ends up with these shares: 55 : 45 : 20 means 45 % of all votes for the player.
        [Tooltip("Weight of voters for the opponent (they wear its markers).")]
        [SerializeField, Min(0f)]
        private float m_OpponentWeight = 55f;

        [Tooltip("Weight of voters for the player's party (they wear its markers).")]
        [SerializeField, Min(0f)]
        private float m_OwnWeight = 45f;

        [Tooltip("Weight of undecided voters: no marker; in the booth they vote opponent or player's party in the ratio of the two weights above.")]
        [SerializeField, Min(0f)]
        private float m_UndecidedWeight = 20f;

        [Header("Voters")]
        [Tooltip("Speed of new voters while walking (m/s).")]
        [SerializeField, Min(0.1f)]
        private float m_WalkSpeed = 1.4f;

        [Tooltip("Speed of new voters while fleeing (m/s).")]
        [SerializeField, Min(0.1f)]
        private float m_FleeSpeed = 3.5f;

        [Tooltip("Size of new voters (m).")]
        [SerializeField]
        private VoterBodySize m_BodySize = VoterBodySize.Default;

        [Header("Bat")]
        [Tooltip("Health of the smallest voter of the catalog (#3484). The biggest gets MaxHp, everybody between them is interpolated by width and height.")]
        [SerializeField, Min(1)]
        private int m_MinHp = BonkRules.DefaultMinHp;

        [Tooltip("Health of the biggest voter of the catalog. What one hit of each weapon does is in the ToolModels asset (#3678, WeaponDamage).")]
        [SerializeField, Min(1)]
        private int m_MaxHp = BonkRules.DefaultMaxHp;

        [Tooltip("Share of voters who run at the first hit whatever is left of them - they are what makes a crowd scatter.")]
        [SerializeField, Range(0f, 1f)]
        private float m_FearfulShare = BonkRules.DefaultFearfulShare;

        [Tooltip("Share of the others who keep fighting past the flee threshold instead of running - to the knock-out.")]
        [SerializeField, Range(0f, 1f)]
        private float m_StayerShare = BonkRules.DefaultStayerShare;

        [Tooltip("From this share of its health taken a voter fights back (#3678); below it a hit only annoys it (a shove back, or wet / a huff at a distance).")]
        [SerializeField, Range(0f, 1f)]
        private float m_FightFrom = BonkRules.DefaultFightFrom;

        [Tooltip("From this share of its health taken a voter runs (#3678) - unless it is a stayer. All of it taken: knocked out.")]
        [SerializeField, Range(0f, 1f)]
        private float m_FleeFrom = BonkRules.DefaultFleeFrom;

        [Tooltip("How far (m) a voter shoves the player back when a hit hardly scratched it.")]
        [SerializeField, Min(0f)]
        private float m_PushDistance = BonkRules.DefaultPushDistance;

        [Tooltip("Seconds a knocked-out voter lies on the floor before it gets up and flees.")]
        [SerializeField, Min(0f)]
        private float m_KnockOutSeconds = 5f;

        [Tooltip("How a defiant voter (type C) fights back: strike rhythm and wind-up, reach, when it gives up, how fast it goes after the player.")]
        [SerializeField]
        private VoterFightSettings m_FightBack = new();

        [Header("Rare voter")]
        [Tooltip("Once the player owns a dart blaster: chance of a new voter to bring his own (Flashmob). 0 = never.")]
        [SerializeField, Range(0f, 1f)]
        private float m_BlasterVoterChance = FlashmobRules.DefaultChance;

        [Tooltip("Voters within this many metres of him join in when the player's dart hits him.")]
        [SerializeField, Min(1f)]
        private float m_BlasterVoterRadius = FlashmobRules.DefaultRadius;

        [Header("Player in the way")]
        [Tooltip("Voters walk round the player; one the player keeps blocking shoves the player aside (#3499): how often, how long, how far.")]
        [SerializeField]
        private VoterShoveSettings m_Shove = new();

        [Header("Debug")]
        [Tooltip("Sends a voter in right away (editor and development builds only).")]
        [SerializeField]
        private Key m_DebugKey = Key.F8;

        [Tooltip("Sends a voter in a costume in right away - the banana and the T-rex in turn (#3536, editor and development builds only).")]
        [SerializeField]
        private Key m_CostumeDebugKey = Key.F9;

        private int m_NextDebugCostume;

        private readonly List<VotingBooth> m_Booths = new();
        private readonly List<VotingBooth> m_FreeBooths = new();
        private readonly List<Transform> m_QueuePlaceList = new();
        private readonly List<Transform> m_OutsidePlaceList = new();
        private readonly List<Vector3> m_FromOutside = new();
        private readonly List<VoterNpc> m_Coming = new();
        private readonly List<Transform> m_StreetPlaceList = new();
        private VoterQueue<VoterNpc> m_Street = new(0);
        private float m_NextStreetIn;
        private float m_NextWalkerIn;
        private VoterQueue<VoterNpc> m_Queue = new(0);
        private VoterQueue<VoterNpc> m_Outside = new(0);
        private VoterLeaningBag m_Leanings;

        /// <summary>The bag the opponent's smugglers are drawn from (#3581), rebuilt when the election changes.</summary>
        private ShuffleBag m_SmugglerBag;
        private int m_SmugglerBagFor = -1;

        /// <summary>
        /// Queue places the player's complices need and the ordinary voters have to leave alone
        /// (#3504). Set by the AccompliceCrew: the men on the payroll who are not in the queue
        /// right now - one of them is at the mirror, so his place has to be held for him.
        ///
        /// Without this they could never get in at all. The queue is kept full on purpose
        /// (#3507: new voters keep it full and it starts full at the opening), so a complice
        /// walking up to the back of it would find no place, for the whole day.
        /// </summary>
        public int AccompliceReserve { get; set; }

        /// <summary>
        /// The queue is full as far as an ORDINARY voter is concerned: its places minus the ones
        /// held for the complices. They themselves use <see cref="VoterQueue{T}.IsFull"/>, so the
        /// reserve is theirs to use and nobody else's.
        /// </summary>
        private bool QueueFullForVoters => VoterRules.QueueFullForVoters(m_Queue.Count, m_Queue.Capacity, AccompliceReserve);

        /// <summary>The places really held for the complices: never the whole queue (VoterRules.HeldPlaces, #3588).</summary>
        private int HeldPlaces => VoterRules.HeldPlaces(m_Queue.Capacity, AccompliceReserve);
        private NavMeshSurface m_Surface;
        private float m_NextDispatchIn;
        private float m_NextEntryIn;
        private TimeSystem.ScheduledWindow m_OpeningHours;
        private bool m_IsOpen;
        private bool m_HasOpened;

        /// <summary>The polling station is open: voters come in.</summary>
        public bool IsOpen => m_IsOpen;

        public NavMeshSurface Surface => m_Surface;

        /// <summary>Where new voters come in.</summary>
        public Transform SpawnPoint => m_SpawnPoint != null ? m_SpawnPoint : transform;

        /// <summary>
        /// Where leaving voters disappear. Apart from the spawn point, so the ones going out
        /// (left half of the door) never walk into the ones coming in (right half).
        /// </summary>
        public Transform ExitPoint => m_ExitPoint != null ? m_ExitPoint : SpawnPoint;

        /// <summary>
        /// Where leaving voters walk to and disappear: outside, out of sight of the entrance
        /// (OutsideLeavePoint), or inside at the ExitPoint without one.
        /// </summary>
        public Transform LeavePoint => m_OutsideLeavePoint != null ? m_OutsideLeavePoint : ExitPoint;

        /// <summary>The voters' parts and looks (#3652: the extras of the main menu's live backdrop look like them).</summary>
        public CharacterPartCatalog Catalog => m_Catalog;

        /// <summary>Parent of the places of the queue inside, front first (#3652).</summary>
        public Transform QueuePlaces => m_QueuePlaces;

        /// <summary>Parent of the places of the queue outside the entrance door, front first (#3652).</summary>
        public Transform OutsidePlaces => m_OutsidePlaces;

        /// <summary>The far ends of the sidewalk voters come from and go back to (#3563); empty without.</summary>
        public IReadOnlyList<Transform> StreetEnds => m_StreetEnds;

        /// <summary>Voters come along the sidewalk and go back there (street ends set).</summary>
        public bool UsesStreet => m_StreetEnds != null && m_StreetEnds.Length > 0;

        /// <summary>The waypoints from the gate to street end <paramref name="end"/> (its children, in order).</summary>
        public static List<Vector3> WayTo(Transform end)
        {
            var points = new List<Vector3>();
            if (end != null)
            {
                foreach (Transform point in end)
                {
                    if (point.gameObject.activeSelf)
                    {
                        points.Add(point.position);
                    }
                }
            }

            return points;
        }

        /// <summary>The queue at the barrier inside (front = index 0).</summary>
        public VoterQueue<VoterNpc> Queue => m_Queue;

        /// <summary>The queue outside the entrance (front = index 0).</summary>
        public VoterQueue<VoterNpc> OutsideQueue => m_Outside;

        public bool Spawning
        {
            get => m_Spawning;
            set => m_Spawning = value;
        }

        /// <summary>Booths that nobody has right now (no voter reserved them, the player isn't inside).</summary>
        public int FreeBoothCount
        {
            get
            {
                CollectFreeBooths();
                return m_FreeBooths.Count;
            }
        }

        #region Unity Event Functions

        private void Awake()
        {
            m_Surface = GetComponent<NavMeshSurface>();
            BuildNavMesh();

            // The player's complices use this spawner's queue and booths (#3504), so their crew
            // lives here too - added in code, so no scene had to be re-wired for it.
            if (!TryGetComponent<AccompliceCrew>(out _))
            {
                gameObject.AddComponent<AccompliceCrew>();
            }
        }

        private void Start()
        {
            m_Booths.Clear();
            m_Booths.AddRange(FindObjectsByType<VotingBooth>(FindObjectsSortMode.None));
            if (m_Booths.Count == 0)
            {
                Debug.LogWarning($"[{nameof(VoterSpawner)}] No voting booth in the scene, no voters.", this);
            }

            CollectPlaces(m_QueuePlaces, m_QueuePlaceList);
            CollectPlaces(m_OutsidePlaces, m_OutsidePlaceList);
            m_Queue = new VoterQueue<VoterNpc>(m_QueuePlaceList.Count);
            m_Outside = new VoterQueue<VoterNpc>(m_OutsidePlaceList.Count);
            CollectPlaces(m_StreetPlaces, m_StreetPlaceList);
            m_Street = new VoterQueue<VoterNpc>(UsesStreet ? m_StreetPlaceList.Count : 0);

            // Without a GameManager (a test scene) the polling station is open the whole time.
            m_OpeningHours = GameManager.Instance != null ? GameManager.Instance.Schedule.Voting : null;
            if (m_OpeningHours == null)
            {
                OnOpened(null);
                return;
            }

            m_OpeningHours.Opened += OnOpened;
            m_OpeningHours.Closed += OnClosed;
            if (m_OpeningHours.IsOpen)
            {
                OnOpened(m_OpeningHours);
            }
        }

        private void OnDestroy()
        {
            if (m_OpeningHours != null)
            {
                m_OpeningHours.Opened -= OnOpened;
                m_OpeningHours.Closed -= OnClosed;
                m_OpeningHours = null;
            }
        }

        private void Update()
        {
            EnsurePlayerObstacle();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && m_DebugKey != Key.None && keyboard[m_DebugKey].wasPressedThisFrame)
            {
                TrySpawnVisitor();
            }

            if (keyboard != null && m_CostumeDebugKey != Key.None && keyboard[m_CostumeDebugKey].wasPressedThisFrame)
            {
                SpawnCostumeVoter();
            }
#endif

            DropGone(m_Queue, m_QueuePlaceList);
            DropGone(m_Outside, m_OutsidePlaceList);
            DropGone(m_Street, m_StreetPlaceList);

            // Before the player punches in the clock stands (#3532): the queues stand as they
            // were placed at the opening, nobody comes in and nobody goes to a booth.
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.IsClockHeld)
            {
                return;
            }

            // The front to a booth every BoothInterval seconds; the timer keeps running down
            // while no booth may be taken, so the next one goes as soon as a booth is left.
            m_NextDispatchIn -= Time.deltaTime;
            if (m_NextDispatchIn <= 0f && SendFrontToBooth())
            {
                m_NextDispatchIn = VoterRules.NextBoothDelay(m_BoothInterval, Random.value);
            }

            // A free place in the queue: the front one from outside, else a new voter (keeps it full).
            // Along the street (#3563) the new ones are already on their way: they set off on
            // their own clock and line up when they reach the gate.
            m_NextEntryIn -= Time.deltaTime;
            if (m_NextEntryIn <= 0f && (LetOneIn() || (!UsesStreet && m_Spawning && TrySpawnVisitor() != null)))
            {
                m_NextEntryIn = m_DispatchInterval;
            }

            if (UsesStreet)
            {
                m_Coming.RemoveAll(voter => voter == null || voter.State != VoterState.Waiting);
                JoinTheLineOnTheWay();
                m_NextStreetIn -= Time.deltaTime;
                if (m_NextStreetIn <= 0f && LetOneThroughTheGate())
                {
                    m_NextStreetIn = m_DispatchInterval;
                }
                m_NextWalkerIn -= Time.deltaTime;
                if (m_Spawning && m_NextWalkerIn <= 0f)
                {
                    m_NextWalkerIn = TrySpawnVisitor() != null ? VoterRules.NextBoothDelay(m_StreetInterval, Random.value) : 0.5f;
                }
            }
        }

        private void Reset()
        {
            m_Surface = GetComponent<NavMeshSurface>();
            m_Surface.collectObjects = CollectObjects.All;
            m_Surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        }

        #endregion

        #region Public Methods

        /// <summary>(Re)builds the NavMesh from the physics colliders of the scene, without the player.</summary>
        public void BuildNavMesh()
        {
            m_Surface.collectObjects = CollectObjects.All;
            m_Surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            foreach (PlayerController player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                if (!player.TryGetComponent(out NavMeshModifier modifier))
                {
                    modifier = player.gameObject.AddComponent<NavMeshModifier>();
                }

                modifier.ignoreFromBuild = true;
                modifier.applyToChildren = true;
            }

            m_Surface.BuildNavMesh();
            Debug.Log($"[{nameof(VoterSpawner)}] NavMesh built: {NavMesh.CalculateTriangulation().indices.Length / 3} triangles.", this);
        }

        /// <summary>
        /// Makes the player an obstacle the voters' avoidance walks round (#3499): a
        /// NavMeshObstacle in the size of its CharacterController, without carving - a hole
        /// in the NavMesh would let a voter "arrive" short of its goal. Also for a player
        /// spawned again (restart), so it is checked every frame.
        /// </summary>
        public static void EnsurePlayerObstacle()
        {
            GameManager manager = GameManager.Instance;
            PlayerController player = manager != null ? manager.Player : null;
            if (player == null || player.TryGetComponent(out NavMeshObstacle _))
            {
                return;
            }

            var obstacle = player.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.carving = false;
            if (player.TryGetComponent(out CharacterController controller))
            {
                obstacle.radius = controller.radius;
                obstacle.height = controller.height;
                obstacle.center = controller.center;
            }
        }

        /// <summary>The rare voter with his own dart blaster and what he starts (added on first use).</summary>
        public Flashmob Flashmob
        {
            get
            {
                if (m_Flashmob == null && !TryGetComponent(out m_Flashmob))
                {
                    m_Flashmob = gameObject.AddComponent<Flashmob>();
                }

                m_Flashmob.Chance = m_BlasterVoterChance;
                m_Flashmob.Radius = m_BlasterVoterRadius;
                return m_Flashmob;
            }
        }

        private Flashmob m_Flashmob;

        /// <summary>Puts a voter with a random look at <paramref name="position"/>; null if there is no NavMesh there.</summary>
        public VoterNpc SpawnVoter(Vector3 position, Quaternion rotation)
        {
            return SpawnVoter(position, rotation, PickStreetEnd());
        }

        /// <summary>A street end at random (#3563), null without any.</summary>
        private Transform PickStreetEnd()
        {
            int index = UsesStreet ? VoterRules.PickStreetEnd(m_StreetEnds.Length, Random.value) : -1;
            return index >= 0 ? m_StreetEnds[index] : null;
        }

        /// <summary>
        /// Creates a voter at <paramref name="position"/> that goes home to <paramref name="home"/>
        /// (a street end, along its waypoints) when it leaves - or to the LeavePoint without one.
        /// </summary>
        /// <summary>The smallest body the catalog makes (m) - the voter with MinHp (#3484).</summary>
        private Vector2 SmallestBody => new(m_BodySize.Width.x, Mathf.Max(m_BodySize.Height.x, m_BodySize.MinBodyHeight));

        /// <summary>The biggest body the catalog makes (m) - the voter with MaxHp.</summary>
        private Vector2 BiggestBody => new(m_BodySize.Width.y, Mathf.Max(m_BodySize.Height.y, m_BodySize.MinBodyHeight));

        private VoterNpc SpawnVoter(Vector3 position, Quaternion rotation, Transform home)
        {
            return SpawnVoter(position, rotation, home, null);
        }

        /// <param name="seed">The look to wear; null = a new one. A voter of a given look (the costume debug key, #3536) is never one of the flashmob, whose long coat would replace it.</param>
        private VoterNpc SpawnVoter(Vector3 position, Quaternion rotation, Transform home, int? seed)
        {
            // The leaning comes first: the look shows it (party markers, #3506).
            Party? leaning = RollLeaning(out Party vote);
            Flashmob flashmob = Flashmob;
            bool blaster = seed == null && flashmob.RollBlasterVoter();
            VoterNpc voter = VoterNpc.Create(m_Catalog, seed ?? Random.Range(1, int.MaxValue), position, rotation, m_BodySize, transform, leaning,
                blaster ? PoliticalShift.Characters.Outfit.LongCoat : null);
            if (voter != null)
            {
                if (blaster)
                {
                    flashmob.Adopt(voter);
                }

                voter.WalkSpeed = m_WalkSpeed;
                voter.FleeSpeed = m_FleeSpeed;
                voter.Prepare(vote, leaning == null, RollVoteDuration(), home != null ? home.position : LeavePoint.position, m_Route);
                MakeSmuggler(voter, vote);
                if (home != null)
                {
                    voter.SetWayHome(WayTo(home));
                }
                GiveBodyAndHabits(voter);
            }

            return voter;
        }

        /// <summary>
        /// What a voter is made of beyond his look and his errand, whoever sent him in: the
        /// health his body is worth and the type that decides how he answers a blow (#3484),
        /// and the two habits every voter in the room has - shoving past the player and
        /// chattering. A complice walks the same floor as everybody else, so he comes through
        /// here as well instead of keeping the defaults (#3610).
        /// </summary>
        private void GiveBodyAndHabits(VoterNpc voter)
        {
            voter.Type = BonkRules.RollType(m_FearfulShare, Random.value);
            voter.IsStayer = BonkRules.RollStayer(m_StayerShare, Random.value);
            voter.MaxHp = BonkRules.HpFor(voter.Size, SmallestBody, BiggestBody, m_MinHp, m_MaxHp);
            voter.FightFrom = m_FightFrom;
            voter.FleeFrom = m_FleeFrom;
            voter.PushDistance = m_PushDistance;
            voter.KnockOutSeconds = m_KnockOutSeconds;
            voter.FightSettings = m_FightBack;
            voter.gameObject.AddComponent<VoterShove>().Settings = m_Shove;
            voter.gameObject.AddComponent<VoterChatter>();
        }

        /// <summary>
        /// Sends a new voter in at the spawn point to the back of the queue, if the rules allow
        /// it (polling station open, nobody waiting outside, a free place in the queue); along the
        /// street one sets off at a far end (SendWalker, VoterRules.ShouldSendWalker). Null if
        /// nobody came.
        /// </summary>
        public VoterNpc TrySpawnVisitor()
        {
            if (!m_IsOpen)
            {
                return null;
            }

            // A level without queue places (e.g. the blockout): voters go straight to a booth.
            if (m_Queue.Capacity == 0)
            {
                return SpawnStraightToBooth();
            }

            // Along the street (#3563) a voter sets off long before it gets to the gate: whether
            // somebody waits outside right now says nothing about the time it arrives.
            if (UsesStreet)
            {
                return SendWalker();
            }

            if (!VoterRules.ShouldSpawn(m_IsOpen, !m_Outside.IsEmpty, QueueFullForVoters))
            {
                return null;
            }

            Transform spawn = SpawnPoint;
            VoterNpc voter = SpawnVoter(spawn.position, spawn.rotation, null);
            if (voter == null)
            {
                return null;
            }

            int place = Enqueue(m_Queue, voter);
            voter.JoinQueue(m_QueuePlaceList[place].position, m_QueuePlaceList[place].rotation,
                m_Route != null ? m_Route.EntranceToQueue : null);
            return voter;
        }

        /// <summary>
        /// The costume debug key (#3536, F9): a voter in the next costume of the catalog - the
        /// banana and the T-rex in turn - comes in at the entrance and joins the back of the queue
        /// inside, or walks straight to a free booth while the queue is full. Null if neither has
        /// room, or the catalog has no costume.
        /// </summary>
        public VoterNpc SpawnCostumeVoter()
        {
            List<int> costumes = CostumeDebugRules.Costumes(m_Catalog);
            if (costumes.Count == 0)
            {
                Debug.Log($"[{nameof(VoterSpawner)}] No costume in the catalog.", this);
                return null;
            }

            int part = costumes[m_NextDebugCostume % costumes.Count];
            int seed = CostumeDebugRules.SeedWearing(m_Catalog, part, Random.Range(1, 1 << 30));
            bool queue = m_Queue.Capacity > 0 && !m_Queue.IsFull && m_QueuePlaceList.Count > 0;
            VotingBooth booth = null;
            if (!queue)
            {
                CollectFreeBooths();
                booth = m_FreeBooths.Count > 0 ? m_FreeBooths[Random.Range(0, m_FreeBooths.Count)] : null;
            }

            if (seed < 0 || (!queue && booth == null))
            {
                Debug.Log($"[{nameof(VoterSpawner)}] No costume voter: no seed, or neither a place in the queue nor a free booth.", this);
                return null;
            }

            Transform spawn = SpawnPoint;
            VoterNpc voter = SpawnVoter(spawn.position, spawn.rotation, null, seed);
            if (voter == null)
            {
                return null;
            }

            m_NextDebugCostume++;
            if (queue)
            {
                int place = Enqueue(m_Queue, voter);
                voter.JoinQueue(m_QueuePlaceList[place].position, m_QueuePlaceList[place].rotation,
                    m_Route != null ? m_Route.EntranceToQueue : null);
            }
            else
            {
                voter.Visit(booth);
            }

            Debug.Log($"[{nameof(VoterSpawner)}] A voter in {m_Catalog.Headwear.Parts[part].Prefab.name} (seed {seed}) comes in.", this);
            return voter;
        }

        #region The player's complices (#3504)

        /// <summary>
        /// Puts one of the player's complices into the queue at the entrance, with
        /// <paramref name="seed"/> as his look - fixed, so he is the same face every day
        /// (AccompliceCrew). Null while the queue is full; the crew tries again next frame.
        ///
        /// He comes in through the same door, queues in the same places and gets a booth by the
        /// same rules as everybody else. The only thing the crew changes afterwards is whom he
        /// votes for and the markers he wears.
        /// </summary>
        public VoterNpc SpawnAccomplice(int seed)
        {
            if (!m_IsOpen || m_Queue.Capacity == 0 || m_Queue.IsFull)
            {
                return null;
            }

            Transform spawn = SpawnPoint;
            VoterNpc voter = VoterNpc.Create(m_Catalog, seed, spawn.position, spawn.rotation, m_BodySize, transform, null);
            if (voter == null)
            {
                return null;
            }

            voter.WalkSpeed = m_WalkSpeed;
            voter.FleeSpeed = m_FleeSpeed;
            voter.Prepare(GameManager.Instance != null ? GameManager.Instance.PlayerParty : Party.Red,
                false, RollVoteDuration(), LeavePoint.position, m_Route);
            GiveBodyAndHabits(voter);
            return TryRejoinQueue(voter) ? voter : null;
        }

        /// <summary>
        /// Puts <paramref name="voter"/> (back) into the queue inside - what a complice does after
        /// changing at the mirror. False while the queue is full, and then he goes home instead of
        /// standing about in the corridor.
        /// </summary>
        public bool TryRejoinQueue(VoterNpc voter)
        {
            if (voter == null || m_Queue.Capacity == 0 || m_Queue.IsFull || m_QueuePlaceList.Count == 0)
            {
                return false;
            }

            int place = Enqueue(m_Queue, voter);
            if (place < 0 || place >= m_QueuePlaceList.Count)
            {
                return false;
            }

            return voter.JoinQueue(m_QueuePlaceList[place].position, m_QueuePlaceList[place].rotation,
                m_Route != null ? m_Route.EntranceToQueue : null);
        }

        #endregion

        #endregion

        #region Private Methods

        [ContextMenu("Spawn Voter Now")]
        private void SpawnVoterNow()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning($"[{nameof(VoterSpawner)}] Voters only spawn in play mode.", this);
                return;
            }

            if (TrySpawnVisitor() == null)
            {
                Debug.Log($"[{nameof(VoterSpawner)}] No voter: the polling station is closed, somebody waits outside or the queue is full.", this);
            }
        }

        /// <summary>
        /// The polling station opened. The first time the queues of the opening come; after
        /// that (an upgrade opened it again) only new voters.
        /// </summary>
        private void OnOpened(TimeSystem.ScheduledWindow window)
        {
            m_IsOpen = true;
            if (m_HasOpened)
            {
                return;
            }

            m_HasOpened = true;
            OpenPollingStation();

            // Show the queue standing for a moment before it starts to move.
            m_NextDispatchIn = VoterRules.NextBoothDelay(m_BoothInterval, Random.value);
            m_NextEntryIn = m_DispatchInterval;
        }

        /// <summary>
        /// The polling station closed: nobody new comes in, the queue outside goes home and
        /// everybody still in the building leaves at once (#3515, ClosingTime).
        /// </summary>
        private void OnClosed(TimeSystem.ScheduledWindow window)
        {
            m_IsOpen = false;
            SendOutsideHome();
            SendComingHome();
            ClosingTime.SendAllOut(VoterNpc.Active);
        }

        /// <summary>
        /// The voters still on their way along the sidewalk turn round to their street end (#3578):
        /// they don't line up in front of a closed gate. One that can't walk any more disappears.
        /// </summary>
        private void SendComingHome()
        {
            foreach (VoterNpc voter in m_Coming.ToArray())
            {
                if (voter == null)
                {
                    continue;
                }

                voter.ReachedDestination -= OnWalkerArrived;
                SendHome(voter);
            }

            m_Coming.Clear();
        }

        /// <summary>Home along its way out; a voter that can't go (no way, already gone) disappears.</summary>
        private static void SendHome(VoterNpc voter)
        {
            if (voter.State == VoterState.Leaving || voter.State == VoterState.Fleeing)
            {
                return;
            }

            if (!voter.Leave() && voter.State == VoterState.Waiting)
            {
                Destroy(voter.gameObject);
            }
        }

        /// <summary>The voters on their way along the sidewalk who have not lined up yet (#3563).</summary>
        public IReadOnlyList<VoterNpc> Coming => m_Coming;

        /// <summary>
        /// A new voter appears at one of the far ends of the sidewalk, out of sight of the
        /// building, and walks along it to the gate (#3563), if the rules allow it
        /// (VoterRules.ShouldSendWalker). It lines up when it gets there (OnWalkerArrived).
        /// </summary>
        private VoterNpc SendWalker()
        {
            if (!VoterRules.ShouldSendWalker(m_IsOpen, m_Coming.Count, m_StreetWalkers, m_Queue.Count + m_Outside.Count + m_Street.Count + HeldPlaces,
                    m_Queue.Capacity + m_Outside.Capacity + m_Street.Capacity))
            {
                return null;
            }

            Transform home = PickStreetEnd();
            VoterNpc voter = SpawnVoter(home.position, home.rotation, home);
            if (voter == null)
            {
                return null;
            }

            // Back along its end's waypoints to the sidewalk in front of the gate.
            List<Vector3> way = WayTo(home);
            way.Reverse();
            Vector3 gate = m_Route != null && m_Route.StreetToEntrance.Count > 0 ? m_Route.StreetToEntrance[0] : SpawnPoint.position;
            if (!voter.JoinQueue(gate, home.rotation, way))
            {
                Destroy(voter.gameObject);
                return null;
            }

            m_Coming.Add(voter);
            voter.ReachedDestination += OnWalkerArrived;
            return voter;
        }

        /// <summary>
        /// A voter from the street reached the gate: it lines up at the back - inside if nobody
        /// waits outside and the queue there has room (through the door), else outside the door,
        /// else in the line on the sidewalk in front of the gate (#3563).
        /// </summary>
        private void OnWalkerArrived(VoterNpc voter)
        {
            voter.ReachedDestination -= OnWalkerArrived;
            m_Coming.Remove(voter);
            if (voter.State != VoterState.Waiting)
            {
                return;
            }

            IReadOnlyList<Vector3> path = m_Route != null ? m_Route.StreetToEntrance : null;
            // QueueFullForVoters, not m_Queue.IsFull: the places held for the player's
            // complices are not for a walker from the street either (#3504), it waits outside.
            GateArrival arrival = VoterRules.ArrivalAtGate(m_IsOpen, m_Street.IsEmpty, m_Outside.IsEmpty, m_Outside.IsFull, QueueFullForVoters, m_Street.IsFull);
            if (arrival == GateArrival.Queue)
            {
                int place = Enqueue(m_Queue, voter);
                var way = new List<Vector3>();
                if (path != null)
                {
                    way.AddRange(path);
                }

                way.Add(SpawnPoint.position);
                if (m_Route != null)
                {
                    way.AddRange(m_Route.EntranceToQueue);
                }

                voter.JoinQueue(m_QueuePlaceList[place].position, m_QueuePlaceList[place].rotation, way);
                return;
            }

            if (arrival == GateArrival.Outside)
            {
                JoinOutside(voter);
                return;
            }

            if (arrival == GateArrival.Street)
            {
                JoinTheLine(voter);
                return;
            }

            // Closed while it was on its way (#3578), or no place after all (should not happen,
            // ShouldSendWalker keeps one free): home again.
            SendHome(voter);
        }

        /// <summary>Through the gate and along the path to the back of the queue outside the door.</summary>
        private void JoinOutside(VoterNpc voter)
        {
            int place = Enqueue(m_Outside, voter);
            Transform target = m_OutsidePlaceList[place];
            // Through the gate and along the path up to its place (not past it to the door).
            var way = new List<Vector3>();
            if (m_Route != null)
            {
                foreach (Vector3 point in m_Route.StreetToEntrance)
                {
                    if (VoterRoute.Flat(point, target.position) > 0.5f && Vector3.Dot(point - target.position, (SpawnPoint.position - target.position).normalized) < 0f)
                    {
                        way.Add(point);
                    }
                }
            }

            voter.JoinQueue(target.position, target.rotation, way);
        }

        /// <summary>The back of the line on the sidewalk in front of the gate (#3563).</summary>
        private void JoinTheLine(VoterNpc voter)
        {
            m_Coming.Remove(voter);
            voter.ReachedDestination -= OnWalkerArrived;
            int place = Enqueue(m_Street, voter);
            voter.JoinQueue(m_StreetPlaceList[place].position, m_StreetPlaceList[place].rotation, null);
        }

        /// <summary>
        /// A voter on its way to the gate who reaches the back of the line on the sidewalk first
        /// (coming from the far side) joins it there, instead of walking past it to the gate.
        /// </summary>
        private void JoinTheLineOnTheWay()
        {
            // After closing nobody joins a line (#3578): they are on their way home.
            if (!VoterRules.LinesMove(m_IsOpen) || m_Street.IsFull || (m_Street.IsEmpty && !m_Outside.IsFull))
            {
                return;
            }

            Vector3 back = m_StreetPlaceList[m_Street.Count].position;
            foreach (VoterNpc voter in m_Coming.ToArray())
            {
                if (voter != null && VoterRoute.Flat(voter.transform.position, back) < JoinLineReach)
                {
                    JoinTheLine(voter);
                    if (m_Street.IsFull)
                    {
                        return;
                    }

                    back = m_StreetPlaceList[m_Street.Count].position;
                }
            }
        }

        /// <summary>A voter coming along the sidewalk joins the line this close to its back (m).</summary>
        private const float JoinLineReach = 1.3f;

        /// <summary>The front of the line on the sidewalk goes through the gate when the queue outside has room.</summary>
        private bool LetOneThroughTheGate()
        {
            VoterNpc front = m_Street.Front;
            if (!VoterRules.LinesMove(m_IsOpen) || front == null || m_Outside.IsFull || front.State != VoterState.Waiting || front.IsWalking)
            {
                return false;
            }

            m_Street.Dequeue();
            front.StateChanged -= OnQueuedVoterStateChanged;
            JoinOutside(front);
            MoveUp(m_Street, m_StreetPlaceList);
            return true;
        }

        /// <summary>The line on the sidewalk in front of the gate (front = index 0, #3563).</summary>
        public VoterQueue<VoterNpc> StreetLine => m_Street;

        /// <summary>
        /// The queue outside leaves: along the way out and the sidewalk to their street end
        /// (#3563); without street ends to OutsideLeavePoint, or they disappear without one.
        /// </summary>
        private void SendOutsideHome()
        {
            // The line on the sidewalk first: it is the nearest to the street ends (#3563).
            while (m_Street.Front != null)
            {
                VoterNpc voter = m_Street.Dequeue();
                voter.StateChanged -= OnQueuedVoterStateChanged;
                if (!voter.Leave())
                {
                    Destroy(voter.gameObject);
                }
            }

            m_Street.RemoveAll(voter => voter == null);
            while (m_Outside.Front != null)
            {
                VoterNpc voter = m_Outside.Dequeue();
                voter.StateChanged -= OnQueuedVoterStateChanged;
                bool gone = UsesStreet ? voter.Leave() : m_OutsideLeavePoint != null && voter.LeaveStraight(m_OutsideLeavePoint.position);
                if (!gone)
                {
                    Destroy(voter.gameObject);
                }
            }

            m_Outside.RemoveAll(voter => voter == null);
        }

        /// <summary>Without a queue: a new voter takes a free booth right away, if enough stay free.</summary>
        private VoterNpc SpawnStraightToBooth()
        {
            CollectFreeBooths();
            if (!VoterRules.CanTakeBooth(m_FreeBooths.Count, m_KeepFreeBooths))
            {
                return null;
            }

            Transform spawn = SpawnPoint;
            VoterNpc voter = SpawnVoter(spawn.position, spawn.rotation);
            if (voter != null)
            {
                voter.Visit(m_FreeBooths[Random.Range(0, m_FreeBooths.Count)]);
            }

            return voter;
        }

        /// <summary>
        /// The opening: fills both queues with voters already standing at their places. Along the
        /// street (#3563), at the level start (out of sight behind the loading), more are already on
        /// their way along the sidewalk, spread between the far ends and the gate, so the queue
        /// does not run dry while the first ones walk the long way.
        /// </summary>
        private void OpenPollingStation()
        {
            PlaceAtOpening(m_Queue, m_QueuePlaceList, VoterRules.OpeningQueueCount(m_QueuePlaceList.Count));
            PlaceAtOpening(m_Outside, m_OutsidePlaceList, VoterRules.StartCount(m_StartOutside, Random.value, m_OutsidePlaceList.Count));
            if (UsesStreet && Time.timeSinceLevelLoad < LevelStartSeconds)
            {
                PlaceWalkersAtOpening();
            }
        }

        /// <summary>The opening counts as the level start this long after loading (nobody sees the placing yet).</summary>
        private const float LevelStartSeconds = 2f;

        private void PlaceWalkersAtOpening()
        {
            int places = m_Queue.Capacity + m_Outside.Capacity + m_Street.Capacity - m_Queue.Count - m_Outside.Count
                         - HeldPlaces;
            int count = Mathf.Min(m_StreetWalkers, places);
            Vector3 gate = m_Route != null && m_Route.StreetToEntrance.Count > 0 ? m_Route.StreetToEntrance[0] : SpawnPoint.position;
            for (int i = 0; i < count; i++)
            {
                Transform home = PickStreetEnd();
                var way = new List<Vector3> { home.position };
                List<Vector3> street = WayTo(home);
                street.Reverse();
                way.AddRange(street);
                way.Add(gate);
                Vector3 position = VoterRules.PointAlong(way, Random.Range(0.08f, 0.92f), out Vector3 heading);
                VoterNpc voter = SpawnVoter(position, Quaternion.LookRotation(heading, Vector3.up), home);
                if (voter == null)
                {
                    continue;
                }

                if (!voter.JoinQueue(gate, home.rotation, street))
                {
                    Destroy(voter.gameObject);
                    continue;
                }

                m_Coming.Add(voter);
                voter.ReachedDestination += OnWalkerArrived;
            }
        }

        private void PlaceAtOpening(VoterQueue<VoterNpc> queue, List<Transform> places, int count)
        {
            for (int i = 0; i < count; i++)
            {
                VoterNpc voter = SpawnVoter(places[i].position, places[i].rotation);
                if (voter == null)
                {
                    continue;
                }

                int place = Enqueue(queue, voter);
                voter.PlaceInQueue(places[place].position, places[place].rotation);
            }
        }

        /// <summary>The front of the queue gets a booth if enough stay free; returns whether somebody went.</summary>
        private bool SendFrontToBooth()
        {
            VoterNpc front = m_Queue.Front;
            if (front == null)
            {
                return false;
            }

            // A front voter out fighting keeps its place; the queue waits until it is back.
            CollectFreeBooths();
            if (!VoterRules.ShouldSendToBooth(true, front.State == VoterState.Waiting, m_FreeBooths.Count, m_KeepFreeBooths))
            {
                return false;
            }

            m_Queue.Dequeue();
            front.StateChanged -= OnQueuedVoterStateChanged;
            front.Visit(m_FreeBooths[Random.Range(0, m_FreeBooths.Count)]);
            MoveUp(m_Queue, m_QueuePlaceList);
            return true;
        }

        /// <summary>The front voter outside comes in if the queue has room; returns whether somebody came.</summary>
        private bool LetOneIn()
        {
            VoterNpc front = m_Outside.Front;

            // QueueFullForVoters, not IsFull: the places held for the player's complices are not
            // for the line outside either (#3504), or the queue would simply be refilled from
            // there the moment one of them left for the mirror. After closing nobody moves up
            // at all (#3578).
            if (!VoterRules.LinesMove(m_IsOpen) || front == null || QueueFullForVoters || front.State != VoterState.Waiting)
            {
                return false;
            }

            m_Outside.Dequeue();
            front.StateChanged -= OnQueuedVoterStateChanged;
            int place = Enqueue(m_Queue, front);

            // Through the entrance door to the spawn point, then the walkway to the queue.
            m_FromOutside.Clear();
            m_FromOutside.Add(SpawnPoint.position);
            if (m_Route != null)
            {
                m_FromOutside.AddRange(m_Route.EntranceToQueue);
            }

            front.JoinQueue(m_QueuePlaceList[place].position, m_QueuePlaceList[place].rotation, m_FromOutside);
            MoveUp(m_Outside, m_OutsidePlaceList);
            return true;
        }

        private int Enqueue(VoterQueue<VoterNpc> queue, VoterNpc voter)
        {
            int place = queue.Enqueue(voter);
            if (place >= 0)
            {
                voter.StateChanged += OnQueuedVoterStateChanged;
            }

            return place;
        }

        /// <summary>Everybody walks to the place of their (new) index.</summary>
        private static void MoveUp(VoterQueue<VoterNpc> queue, List<Transform> places)
        {
            for (int i = 0; i < queue.Count; i++)
            {
                queue[i].MoveInQueue(places[i].position, places[i].rotation);
            }
        }

        /// <summary>Voters destroyed while waiting (should not happen, but the queue must not keep holes).</summary>
        private static void DropGone(VoterQueue<VoterNpc> queue, List<Transform> places)
        {
            if (queue.RemoveAll(voter => voter == null) > 0)
            {
                MoveUp(queue, places);
            }
        }

        /// <summary>
        /// A waiting voter knocked out, fleeing or leaving: out of the queue, the gap closes.
        /// One that fights back (type C) keeps its place; back from the fight it is sent to the
        /// place of its index, which may have moved up meanwhile.
        /// </summary>
        private void OnQueuedVoterStateChanged(VoterNpc voter, VoterState previous, VoterState current)
        {
            if (current == VoterState.Fighting)
            {
                return;
            }

            if (current == VoterState.Waiting)
            {
                if (previous == VoterState.Fighting)
                {
                    if (m_Queue.IndexOf(voter) >= 0)
                    {
                        MoveUp(m_Queue, m_QueuePlaceList);
                    }
                    else if (m_Outside.IndexOf(voter) >= 0)
                    {
                        MoveUp(m_Outside, m_OutsidePlaceList);
                    }
                    else if (m_Street.IndexOf(voter) >= 0)
                    {
                        MoveUp(m_Street, m_StreetPlaceList);
                    }
                }

                return;
            }

            voter.StateChanged -= OnQueuedVoterStateChanged;
            if (m_Queue.Remove(voter))
            {
                MoveUp(m_Queue, m_QueuePlaceList);
            }
            else if (m_Outside.Remove(voter))
            {
                MoveUp(m_Outside, m_OutsidePlaceList);
            }
            else if (m_Street.Remove(voter))
            {
                MoveUp(m_Street, m_StreetPlaceList);
            }
        }

        private void CollectFreeBooths()
        {
            m_FreeBooths.Clear();
            foreach (VotingBooth booth in m_Booths)
            {
                if (booth != null && booth.IsFreeForVoter)
                {
                    m_FreeBooths.Add(booth);
                }
            }
        }

        private static void CollectPlaces(Transform parent, List<Transform> places)
        {
            places.Clear();
            if (parent == null)
            {
                return;
            }

            foreach (Transform place in parent)
            {
                if (place.gameObject.activeSelf)
                {
                    places.Add(place);
                }
            }
        }

        /// <summary>
        /// The party a new voter shows (null = undecided) and the one it will vote: the same,
        /// or for an undecided voter one from the bag of the undecided (VoterLeaningBag). Drawn
        /// from a bag, not rolled freely, so a day ends up with the shares of the weights (#3522).
        /// </summary>
        private Party? RollLeaning(out Party vote)
        {
            Party playerParty = GameManager.Instance != null ? GameManager.Instance.PlayerParty : Party.Red;
            Party opponentParty = GameManager.Instance != null ? GameManager.Instance.OpponentParty : Party.Blue;
            m_Leanings ??= new VoterLeaningBag(m_OpponentWeight, m_OwnWeight, m_UndecidedWeight);
            return m_Leanings.Draw(Random.value, Random.value, playerParty, opponentParty, out vote);
        }

        private float RollVoteDuration()
        {
            return VoterRules.VoteDuration(Random.value, m_VoteSeconds.x, m_TypicalVoteSeconds, m_VoteSeconds.y);
        }

        /// <summary>
        /// Makes this voter one of the opponent's smugglers if the bag says so (#3581).
        ///
        /// Drawn from a shuffle bag over the voters who lean to the opponent, the way the day's
        /// leanings already are (#3522): a day gets exactly as many as the election says, in a
        /// random order, and two in a row can end up in the booths at the same time - which is
        /// what the design asks for. Only opponent voters are drawn from, so the day's shares
        /// stay exactly where they were measured; the smuggled ballots are the only addition.
        /// </summary>
        private void MakeSmuggler(VoterNpc voter, Party vote)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || vote != manager.OpponentParty)
            {
                return;
            }

            CountingSettings settings = manager.CountingSettings;
            int perDay = settings.SmugglersIn(manager.Election);
            if (perDay <= 0)
            {
                return;
            }

            if (m_SmugglerBag == null || m_SmugglerBagFor != perDay)
            {
                m_SmugglerBagFor = perDay;
                m_SmugglerBag = new ShuffleBag(SmugglerRules.BagWeights(perDay, settings.OpponentVotersPerDay),
                    Mathf.Max(perDay, settings.OpponentVotersPerDay));
            }

            if (m_SmugglerBag.Draw(Random.value) != 0)
            {
                return;
            }

            voter.gameObject.AddComponent<SmugglerVoter>().Setup(settings.SmuggledBallots);
        }

        #endregion
    }
}
