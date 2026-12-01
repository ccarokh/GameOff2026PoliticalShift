using System;
using System.Collections.Generic;
using PoliticalShift.Characters;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Voters
{
    /**
     * An honest voter, put together at runtime with Create (no prefab) like the
     * characters of the CharacterCrowdSpawner: a generated CharacterAppearance from a
     * random seed (the seed is in the object name, "Voter 48213"), scaled to human size
     * (VoterBodySize), one CapsuleCollider around the whole body to hit the voter with,
     * and a NavMeshAgent that walks the voter over the NavMesh the VoterSpawner built.
     *
     * Movement: every move goes to a target, optionally along waypoints first (the
     * walkways of the VoterRoute, which keep the voter to the left wall). A waypoint
     * counts as passed within WaypointReach, so the voter walks on without stopping.
     * GoTo walks to a point and raises ReachedDestination there; Leave walks and Flee
     * runs the voter along the exit walkway to the door, where Left is raised and the
     * voter is destroyed.
     *
     * The bat (PlayerBat, TakeHit): every hit flashes the voter and pushes it back a little.
     * How it reacts depends on its type, rolled at the spawn (BonkRules): a stoic one carries
     * on, a fearful one runs out after the first hit, a defiant one fights back (Fight); the
     * third hit knocks out any of them.
     * A knocked-out voter lies on the floor for KnockOutSeconds, gets up and flees. While it
     * lies there it has no collision at all - capsule and agent are off - so the player
     * and the other voters walk over it, nobody gets stuck behind a body in a narrow
     * passage, and the bat reaches a voter behind it.
     *
     * The life of a voter, driven by the VoterSpawner: it waits in a queue (Waiting -
     * JoinQueue, MoveInQueue, PlaceInQueue) and faces forward at its place; at the front
     * it gets a booth (Visit): it reserves the booth, walks into the polling room, turns
     * to the table and votes for the party rolled at the spawn (Prepare). The vote counts
     * (GameManager.Votes) only once the voting time is over; then the booth is free again
     * and the voter walks back to the door it came in by. Knocked out, fleeing or turned
     * away before (the player took the booth while the voter was still on the way:
     * TurnAway), the voter casts no vote. The booth is released as soon as the voter is
     * neither on the way to it nor voting (nor fighting).
     *
     * Fighting back (type C, #3470, VoterFight): after the first hit the voter draws a bat
     * (VoterBat), goes for the player and strikes in a fixed rhythm with a visible wind-up;
     * every strike that lands goes to PlayerHealth.TakeHit. It doesn't strike while the
     * player sits in a booth. It lets go when the player is knocked out, and gives up when
     * the player stays out of reach too long; then it goes back to what it was doing:
     * its queue place, its booth (kept - and held, so the player can't take it - for the
     * whole fight) or, having voted already, out of the building. Knocked out it drops the
     * bat, lies there and flees like any other voter.
     *
     * The voter talks gibberish (VoterVoice, #3482): when hit, now and then in the queue
     * and when the player looks at it from close by.
     *
     * The agent moves in scaled time, so voters stand still while the game is paused
     * (Time.timeScale = 0). Voters always stand upright: the root only ever turns around
     * the vertical axis.
     */
    public class VoterNpc : MonoBehaviour
    {
        /// <summary>How far a target may be from the NavMesh; it is moved onto the nearest point within.</summary>
        private const float TargetSampleRadius = 2f;

        /// <summary>Extra distance on top of the agent's stopping distance that still counts as arrived.</summary>
        private const float ArriveTolerance = 0.05f;

        /// <summary>A waypoint counts as passed this close (m), so the voter doesn't stop at it.</summary>
        public const float WaypointReach = 0.6f;

        /// <summary>Up to this angle (deg) between facing and way a voter walks at full speed (#3494).</summary>
        public const float TurnFullSpeedAngle = 45f;

        /// <summary>From this angle (deg) on a voter only creeps while it turns round (#3494).</summary>
        public const float TurnSlowestAngle = 120f;

        /// <summary>The share of its speed a voter keeps while its way lies behind it (#3494).</summary>
        public const float TurnMinSpeed = 0.1f;

        /// <summary>A new place closer than this to the current target is no change.</summary>
        private const float SamePlace = 0.05f;


        [Tooltip("Speed while walking to the queue, the booth or the door (m/s).")]
        [SerializeField, Min(0.1f)]
        private float m_WalkSpeed = 1.4f;

        [Tooltip("Speed while fleeing to the door (m/s).")]
        [SerializeField, Min(0.1f)]
        private float m_FleeSpeed = 3.5f;

        /// <summary>How fast it runs off as a share of FleeSpeed (#3678, FleeStyleRules.SpeedFactor): 1 until a hit drives it off.</summary>
        private float m_FleeSpeedFactor = 1f;

        [Tooltip("Current state (read only, for debugging).")]
        [SerializeField]
        private VoterState m_State;

        private static readonly List<VoterNpc> s_Active = new();

        private readonly VoterStateMachine m_Machine = new();
        private readonly List<Vector3> m_Waypoints = new();
        private NavMeshAgent m_Agent;
        private AgentWallGuard m_WallGuard;
        private bool m_HasDestination;
        private int m_WaypointIndex;
        private Vector3 m_Target;
        private bool m_FaceAtTarget;
        private Quaternion m_TargetFacing = Quaternion.identity;
        private VotingBooth m_Booth;
        private Vector3 m_Door;
        private IReadOnlyList<Vector3> m_WayHome;
        private float m_VotedSeconds;
        private bool m_ReportedTilt;
        private HumanRagdoll m_Ragdoll;
        private HumanActions m_Actions;
        private bool m_HasLooks;
        private CharacterFace m_Face;
        private HumanEmote m_Emote;
        private Renderer m_Body;
        private Animator m_Animator;
        private AnimatorCullingMode m_Culling;
        private Renderer[] m_Parts;
        private UnityEngine.Rendering.ShadowCastingMode[] m_PartShadows;
        private bool m_CastsShadow = true;
        private float m_KnockedOutFor;
        private float m_FlashLeft;

        /// <summary>m/s of the running push back: the hammer's, or a punch's own (TakePunch).</summary>
        private float m_KnockbackSpeed = KnockbackDistance / KnockbackSeconds;
        private float m_KnockbackLeft;
        private float m_StaggerLeft;

        /// <summary>Seconds it still stands for its reaction to the water (#3609, SplashRules.StandSeconds).</summary>
        private float m_FlinchLeft;

        /// <summary>When it last flinched at the water (Time.time), for SplashRules.FlinchCooldown.</summary>
        private float m_FlinchedAt = float.NegativeInfinity;

        /// <summary>Its avoidance priority while on its way (#3587, VoterAvoidance); standing it has the highest.</summary>
        private int m_WalkingPriority = VoterAvoidance.WalkingPriorities.x;

        /// <summary>The step back from the water still to go (#3609): seconds and which way, at what speed.</summary>
        private float m_RecoilLeft;
        private Vector3 m_RecoilVelocity;
        private Vector3 m_KnockbackDirection;
        private MaterialPropertyBlock m_FlashBlock;

        private VoterFight m_Fight;
        private VoterBat m_Bat;
        private bool m_FightsWithFists;
        private bool m_FightPunchCross;

        /// <summary>
        /// How long the jab of a fist fight holds the upper body (#3556). The fist is all the way
        /// out after about 0.25 s and stays out past the strike (the wind-up, 0.45 s); the rest
        /// of the clip (0.87 s) only brings it back slowly - that way back is the fists guard's
        /// (HumanEmote, HandPose.Fists), so the guard stands for over half of every swing interval.
        /// </summary>
        public const float PunchJabSeconds = 0.55f;

        /// <summary>How long the cross holds the upper body (#3556), as the jab (its clip: 1 s).</summary>
        public const float PunchCrossSeconds = 0.6f;
        private PoliticalShift.Health.PlayerHealth m_FightTarget;
        private float m_RepathIn;
        private bool m_ResumeInQueue;
        private Vector3 m_ResumePlace;
        private Quaternion m_ResumeFacing = Quaternion.identity;

        /// <summary>Seconds between two new paths to the player while going after them.</summary>
        private const float ChaseRepathSeconds = 0.25f;

        /// <summary>
        /// Where the voter stops in front of the player, as a share of the reach: close enough to
        /// hit, far enough for the player to see the wind-up.
        /// </summary>
        private const float FightStopShare = 0.75f;

        /// <summary>Stopping distance of every other move.</summary>
        private const float DefaultStoppingDistance = 0.1f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Seconds of the hit flash and of the push back.</summary>
        private const float FlashSeconds = 0.15f;

        private const float KnockbackSeconds = 0.15f;

        /// <summary>How far (m) a hit pushes the voter back.</summary>
        private const float KnockbackDistance = 0.3f;

        /// <summary>How long a hit voter staggers before it carries on with its reaction (#3496).</summary>
        public const float StaggerSeconds = 0.7f;

        /// <summary>How far a voter stumbles while it staggers, after the knockback (m, #3496).</summary>
        public const float StumbleDistance = 0.35f;

        /// <summary>Push (m/s, along the hit) a knocked-out voter's ragdoll gets, plus a little upwards (#3495).</summary>
        private const float KnockOutPush = 2.5f;
        private const float KnockOutLift = 1.2f;

        /// <summary>Seconds from the lying ragdoll pose back to the animation - the getting up (#3495).</summary>
        private const float StandUpSeconds = 0.6f;

        private static readonly Color FlashColor = new(1f, 0.35f, 0.3f);

        /// <summary>All voters currently in the level (enabled).</summary>
        public static IReadOnlyList<VoterNpc> Active => s_Active;

        public VoterState State => m_Machine.State;

        /// <summary>Seed of the generated look.</summary>
        public int Seed { get; private set; }

        public CharacterAppearance Appearance { get; private set; }

        /// <summary>Width and height of the body (m), headwear not included.</summary>
        public Vector2 Size { get; private set; }

        /// <summary>
        /// Its hands can be seen (#3536). Not in a costume with arms of its own (the T-rex): such
        /// a voter holds nothing that would float beside it - it fights with its fists, never
        /// draws a hammer or a blaster and carries no balloon.
        /// </summary>
        public bool ShowsHands { get; private set; } = true;

        /// <summary>Whether a voter hits back with its fists: after a punch - and always without hands to see, which have no hammer to hold (#3536).</summary>
        public static bool HitsBackWithFists(bool punched, bool showsHands) => punched || !showsHands;

        /// <summary>Whether a figure of <paramref name="genome"/> shows its hands: not in a costume whose hands are Hidden (#3536).</summary>
        public static bool HandsShow(CharacterPartCatalog catalog, CharacterGenome genome)
        {
            SlotChoice hat = genome != null ? genome[CharacterSlot.Headwear] : default;
            if (catalog == null || hat.IsEmpty || hat.Part < 0 || hat.Part >= catalog.Headwear.Parts.Count)
            {
                return true;
            }

            CharacterPart part = catalog.Headwear.Parts[hat.Part];
            return !part.Costume || HumanRig.ShowsArms(part.Hands);
        }

        public NavMeshAgent Agent => m_Agent;

        /// <summary>The walkways the voter keeps to; null = straight over the NavMesh.</summary>
        public VoterRoute Route { get; set; }

        /// <summary>The booth the voter has reserved (on the way or voting), null if none.</summary>
        public VotingBooth Booth => m_Booth;

        /// <summary>Where the voter came in and leaves again.</summary>
        public Vector3 Door => m_Door;

        /// <summary>
        /// The waypoints from the end of the exit walkway to Door (#3563): along the sidewalk to
        /// the street end the voter came from. Empty = straight from the walkway to the door.
        /// </summary>
        public IReadOnlyList<Vector3> WayHome => m_WayHome ?? System.Array.Empty<Vector3>();

        /// <summary>Sets the waypoints from the end of the exit walkway to Door (see WayHome).</summary>
        public void SetWayHome(IReadOnlyList<Vector3> way)
        {
            m_WayHome = way;
        }

        /// <summary>The party the voter votes for (rolled at the spawn; an undecided voter keeps it to itself).</summary>
        public Party Party { get; private set; }

        /// <summary>
        /// True if the voter shows no party (#3506): no markers - the target for manipulation.
        /// It still votes <see cref="Party"/> in the booth.
        /// </summary>
        public bool Undecided { get; private set; }

        /// <summary>The party the voter shows with its markers, null = undecided.</summary>
        public Party? ShownParty => Undecided ? null : Party;

        /// <summary>Seconds the voter needs at the booth.</summary>
        public float VoteDuration { get; private set; }

        /// <summary>True once the voter's vote was counted.</summary>
        public bool HasVoted { get; private set; }

        /// <summary>
        /// Ballots this voter puts into the box: 1 for everybody, more for one of the opponent's
        /// smugglers (#3581, SmugglerVoter). They all go to <see cref="Party"/>, in one go, when
        /// his time in the booth is up.
        /// </summary>
        public int Ballots { get; set; } = 1;

        /// <summary>How the voter reacts to the bat (rolled at the spawn; not visible).</summary>
        public VoterType Type { get; set; }

        /// <summary>
        /// One of the few who keep fighting below the flee threshold instead of running
        /// (#3484). Rolled once at the spawn, so the same voter behaves the same way all the
        /// way down.
        /// </summary>
        public bool IsStayer { get; set; }

        /// <summary>Hits taken so far.</summary>
        public int Hits { get; private set; }

        /// <summary>What hit it last (#3678): how it runs off depends on it (FleeStyleRules).</summary>
        public PoliticalShift.Tools.PlayerAttack LastWeapon { get; private set; } = PoliticalShift.Tools.PlayerAttack.Hammer;

        /// <summary>How it runs off, once it has had enough (#3678, FleeStyleRules); set when it starts to flee from a hit.</summary>
        public FleeStyle FleeStyle { get; private set; } = FleeStyle.Hurt;

        /// <summary>Squirted with the water pistol (#3548): wet, it drips (#3678: it no longer walks home at once).</summary>
        public bool IsWet { get; private set; }

        /// <summary>Nerfed (#3550) - hit by a foam dart or whatever calls TakeNerf (#3678: it no longer walks home at once).</summary>
        public bool IsNerfed { get; private set; }

        /// <summary>
        /// Held where it stands (SetHeld): it doesn't walk or turn by itself, whatever its state -
        /// something else (a dart battle) turns it. Let go, it carries on as before.
        /// </summary>
        public bool IsHeld { get; private set; }

        /// <summary>
        /// Every how many frames its face and pose are updated (VoterRules.UpdateEvery, #3563):
        /// more than 1 while it is far from the player and no camera sees it. Its animator, and
        /// shoving and greeting, which only happen next to the player, then wait altogether.
        /// </summary>
        public int UpdateEvery { get; private set; } = 1;

        /// <summary>
        /// What the voter can take (#3484). Set at the spawn from its body size
        /// (BonkRules.HpFor) and never shown - the player reads it off the body.
        /// </summary>
        public Vitals.Health Health { get; } = new(BonkRules.DefaultMaxHp);

        /// <summary>The voter's full health; setting it fills the pool up again.</summary>
        public int MaxHp
        {
            get => Health.Max;
            set => Health.Reset(Mathf.Max(1, value));
        }

        /// <summary>From this share of its health taken the voter fights back (#3678); below it a hit only annoys.</summary>
        public float FightFrom { get; set; } = BonkRules.DefaultFightFrom;

        /// <summary>From this share of its health taken the voter runs, unless it is a stayer (#3678).</summary>
        public float FleeFrom { get; set; } = BonkRules.DefaultFleeFrom;

        /// <summary>The share of its health it has taken so far (0..1, #3678).</summary>
        public float Taken => BonkRules.Taken(Health.Max - Health.Current, Health.Max);

        /// <summary>How far (m) a push shoves the player back.</summary>
        public float PushDistance { get; set; } = BonkRules.DefaultPushDistance;

        /// <summary>Seconds the push takes.</summary>
        public float PushSeconds { get; set; } = BonkRules.DefaultPushSeconds;

        /// <summary>Seconds a knocked-out voter lies on the floor before it gets up and flees.</summary>
        public float KnockOutSeconds { get; set; } = 5f;

        /// <summary>How a defiant voter fights back (strike rhythm, reach, giving up).</summary>
        public VoterFightSettings FightSettings { get; set; } = new();

        /// <summary>The fight while the voter fights back, null otherwise.</summary>
        public VoterFight CurrentFight => m_Fight;

        /// <summary>The voter's bat (added with the first fight), null before.</summary>
        public VoterBat Bat => m_Bat;

        /// <summary>The running fight is with the fists, not with the bat (#3556).</summary>
        public bool FightsWithFists => m_FightsWithFists;

        /// <summary>True while the voter walks somewhere (not standing at its place, the booth or lying).</summary>
        public bool IsWalking => m_HasDestination;

        public float WalkSpeed
        {
            get => m_WalkSpeed;
            set
            {
                m_WalkSpeed = Mathf.Max(0.1f, value);
                ApplyState();
            }
        }

        public float FleeSpeed
        {
            get => m_FleeSpeed;
            set
            {
                m_FleeSpeed = Mathf.Max(0.1f, value);
                ApplyState();
            }
        }

        /// <summary>Raised with (voter, previous, current) after every state change.</summary>
        public event Action<VoterNpc, VoterState, VoterState> StateChanged;

        /// <summary>Raised when the voter arrived at the target of a move (not when leaving).</summary>
        public event Action<VoterNpc> ReachedDestination;

        /// <summary>Raised when the voter reached the door (Leave, Flee), right before being destroyed.</summary>
        public event Action<VoterNpc> Left;

        /// <summary>Raised with the party once the voter's vote was counted.</summary>
        public event Action<VoterNpc, Party> Voted;

        /// <summary>Raised with (voter, reaction) after every hit with the bat that counted.</summary>
        public event Action<VoterNpc, HitReaction> Hit;

        /// <summary>Raised once, when the voter got wet (TakeSplash) - not a hit.</summary>
        public event Action<VoterNpc> Soaked;

        /// <summary>
        /// Raised when the voter flinches at the water (#3609): true the first time, when it got
        /// wet (after Soaked), false at a later squirt, at most once per SplashRules.FlinchCooldown.
        /// Only for the look - its face (VoterMood) and its voice (VoterVoice).
        /// </summary>
        public event Action<VoterNpc, bool> Splashed;

        /// <summary>Raised once, when the voter got nerfed (TakeNerf), with where it came from - not a hit: no KO, no voice.</summary>
        public event Action<VoterNpc, Vector3> Nerfed;

        /// <summary>Raised for every voter that got nerfed, with where it came from - for whoever wants to know (#3550).</summary>
        public static event Action<VoterNpc, Vector3> AnyNerfed;

        #region Public Methods

        /// <summary>
        /// Puts a voter together at the point of the NavMesh nearest to <paramref name="position"/>,
        /// in the default human size. Returns null if there is no NavMesh close to it.
        /// </summary>
        public static VoterNpc Create(CharacterPartCatalog catalog, int seed, Vector3 position, Quaternion rotation,
            Transform parent = null)
        {
            return Create(catalog, seed, position, rotation, VoterBodySize.Default, parent);
        }

        /// <summary>
        /// Puts a voter together at the point of the NavMesh nearest to <paramref name="position"/>,
        /// sized by <paramref name="size"/>. Returns null if there is no NavMesh close to it.
        /// </summary>
        public static VoterNpc Create(CharacterPartCatalog catalog, int seed, Vector3 position, Quaternion rotation,
            VoterBodySize size, Transform parent = null)
        {
            return Create(catalog, seed, position, rotation, size, parent, null);
        }

        /// <summary>
        /// As above, wearing the markers of <paramref name="markers"/> (#3506: a far and a near
        /// marker rolled from the seed, see VoterPartyMarkers); null = none (undecided).
        /// </summary>
        public static VoterNpc Create(CharacterPartCatalog catalog, int seed, Vector3 position, Quaternion rotation,
            VoterBodySize size, Transform parent, Party? markers)
        {
            return Create(catalog, seed, position, rotation, size, parent, markers, null);
        }

        /// <summary>
        /// As above, in the clothes of <paramref name="outfit"/> instead of what the seed rolls -
        /// also an outfit the voters never roll themselves (the long coat of the voter with the
        /// blaster); null = as rolled.
        /// </summary>
        public static VoterNpc Create(CharacterPartCatalog catalog, int seed, Vector3 position, Quaternion rotation,
            VoterBodySize size, Transform parent, Party? markers, Outfit? outfit)
        {
            if (catalog == null)
            {
                Debug.LogError($"{nameof(VoterNpc)}: no character catalog.");
                return null;
            }

            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, TargetSampleRadius, NavMesh.AllAreas))
            {
                Debug.LogWarning($"{nameof(VoterNpc)}: no NavMesh near {position}, voter not created.");
                return null;
            }

            var go = new GameObject($"Voter {seed}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(hit.position, Upright(rotation));

            // Build the look right away (not on Start), so the collider and the agent can take its size.
            var appearance = go.AddComponent<CharacterAppearance>();
            appearance.Initialize(catalog, seed);
            CharacterGenome genome = CharacterGenome.Generate(catalog, seed);
            if (outfit.HasValue)
            {
                genome.Human = HumanLook.Dressed(genome.Human, outfit.Value);

                // Its own glasses: no hat that doesn't go with glasses.
                CharacterGenome.DropHatOffOutfitGlasses(catalog, genome);

                // The eyes for the headwear worn in it (#3679).
                CharacterGenome.FitEyesToHeadwear(catalog, genome);
            }

            VoterPartyMarkers.Choice choice = VoterPartyMarkers.Roll(seed);
            if (markers.HasValue)
            {
                // A party cap replaces the hat and flattens the hair.
                VoterPartyMarkers.PrepareGenome(genome, choice);
            }

            // No hands to see in a costume with arms of its own (the T-rex): nothing to hold
            // either - no hammer, no blaster (#3536). Its balloon is tied to the costume (#3605).
            bool handsShow = HandsShow(catalog, genome);

            appearance.Apply(genome);

            // The parts may bring colliders of their own; the voter is hit by one capsule only.
            foreach (Collider partCollider in go.GetComponentsInChildren<Collider>(true))
            {
                partCollider.enabled = false;
            }

            Vector2 body = FitBody(go.transform, appearance, catalog, size);

            // The humanoid avatar remembers the proportions - so only now, at the final size (#3494).
            appearance.BuildAvatar();
            if (markers.HasValue)
            {
                VoterPartyMarkers.Dress(appearance, markers.Value, choice);
            }
            float radius = body.x * 0.5f;
            float height = Mathf.Max(body.x, body.y);

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);

            // Knocked-out voters already on the floor are no obstacle for a new one either (#3495).
            HumanRagdoll.IgnoreForAllDown(capsule);

            var agent = go.AddComponent<NavMeshAgent>();
            // A little wider than the body (VoterAvoidance.Margin): avoidance gives way earlier.
            agent.radius = radius + VoterAvoidance.Margin;
            agent.height = height;
            agent.angularSpeed = 360f;
            agent.acceleration = 8f;
            agent.stoppingDistance = DefaultStoppingDistance;
            // Somebody has to give way in a crowd; a fixed random priority per voter on its way
            // keeps two of them from pushing into each other forever - standing it is the most
            // important (VoterAvoidance, LateUpdate).
            int walkingPriority = VoterAvoidance.RollWalkingPriority(UnityEngine.Random.value);
            agent.avoidancePriority = walkingPriority;
            agent.Warp(hit.position);

            // Never bake a voter into the NavMesh, should it be rebuilt while the voter is around.
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            // Keeps the body out of walls and door frames and gets it going when stuck (#3587).
            go.AddComponent<AgentWallGuard>().Radius = radius;

            var voter = go.AddComponent<VoterNpc>();
            voter.m_WalkingPriority = walkingPriority;
            voter.Seed = seed;
            voter.ShowsHands = handsShow;
            voter.Appearance = appearance;
            voter.Size = body;
            voter.m_Door = hit.position;
            voter.ApplyState();

            // After the voter: the voice listens to its hits and takes its seed.
            go.AddComponent<VoterVoice>();

            // The face follows what happens to the voter (#3516).
            go.AddComponent<VoterMood>();

            // Every voter can be reported while he stands in a booth (#3581) - the honest ones
            // too, because a prompt that only appeared over the guilty one would be a stronger
            // tell than the sign over his head. The figure itself is the station, like the poll
            // workers at the counting tables.
            go.AddComponent<VoterReport>().Bind(voter);

            // A humanoid shoves with its arms; VoterShove takes this one as its gesture (#3496).
            if (voter.Actions != null)
            {
                go.AddComponent<HumanShoveGesture>();
            }
            return voter;
        }

        /// <summary>Sets what the voter votes, the door it leaves by and the walkways it keeps to.</summary>
        public void Prepare(Party party, float voteDuration, Vector3 door, VoterRoute route)
        {
            Prepare(party, false, voteDuration, door, route);
        }

        /// <summary>
        /// As above; <paramref name="undecided"/>: the voter shows no party yet (#3506) and
        /// only makes up its mind in the booth - <paramref name="party"/> is what it will vote then.
        /// </summary>
        public void Prepare(Party party, bool undecided, float voteDuration, Vector3 door, VoterRoute route)
        {
            Party = party;
            Undecided = undecided;
            VoteDuration = Mathf.Max(0f, voteDuration);
            m_Door = door;
            Route = route;
        }

        /// <summary>
        /// Walks to a place in a queue along <paramref name="via"/> (null = straight) and faces
        /// <paramref name="facing"/> there.
        /// </summary>
        public bool JoinQueue(Vector3 place, Quaternion facing, IReadOnlyList<Vector3> via)
        {
            return MoveTo(VoterState.Waiting, place, via, facing);
        }

        /// <summary>
        /// The queue moved up: the voter's place is now <paramref name="place"/>. A voter still on
        /// its walkway to the queue keeps to it and only aims for the new place.
        /// </summary>
        public bool MoveInQueue(Vector3 place, Quaternion facing)
        {
            if (State != VoterState.Waiting)
            {
                return false;
            }

            if (m_HasDestination && VoterRoute.Flat(place, m_Target) < SamePlace)
            {
                return true;
            }

            if (!m_HasDestination && VoterRoute.Flat(place, transform.position) < WaypointReach * 0.5f)
            {
                SetFacing(facing);
                return true;
            }

            if (m_HasDestination && m_WaypointIndex < m_Waypoints.Count)
            {
                if (!Sample(place, out Vector3 onMesh))
                {
                    return false;
                }

                m_Target = onMesh;
                SetFacing(facing);
                return true;
            }

            return MoveTo(VoterState.Waiting, place, null, facing);
        }

        /// <summary>Puts the voter straight at a queue place, standing and facing forward (the queue at the opening).</summary>
        public void PlaceInQueue(Vector3 place, Quaternion facing)
        {
            if (!m_Machine.TryChange(VoterState.Waiting) && State != VoterState.Waiting)
            {
                return;
            }

            if (Sample(place, out Vector3 onMesh))
            {
                m_Agent.Warp(onMesh);
            }

            transform.rotation = Upright(facing);
            m_Waypoints.Clear();
            m_HasDestination = false;
            SetFacing(facing);
            if (m_Agent.isOnNavMesh)
            {
                m_Agent.ResetPath();
            }

            ApplyState();
        }

        /// <summary>
        /// Starts a visit: reserves <paramref name="booth"/>, walks along the walkway into the
        /// polling room to the booth's stand point and votes there, then walks back to the door.
        /// False if the booth can't be reserved or reached; the voter then leaves right away.
        /// </summary>
        public bool Visit(VotingBooth booth)
        {
            // A new visit is a new vote: a complice comes back for another one (#3601).
            HasVoted = false;

            if (booth == null || !booth.TryReserve(this))
            {
                Leave();
                return false;
            }

            m_Booth = booth;
            if (!MoveTo(VoterState.WalkingToBooth, booth.VoterStandPosition, Route != null ? Route.QueueToVoting : null,
                    booth.VoterStandRotation))
            {
                ReleaseBooth();
                Leave();
                return false;
            }

            return true;
        }

        /// <summary>
        /// The player took the booth before the voter got there: the voter turns back where
        /// it is and leaves without voting. Called by the booth, which has already let go of it.
        /// </summary>
        public void TurnAway()
        {
            m_Booth = null;
            Leave();
        }

        /// <summary>
        /// Walks to <paramref name="target"/> (straight, no walkway) and raises ReachedDestination
        /// there. Returns false if the voter can't (on the way out already, or the target is off
        /// the NavMesh). It is no visit: a booth the voter still holds is let go (#3601), so it
        /// neither stays reserved nor gets voted in at the end of the walk.
        /// </summary>
        public bool GoTo(Vector3 target)
        {
            ReleaseBooth();
            return MoveTo(VoterState.WalkingToBooth, target, null, null);
        }

        /// <summary>Walks along the exit walkway to the door it came in by and disappears there.</summary>
        public bool Leave()
        {
            return MoveTo(VoterState.Leaving, m_Door, WayOut(m_Door), null);
        }

        /// <summary>Walks along the exit walkway to <paramref name="door"/> and disappears there.</summary>
        public bool Leave(Vector3 door)
        {
            return MoveTo(VoterState.Leaving, door, WayOut(door), null);
        }

        /// <summary>
        /// Walks straight to <paramref name="point"/> (no walkway - e.g. away from the queue
        /// outside, not through the building) and disappears there.
        /// </summary>
        public bool LeaveStraight(Vector3 point)
        {
            return MoveTo(VoterState.Leaving, point, null, null);
        }

        /// <summary>Runs along the exit walkway to the door at flee speed and disappears there.</summary>
        public bool Flee()
        {
            return MoveTo(VoterState.Fleeing, m_Door, WayOut(m_Door), null);
        }

        /// <summary>Runs along the exit walkway to <paramref name="door"/> at flee speed and disappears there.</summary>
        public bool Flee(Vector3 door)
        {
            return MoveTo(VoterState.Fleeing, door, WayOut(door), null);
        }

        /// <summary>Stops to vote; the voting time starts now.</summary>
        public bool BeginVoting()
        {
            if (!Stop(VoterState.Voting))
            {
                return false;
            }

            m_VotedSeconds = 0f;
            return true;
        }

        /// <summary>Knocked out: falls over and lies still for KnockOutSeconds, then flees.</summary>
        public bool KnockOut()
        {
            return Stop(VoterState.KnockedOut);
        }

        /// <summary>
        /// Fights back (type C): draws the bat and goes for the player until the player is
        /// knocked out or gets away; then back to the queue place, the booth or out. The booth
        /// stays reserved and is held for the whole fight. False if there is no player to
        /// fight or the voter can't (knocked out).
        /// </summary>
        public bool Fight()
        {
            return Fight(false);
        }

        /// <summary>
        /// As Fight, with <paramref name="withFists"/> the voter hits back with its fists
        /// instead of drawing the bat (#3556, after a punch): a jab and a cross by turns
        /// (HumanActions), same rhythm, reach and damage as the bat.
        /// </summary>
        public bool Fight(bool withFists)
        {
            // Without hands to see it has no hammer to swing either (#3536).
            withFists = HitsBackWithFists(withFists, ShowsHands);

            PoliticalShift.Health.PlayerHealth target = FindPlayerHealth();
            if (target == null || State == VoterState.Fighting)
            {
                return false;
            }

            // Where to go back to afterwards; must be read before Stop clears the move.
            bool inQueue = State == VoterState.Waiting;
            Vector3 place = m_Target;
            Quaternion facing = m_TargetFacing;

            if (!Stop(VoterState.Fighting))
            {
                return false;
            }

            m_ResumeInQueue = inQueue;
            m_ResumePlace = place;
            m_ResumeFacing = facing;

            // Held, not only reserved: the player can't take it while its voter is out fighting.
            if (m_Booth != null)
            {
                m_Booth.TryOccupy(this);
            }

            m_FightTarget = target;
            m_Fight = new VoterFight(FightSettings);
            m_RepathIn = 0f;
            m_Agent.updateRotation = true;
            m_FightsWithFists = withFists;
            ApplyState();

            if (withFists)
            {
                return true;
            }

            if (m_Bat == null)
            {
                m_Bat = gameObject.AddComponent<VoterBat>();
            }

            m_Bat.Draw(Size, FightSettings.DrawSeconds);

            // A humanoid swings the bat with both hands from its real right shoulder (#3496).
            HumanActions actions = Actions;
            if (actions != null)
            {
                m_Bat.HoldWith(Appearance.GetAnchor(HumanAnchor.ShoulderRight), Appearance.GetAnchor(HumanAnchor.ShoulderLeft), actions.ArmLength);
                actions.HoldWithBothHands(m_Bat.Grip);
            }

            return true;
        }

        /// <summary>
        /// Hit with the hammer from <paramref name="from"/> (the player's position) for the
        /// hammer's damage (WeaponDamage): flashes, gets pushed back and reacts by what it has
        /// taken (BonkRules.ReactionTo). Returns the reaction; Ignored while knocked out.
        /// </summary>
        public HitReaction TakeHit(Vector3 from)
        {
            return TakeHit(from, PoliticalShift.Tools.WeaponDamage.Current.Hammer);
        }

        /// <summary>
        /// Hit from <paramref name="from"/> for <paramref name="damage"/> points (#3484): the
        /// damage comes off the health first, and the share of it taken decides what the voter
        /// does (BonkRules.ReactionTo, #3678) - a shove back while it is hardly hurt, a fight
        /// from 30 %, running from 80 %, and the floor at 100 %. A voter already lying on the
        /// floor takes no damage at all.
        /// </summary>
        public HitReaction TakeHit(Vector3 from, int damage)
        {
            HitReaction reaction = Damage(damage, PoliticalShift.Tools.PlayerAttack.Hammer);
            if (reaction == HitReaction.Ignored)
            {
                return reaction;
            }

            m_FlashLeft = FlashSeconds;
            m_KnockbackLeft = KnockbackSeconds;
            m_KnockbackSpeed = KnockbackDistance / KnockbackSeconds;
            m_KnockbackDirection = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized;
            reaction = Act(reaction, false);

            // Every hit that doesn't knock it out makes it stagger first (#3496): it stumbles
            // in the direction of the hit, then carries on with its reaction.
            Stagger(reaction == HitReaction.KnockOut ? 0f : StaggerSeconds);
            Hit?.Invoke(this, reaction);
            return reaction;
        }

        /// <summary>
        /// <paramref name="damage"/> of <paramref name="weapon"/> off the health (#3678) and the
        /// reaction to what is taken now (BonkRules.ReactionTo, as the weapon shows it:
        /// BonkRules.ForWeapon). Counts the hit and remembers the weapon. Ignored - and nothing
        /// taken - while knocked out.
        /// </summary>
        private HitReaction Damage(int damage, PoliticalShift.Tools.PlayerAttack weapon)
        {
            if (State == VoterState.KnockedOut)
            {
                return HitReaction.Ignored;
            }

            Health.TakeDamage(Mathf.Max(0, damage));
            HitReaction reaction = BonkRules.ForWeapon(BonkRules.ReactionTo(Type, Taken, State, IsStayer, FightFrom, FleeFrom), weapon);
            if (reaction != HitReaction.Ignored)
            {
                Hits++;
                LastWeapon = weapon;
            }

            return reaction;
        }

        /// <summary>
        /// Does what <paramref name="reaction"/> asks for (#3678): runs off (FleeStyleRules), goes
        /// down, fights back - with its fists after a punch (#3556) - or shoves the player back.
        /// A fight or a shove without a player to do it to is an ordinary hit (CarryOn).
        /// </summary>
        private HitReaction Act(HitReaction reaction, bool withFists)
        {
            switch (reaction)
            {
                case HitReaction.Flee:
                    RunOff();
                    break;
                case HitReaction.KnockOut:
                    KnockOut();
                    break;
                case HitReaction.FightBack:
                    if (!Fight(withFists))
                    {
                        reaction = HitReaction.CarryOn;
                    }

                    break;
                case HitReaction.Push:
                    if (!PushPlayer())
                    {
                        reaction = HitReaction.CarryOn;
                    }

                    break;
            }

            return reaction;
        }

        /// <summary>Runs off after a hit (#3678): the way it runs depends on what hit it and how often (FleeStyleRules).</summary>
        private void RunOff()
        {
            FleeStyle = FleeStyleRules.Choose(LastWeapon, Hits);
            m_FleeSpeedFactor = FleeStyleRules.SpeedFactor(FleeStyle);
            Flee();
        }

        /// <summary>Stumbles for <paramref name="seconds"/> (#3496): stands, plays the stagger; 0 = none.</summary>
        private void Stagger(float seconds)
        {
            m_StaggerLeft = seconds;
            if (seconds <= 0f)
            {
                return;
            }

            if (m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = true;
                m_Agent.velocity = Vector3.zero;
            }

            if (Actions != null)
            {
                Actions.PlayStagger(seconds, UnityEngine.Random.value < 0.5f);
            }
        }

        /// <summary>
        /// The voter shoves the player back once (#3484, HitReaction.Push): a big one hit by
        /// something light is not hurt, it is annoyed. The shove runs on the player and along
        /// the NavMesh only, so it never pushes him through a wall. False when there is
        /// nobody to shove - the hit then counts as an ordinary one.
        /// </summary>
        private bool PushPlayer()
        {
            GameManager manager = GameManager.Instance;
            global::Player.PlayerController player = manager != null ? manager.Player : null;
            if (player == null)
            {
                return false;
            }

            Vector3 away = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
            if (away.sqrMagnitude < 0.0001f)
            {
                away = -transform.forward;
            }

            Vector3 offset = VoterShove.ClampToNavMesh(player.transform.position, away.normalized * Mathf.Max(0f, PushDistance));
            player.Push(offset, PushSeconds);
            return true;
        }

        /// <summary>
        /// Punched by the player's fist from <paramref name="from"/> (#3552): the punch's damage
        /// (WeaponDamage) comes off the health and the voter reacts on the same scale as to the
        /// hammer (#3678) - annoyed, fighting back (with its fists, #3556), running or down. It
        /// flashes, is shoved back by <paramref name="settings"/>' distance (along the NavMesh,
        /// never into a wall) and staggers for a moment. Raises Hit like a hammer blow, so
        /// voice and mood react. Ignored while knocked out.
        /// </summary>
        public HitReaction TakePunch(Vector3 from, FistSettings settings)
        {
            settings ??= new FistSettings();
            HitReaction reaction = Damage(PoliticalShift.Tools.WeaponDamage.Current.Punch, PoliticalShift.Tools.PlayerAttack.Punch);
            if (reaction == HitReaction.Ignored)
            {
                return reaction;
            }

            m_FlashLeft = FlashSeconds;
            m_KnockbackLeft = settings.ShoveDistance > 0f ? settings.ShoveSeconds : 0f;
            m_KnockbackSpeed = settings.ShoveDistance / Mathf.Max(0.01f, settings.ShoveSeconds);
            m_KnockbackDirection = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized;
            reaction = Act(reaction, true);

            Stagger(reaction == HitReaction.KnockOut ? 0f : Mathf.Min(settings.StaggerSeconds, StaggerSeconds));
            Hit?.Invoke(this, reaction);
            return reaction;
        }

        /// <summary>
        /// Squirted with the water pistol (#3548) - one stream on it, however long, is one squirt
        /// (PlayerWaterGun): the squirt's damage (WeaponDamage) comes off the health and the
        /// voter reacts on the same scale as to the hammer (#3678). Hardly hurt it is Soaked and
        /// carries on - it no longer walks home at once; from 30 % it fights back, from 80 % it
        /// runs, dripping (FleeStyleRules), at 100 % it goes down. Ignored while knocked out.
        ///
        /// It shows it (#3609): it stands for a moment, flinches with its arms up in front of
        /// its face and shakes the water off (Splashed - the face and the shout are VoterMood's
        /// and VoterVoice's); wet already, it only flinches again. With the flinch it steps back
        /// from the water (out of <paramref name="from"/>, if known).
        /// </summary>
        public HitReaction TakeSplash(Vector3? from = null)
        {
            return TakeSplash(from, PoliticalShift.Tools.WeaponDamage.Current.Squirt);
        }

        /// <summary>As <see cref="TakeSplash(Vector3?)"/>, for <paramref name="damage"/> points.</summary>
        public HitReaction TakeSplash(Vector3? from, int damage)
        {
            bool first = !IsWet;
            HitReaction reaction = Damage(damage, PoliticalShift.Tools.PlayerAttack.Water);
            if (reaction == HitReaction.Ignored)
            {
                return reaction;
            }

            if (first)
            {
                IsWet = true;
                PoliticalShift.Tools.WaterEffects.AddDrips(transform, Size.y);
                Soaked?.Invoke(this);
            }

            if (reaction != HitReaction.KnockOut && (first || SplashRules.FlinchesAgain(true, State, Time.time - m_FlinchedAt)))
            {
                Flinch(first, from);
            }

            reaction = Act(reaction, false);
            if (reaction != HitReaction.Soaked)
            {
                // More than wet: the voice and the face answer the fight, the run or the fall.
                Hit?.Invoke(this, reaction);
            }

            return reaction;
        }

        /// <summary>
        /// Stands still for the reaction to the water (#3609), steps back from it (out of
        /// <paramref name="from"/>) and tells the face and the voice.
        /// </summary>
        private void Flinch(bool first, Vector3? from)
        {
            m_FlinchedAt = Time.time;
            m_FlinchLeft = Mathf.Max(m_FlinchLeft, SplashRules.StandSeconds(first));
            m_RecoilLeft = SplashRules.RecoilSeconds;
            m_RecoilVelocity = SplashRules.RecoilDirection(transform.position, from, transform.forward)
                               * (SplashRules.RecoilFor(first) / SplashRules.RecoilSeconds);
            ApplyState();
            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.velocity = Vector3.zero;

                // The others walk round it instead of pushing it along (VoterAvoidance): stopped,
                // it stands - measured, without that the queue moving up into its place carried a
                // flinching voter up to 1.4 m.
                UpdateAvoidance();
            }

            Splashed?.Invoke(this, first);
        }

        /// <summary>
        /// The step back from the water (#3609) for <paramref name="deltaTime"/>: along the floor
        /// of the NavMesh - never through a wall or off it - and not while held or knocked out.
        /// </summary>
        private void StepBack(float deltaTime)
        {
            if (m_RecoilLeft <= 0f)
            {
                return;
            }

            float step = Mathf.Min(deltaTime, m_RecoilLeft);
            m_RecoilLeft -= step;
            if (IsHeld || State == VoterState.KnockedOut || m_Agent == null || !m_Agent.enabled || !m_Agent.isOnNavMesh)
            {
                m_RecoilLeft = 0f;
                return;
            }

            m_Agent.Move(m_RecoilVelocity * step);
        }

        /// <summary>
        /// Nerfed (#3550) by something from <paramref name="from"/> - a foam dart, or whatever else
        /// nerfs voters later: the dart's damage (WeaponDamage) comes off the health and the voter
        /// reacts on the same scale as to the hammer (#3678). Hardly hurt it huffs towards it,
        /// looks annoyed (VoterMood) and carries on - it no longer walks home at once; from 30 %
        /// it fights back, from 80 % it walks off grumbling (FleeStyleRules), at 100 % it goes
        /// down. Ignored while knocked out.
        /// </summary>
        public HitReaction TakeNerf(Vector3 from)
        {
            return TakeNerf(from, PoliticalShift.Tools.WeaponDamage.Current.Dart);
        }

        /// <summary>As <see cref="TakeNerf(Vector3)"/>, for <paramref name="damage"/> points.</summary>
        public HitReaction TakeNerf(Vector3 from, int damage)
        {
            HitReaction reaction = Damage(damage, PoliticalShift.Tools.PlayerAttack.Dart);
            if (reaction == HitReaction.Ignored)
            {
                return reaction;
            }

            IsNerfed = true;
            if (reaction != HitReaction.KnockOut && TryGetComponent(out VoterShoveGesture huff))
            {
                huff.Play(from - transform.position);
            }

            reaction = Act(reaction, false);
            Nerfed?.Invoke(this, from);
            AnyNerfed?.Invoke(this, from);
            if (reaction != HitReaction.Nerfed)
            {
                Hit?.Invoke(this, reaction);
            }

            return reaction;
        }

        /// <summary>Holds the voter where it stands (true) or lets it carry on (false), see IsHeld.</summary>
        public void SetHeld(bool held)
        {
            if (IsHeld == held)
            {
                return;
            }

            IsHeld = held;
            if (held && m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.velocity = Vector3.zero;
            }

            ApplyState();
        }

        /// <summary>True once the agent has a path and is within its stopping distance of the end.</summary>
        /// <summary>
        /// The share of its speed a walking voter may use while it still turns towards
        /// <paramref name="desired"/> (#3494): full speed up to TurnFullSpeedAngle off its
        /// facing, down to TurnMinSpeed from TurnSlowestAngle on (walking off the other way).
        /// </summary>
        public static float TurnSpeedFactor(Vector3 facing, Vector3 desired)
        {
            facing.y = 0f;
            desired.y = 0f;
            if (facing.sqrMagnitude < 1e-6f || desired.sqrMagnitude < 1e-6f)
            {
                return 1f;
            }

            float angle = Vector3.Angle(facing, desired);
            return Mathf.Lerp(1f, TurnMinSpeed, Mathf.InverseLerp(TurnFullSpeedAngle, TurnSlowestAngle, angle));
        }

        /// <summary>
        /// How far a staggering voter stumbles this frame (#3496): StumbleDistance over
        /// StaggerSeconds, fast at first and slower until it stands.
        /// </summary>
        public static float StumbleStep(float staggerLeft, float deltaTime)
        {
            float left = Mathf.Clamp(staggerLeft, 0f, StaggerSeconds) / StaggerSeconds;
            return 2f * StumbleDistance / StaggerSeconds * left * Mathf.Max(0f, deltaTime);
        }

        public static bool HasArrived(bool pathPending, float remainingDistance, float stoppingDistance)
        {
            return !pathPending && remainingDistance <= stoppingDistance + ArriveTolerance;
        }

        #endregion

        #region Unity Event Functions

        private void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            m_WallGuard = GetComponent<AgentWallGuard>();
            m_Machine.Changed += OnStateChanged;
            m_State = m_Machine.State;
        }

        private void OnEnable()
        {
            s_Active.Add(this);
        }

        private void OnDisable()
        {
            s_Active.Remove(this);
        }

        private void OnDestroy()
        {
            m_Machine.Changed -= OnStateChanged;
            ReleaseBooth();
        }

        private void OnValidate()
        {
            if (Application.isPlaying && m_Agent != null)
            {
                ApplyState();
            }
        }

        private void Update()
        {
            UpdateDetail();
            UpdateHitEffects();

            // Held (a dart battle): stand still; whoever holds it turns it.
            if (IsHeld)
            {
                return;
            }

            // Standing for its reaction to the water (#3609): its way home waits a moment.
            if (m_FlinchLeft > 0f)
            {
                m_FlinchLeft -= Time.deltaTime;
                StepBack(Time.deltaTime);
                if (m_FlinchLeft > 0f && State != VoterState.KnockedOut)
                {
                    return;
                }

                m_FlinchLeft = 0f;
                ApplyState();
            }

            // Staggering after a hit: no walking, voting or fighting meanwhile - the fight's
            // rhythm simply waits (#3496). Then on with the reaction.
            if (m_StaggerLeft > 0f && State != VoterState.KnockedOut)
            {
                m_StaggerLeft -= Time.deltaTime;
                if (m_StaggerLeft > 0f)
                {
                    return;
                }

                ApplyState();
            }

            if (State == VoterState.KnockedOut)
            {
                m_KnockedOutFor += Time.deltaTime;
                if (m_KnockedOutFor >= KnockOutSeconds)
                {
                    // Up again and out of here, fast.
                    Flee();
                }

                return;
            }

            if (State == VoterState.Voting)
            {
                TurnToFacing();
                UpdateVoting();
                return;
            }

            if (State == VoterState.Fighting)
            {
                UpdateFight();
                return;
            }

            if (!m_HasDestination)
            {
                if (State == VoterState.Waiting)
                {
                    TurnToFacing();
                }

                return;
            }

            if (!VoterStateMachine.IsMoving(State) || !m_Agent.isOnNavMesh)
            {
                return;
            }

            // Turn first, then walk: a voter whose way lies behind it hardly moves until it
            // faces it, instead of walking backwards while the agent turns it (#3494).
            m_Agent.speed = VoterStateMachine.SpeedFor(State, m_WalkSpeed, m_FleeSpeed * m_FleeSpeedFactor)
                * TurnSpeedFactor(transform.forward, m_Agent.desiredVelocity);

            // Round something it was stuck at (#3587): getting to the detour is no arriving.
            if (m_WallGuard != null && m_WallGuard.IsDetouring)
            {
                return;
            }

            // On the walkway: aim for the next waypoint as soon as this one is close.
            if (m_WaypointIndex < m_Waypoints.Count)
            {
                if (VoterRoute.Flat(transform.position, m_Waypoints[m_WaypointIndex]) <= WaypointReach
                    || HasArrived(m_Agent.pathPending, m_Agent.remainingDistance, m_Agent.stoppingDistance))
                {
                    m_WaypointIndex++;
                    SetNextDestination();
                }

                return;
            }

            if (!HasArrived(m_Agent.pathPending, m_Agent.remainingDistance, m_Agent.stoppingDistance))
            {
                return;
            }

            m_HasDestination = false;
            m_Agent.updateRotation = false;
            if (m_Agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                Debug.LogWarning($"{name}: target not reachable, stopped at the closest point.", this);
            }

            if (VoterStateMachine.IsHeadingOut(State))
            {
                Left?.Invoke(this);
                Destroy(gameObject);
            }
            else
            {
                OnArrived();
            }
        }

        private void LateUpdate()
        {
            UpdateAvoidance();

            // Voters stand upright. Should anything ever tilt one, say so once and stand it up again.
            Vector3 euler = transform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(euler.x, 0f)) > 0.5f || Mathf.Abs(Mathf.DeltaAngle(euler.z, 0f)) > 0.5f)
            {
                if (!m_ReportedTilt)
                {
                    m_ReportedTilt = true;
                    Debug.LogWarning($"{name} was tilted ({euler.x:0.0}, {euler.z:0.0}) in {State}; set upright.", this);
                }

                transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Scales the generated look (the "Visual" child) from kit size to human size and
        /// returns the body's width and height (m), headwear not included. Also used by the
        /// figures standing about outside (Bystander, #3554), so they are as big as voters.
        /// The height follows the genome (VoterBodySize.SizeFor); only a look taller than
        /// MaxHeight with its hat or hair shrinks (#3630, VoterHeightTests).
        /// </summary>
        public static Vector2 FitBody(Transform root, CharacterAppearance appearance, CharacterPartCatalog catalog,
            VoterBodySize size)
        {
            Vector2 body = size.SizeFor(appearance.Genome.BodyScale, catalog.WidthRange, catalog.HeightRange);
            Transform visual = root.Find("Visual");
            if (visual == null)
            {
                return body;
            }

            Vector2 kit = VoterBodySize.KitSize;
            if (appearance.Genome.Human.Enabled)
            {
                // A human look stands on its legs (#3494): the whole figure is taller than the kit capsule.
                kit.y += appearance.Genome.Human.LegLift;
            }

            visual.localScale = new Vector3(body.x / kit.x, body.y / kit.y, body.x / kit.x);

            // Headwear sticks out on top: measure the whole look and shrink it evenly if needed.
            float top = 0f;
            foreach (Renderer part in visual.GetComponentsInChildren<Renderer>())
            {
                top = Mathf.Max(top, TopOf(part, appearance, visual) - root.position.y);
            }

            float fit = size.FitFactor(top, body.y);
            visual.localScale *= fit;
            return body * fit;
        }

        /// <summary>
        /// How high (world y) <paramref name="part"/> of a look reaches: the skinned body of a
        /// human look by its head and hair (CharacterAppearance.BodyTop, #3630) - its bounds are
        /// the box the animation swings in, the face's effects folded away above the head
        /// included, and every voter came out as one too tall and was shrunk to the same size -
        /// anything else (hats, costumes, glasses) by its bounds.
        /// </summary>
        private static float TopOf(Renderer part, CharacterAppearance appearance, Transform visual)
        {
            if (part is SkinnedMeshRenderer && appearance.BodyTop > 0f)
            {
                return visual.TransformPoint(new Vector3(0f, appearance.BodyTop, 0f)).y;
            }

            return part.bounds.max.y;
        }

        /// <summary>
        /// Standing, the most important for the others' avoidance; on its way, its own priority
        /// (#3587, VoterAvoidance) - so nobody walking past shoves a voter out of its place.
        /// </summary>
        private void UpdateAvoidance()
        {
            if (m_Agent == null || !m_Agent.enabled)
            {
                return;
            }

            bool standing = VoterAvoidance.IsStanding(IsWalking, m_Agent.isOnNavMesh && m_Agent.isStopped);
            int priority = VoterAvoidance.PriorityFor(standing, m_WalkingPriority);
            if (m_Agent.avoidancePriority != priority)
            {
                m_Agent.avoidancePriority = priority;
            }
        }

        private static Quaternion Upright(Quaternion rotation)
        {
            Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            return forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
        }

        /// <summary>The whole way out: the route's exit walkway, then the way home along the sidewalk.</summary>
        private IReadOnlyList<Vector3> ExitWalkway => VoterRoute.Join(Route != null ? Route.ExitWalkway : null, m_WayHome);

        /// <summary>
        /// The way out to <paramref name="door"/>. Going home along the sidewalk (#3563) the door
        /// is its last point too, so a voter still on its way in along the sidewalk (sent out at
        /// closing time) joins it there and just turns back, instead of first walking to the gate.
        /// </summary>
        private IReadOnlyList<Vector3> WayOut(Vector3 door)
        {
            if (m_WayHome == null)
            {
                return ExitWalkway;
            }

            List<Vector3> way = VoterRoute.Join(ExitWalkway, null);
            way.Add(door);
            return way;
        }

        private static bool Sample(Vector3 position, out Vector3 onMesh)
        {
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, TargetSampleRadius, NavMesh.AllAreas))
            {
                onMesh = hit.position;
                return true;
            }

            onMesh = position;
            return false;
        }

        private bool MoveTo(VoterState state, Vector3 target, IReadOnlyList<Vector3> via, Quaternion? facing)
        {
            if (State != state && !VoterStateMachine.CanChange(State, state))
            {
                return false;
            }

            if (!Sample(target, out Vector3 onMesh))
            {
                Debug.LogWarning($"{name}: no NavMesh near {target}.", this);
                return false;
            }

            m_Target = onMesh;
            m_Waypoints.Clear();
            if (via != null && via.Count > 0)
            {
                for (int i = VoterRoute.StartIndex(transform.position, via); i < via.Count; i++)
                {
                    m_Waypoints.Add(via[i]);
                }
            }

            m_WaypointIndex = 0;
            m_FaceAtTarget = facing.HasValue;
            m_TargetFacing = facing.HasValue ? Upright(facing.Value) : Quaternion.identity;

            m_Machine.TryChange(state);
            ApplyState();
            return SetNextDestination();
        }

        private bool SetNextDestination()
        {
            Vector3 destination = m_WaypointIndex < m_Waypoints.Count ? m_Waypoints[m_WaypointIndex] : m_Target;
            if (m_WaypointIndex < m_Waypoints.Count && Sample(destination, out Vector3 onMesh))
            {
                destination = onMesh;
            }

            m_Agent.updateRotation = true;
            if (m_WallGuard != null)
            {
                m_WallGuard.Goal = m_Target;
            }

            m_HasDestination = m_Agent.isOnNavMesh && m_Agent.SetDestination(destination);
            return m_HasDestination;
        }

        private void SetFacing(Quaternion facing)
        {
            m_FaceAtTarget = true;
            m_TargetFacing = Upright(facing);
        }

        private bool Stop(VoterState state)
        {
            if (!m_Machine.TryChange(state))
            {
                return false;
            }

            m_HasDestination = false;
            m_Waypoints.Clear();
            if (m_Agent.isOnNavMesh)
            {
                m_Agent.ResetPath();
            }

            return true;
        }

        /// <summary>At the end of a move: at the booth of a visit the voter starts voting.</summary>
        private void OnArrived()
        {
            if (m_Booth != null && State == VoterState.WalkingToBooth)
            {
                if (m_Booth.TryOccupy(this))
                {
                    BeginVoting();
                }
                else
                {
                    // The player is in there after all: give up and go home.
                    ReleaseBooth();
                    Leave();
                }
            }

            ReachedDestination?.Invoke(this);
        }

        /// <summary>Turns a standing voter to the facing of its place (queue place, booth).</summary>
        private void TurnToFacing()
        {
            if (!m_FaceAtTarget)
            {
                return;
            }

            m_Agent.updateRotation = false;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, m_TargetFacing, m_Agent.angularSpeed * Time.deltaTime);
        }

        private void UpdateVoting()
        {
            if (m_Booth == null || HasVoted)
            {
                return;
            }

            m_VotedSeconds += Time.deltaTime;
            if (m_VotedSeconds < VoteDuration)
            {
                return;
            }

            if (VoterRules.CountsVote(State, m_VotedSeconds, VoteDuration))
            {
                HasVoted = true;
                if (GameManager.Instance != null)
                {
                    // One ballot for every voter, more for one of the opponent's smugglers whose
                    // bundle nobody took off him (#3581). Spoiled or not is decided right here (#3620).
                    GameManager.Instance.CastBallots(Party, Mathf.Max(1, Ballots));
                }

                Voted?.Invoke(this, Party);
            }

            // Out of the booth and home - unless whoever heard the vote has already sent him
            // somewhere else (a complice off to the mirror, #3601).
            if (LeavesAfterVote(State))
            {
                Leave();
            }
        }

        /// <summary>
        /// Whether a voter in <paramref name="state"/> right after his vote walks out: only if he
        /// still stands in the booth - a role that heard the vote may have sent him on (#3601).
        /// </summary>
        public static bool LeavesAfterVote(VoterState state)
        {
            return state == VoterState.Voting;
        }

        private void ReleaseBooth()
        {
            if (m_Booth != null)
            {
                m_Booth.Release(this);
                m_Booth = null;
            }
        }

        private void OnStateChanged(VoterState previous, VoterState current)
        {
            m_State = current;

            if (current == VoterState.KnockedOut)
            {
                SetDown(true);

                // Going down is heard: a guard nearby turns to look (#3577).
                GameNoise.Make(transform.position + Vector3.up * 0.5f, GameNoise.Fall);
            }
            else if (previous == VoterState.KnockedOut)
            {
                SetDown(false);
            }

            if (previous == VoterState.Fighting)
            {
                EndFightEffects(current == VoterState.KnockedOut);
            }

            // Knocked out, fleeing, queueing or on the way out: the booth is free again at once.
            // A fighting voter keeps it until the fight is over.
            if (current != VoterState.WalkingToBooth && current != VoterState.Voting && current != VoterState.Fighting)
            {
                ReleaseBooth();
            }

            // Working on the ballot while in the booth (#3496).
            if (Actions != null)
            {
                Actions.SetVoting(current == VoterState.Voting);
            }

            ApplyState();
            StateChanged?.Invoke(this, previous, current);
        }

        /// <summary>The flash (a red tint on every part) and the push back of a hit.</summary>
        private void UpdateHitEffects()
        {
            if (m_FlashLeft > 0f)
            {
                m_FlashLeft -= Time.deltaTime;
                SetFlash(m_FlashLeft > 0f);
            }

            if (m_KnockbackLeft > 0f)
            {
                float step = Mathf.Min(m_KnockbackLeft, Time.deltaTime);
                m_KnockbackLeft -= step;
                Vector3 offset = m_KnockbackDirection * (m_KnockbackSpeed * step);
                if (m_Agent.enabled && m_Agent.isOnNavMesh)
                {
                    // Move keeps the voter on the NavMesh, so a hit never pushes it into a wall.
                    m_Agent.Move(offset);
                }
            }
            else if (m_StaggerLeft > 0f && State != VoterState.KnockedOut && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                // The stumbling steps: slower and slower in the direction of the hit (#3496).
                m_Agent.Move(m_KnockbackDirection * StumbleStep(m_StaggerLeft, Time.deltaTime));
            }
        }

        private void SetFlash(bool on)
        {
            m_FlashBlock ??= new MaterialPropertyBlock();
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                if (on)
                {
                    part.GetPropertyBlock(m_FlashBlock);
                    m_FlashBlock.SetColor(BaseColorId, FlashColor);
                    part.SetPropertyBlock(m_FlashBlock);
                }
                else
                {
                    part.SetPropertyBlock(null);
                }
            }
        }

        /// <summary>
        /// Far from the player and seen by no camera (#3563): the face and the pose run every few
        /// frames, the animator not at all. Far from the player it casts no shadow either.
        /// </summary>
        private void UpdateDetail()
        {
            if (!m_HasLooks && Appearance != null)
            {
                m_HasLooks = true;
                Transform visual = Appearance.transform.Find("Visual");
                if (visual != null)
                {
                    m_Face = visual.GetComponent<CharacterFace>();
                    m_Emote = visual.GetComponent<HumanEmote>();
                    m_Body = visual.GetComponentInChildren<SkinnedMeshRenderer>();
                    m_Animator = visual.GetComponent<Animator>();
                    m_Culling = m_Animator != null ? m_Animator.cullingMode : AnimatorCullingMode.CullUpdateTransforms;
                    m_Parts = visual.GetComponentsInChildren<Renderer>(true);
                    m_PartShadows = new UnityEngine.Rendering.ShadowCastingMode[m_Parts.Length];
                    for (int i = 0; i < m_Parts.Length; i++)
                    {
                        m_PartShadows[i] = m_Parts[i].shadowCastingMode;
                    }
                }
            }

            GameManager manager = GameManager.Instance;
            Transform player = manager != null && manager.Player != null ? manager.Player.transform : null;
            float distance = player != null ? VoterRoute.Flat(transform.position, player.position) : 0f;
            bool castsShadow = VoterRules.CastsShadow(distance);
            if (castsShadow != m_CastsShadow && m_Parts != null)
            {
                m_CastsShadow = castsShadow;
                for (int i = 0; i < m_Parts.Length; i++)
                {
                    if (m_Parts[i] != null)
                    {
                        m_Parts[i].shadowCastingMode = castsShadow ? m_PartShadows[i] : UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }

            // Rendered for a camera - and not just its shadow (CameraViews).
            bool seen = m_Body == null || (m_Body.isVisible && CameraViews.AnySees(m_Body.bounds));
            int every = VoterRules.UpdateEvery(distance, seen);
            if (every == UpdateEvery)
            {
                return;
            }

            UpdateEvery = every;
            if (m_Face != null)
            {
                m_Face.UpdateEvery = every;
            }

            if (m_Emote != null)
            {
                m_Emote.UpdateEvery = every;
            }

            // Nobody sees it: the animator stops altogether and goes on where it stopped as soon
            // as it comes close or into view - the walk carries on, the agent moves it all along.
            if (m_Animator != null)
            {
                m_Animator.cullingMode = every > 1 ? AnimatorCullingMode.CullCompletely : m_Culling;
            }
        }

        /// <summary>Lays the look on its back (knocked out) or stands it up again. The root stays upright.</summary>
        private void SetLying(bool lying)
        {
            Transform visual = Appearance != null ? Appearance.transform.Find("Visual") : null;
            if (visual != null)
            {
                visual.localRotation = lying ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                visual.localPosition = lying ? new Vector3(0f, Size.x * 0.5f, 0f) : Vector3.zero;
            }
        }

        /// <summary>
        /// Knocked out: lies on the floor without any collision - the hit capsule and the agent
        /// are off, so the player and the other voters walk over the body and the bat reaches
        /// whoever stands behind it. Up again: capsule and agent as before.
        /// </summary>
        private void SetDown(bool down)
        {
            if (m_Agent == null)
            {
                return;
            }

            TryGetComponent(out CapsuleCollider capsule);
            if (down)
            {
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.ResetPath();
                }

                m_Agent.enabled = false;
                if (capsule != null)
                {
                    capsule.enabled = false;
                }

                m_KnockedOutFor = 0f;
                m_KnockbackLeft = 0f;
                m_StaggerLeft = 0f;

                // A humanoid voter falls as a ragdoll in the direction of the hit (#3495); a
                // look without skeleton tips over as before.
                m_Ragdoll = HumanRagdoll.Ensure(Appearance);
                if (m_Ragdoll != null)
                {
                    m_Ragdoll.Fall(m_KnockbackDirection * KnockOutPush + Vector3.up * KnockOutLift, CollidersToIgnore());
                }
                else
                {
                    SetLying(true);
                }
            }
            else
            {
                if (m_Ragdoll != null && m_Ragdoll.IsDown)
                {
                    // The root moves under the lying hips, the body blends back to standing.
                    m_Ragdoll.Recover(StandUpSeconds);
                }
                else
                {
                    SetLying(false);
                }

                if (capsule != null)
                {
                    capsule.enabled = true;
                }

                Vector3 standAt = transform.position;
                if (NavMesh.SamplePosition(standAt, out NavMeshHit onMesh, 1f, NavMesh.AllAreas))
                {
                    standAt = onMesh.position;
                }

                m_Agent.enabled = true;
                m_Agent.Warp(standAt);
            }
        }

        /// <summary>Hit, voting and holding the bat (or a blaster) of the humanoid look (#3496); null for a look without skeleton.</summary>
        public HumanActions Actions
        {
            get
            {
                if (m_Actions == null && Appearance != null)
                {
                    m_Actions = Appearance.GetComponentInChildren<HumanActions>();
                }

                return m_Actions;
            }
        }

        /// <summary>What a fallen voter's ragdoll passes through: the player and every other voter (#3495).</summary>
        private List<Collider> CollidersToIgnore()
        {
            var colliders = new List<Collider>();
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.Player != null)
            {
                colliders.AddRange(manager.Player.GetComponentsInChildren<Collider>(true));
            }

            foreach (VoterNpc voter in s_Active)
            {
                if (voter != this && voter.TryGetComponent(out CapsuleCollider capsule))
                {
                    colliders.Add(capsule);
                }
            }

            return colliders;
        }

        private static PoliticalShift.Health.PlayerHealth FindPlayerHealth()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Player == null)
            {
                return null;
            }

            manager.Player.TryGetComponent(out PoliticalShift.Health.PlayerHealth health);
            return health;
        }

        /// <summary>One frame of the fight: go for the player, face them, wind up and strike, give up.</summary>
        private void UpdateFight()
        {
            if (m_Fight == null || m_FightTarget == null)
            {
                ResumeAfterFight();
                return;
            }

            Vector3 player = m_FightTarget.transform.position;
            float distance = VoterRoute.Flat(transform.position, player);
            bool inReach = distance <= FightSettings.Reach;

            FightEvent fightEvent = m_Fight.Tick(Time.deltaTime, inReach, m_FightTarget.CanBeHit, m_FightTarget.IsKnockedOut);
            switch (fightEvent)
            {
                case FightEvent.WindUp:
                    if (m_FightsWithFists)
                    {
                        // The punch's own pull-back is the wind-up; it lands about at the strike.
                        PlayFightPunch();
                    }
                    else
                    {
                        m_Bat.WindUp(m_Fight.WindUpSeconds);
                    }

                    break;
                case FightEvent.Strike:
                    if (!m_FightsWithFists)
                    {
                        m_Bat.Strike();
                    }

                    if (VoterFight.StrikeLands(distance, FightSettings.Reach, m_FightTarget.CanBeHit))
                    {
                        m_FightTarget.TakeHit();
                    }

                    break;
                case FightEvent.PlayerDown:
                case FightEvent.Escaped:
                    ResumeAfterFight();
                    return;
            }

            if (!m_Agent.isOnNavMesh)
            {
                return;
            }

            // Close enough: stand and face the player; otherwise go after them (a new path now and then)
            // - to a point in front of the player, not into them.
            float stopAt = FightSettings.Reach * FightStopShare;
            bool close = distance <= stopAt + 0.15f;
            if (close)
            {
                if (m_Agent.hasPath)
                {
                    m_Agent.ResetPath();
                }

                m_Agent.updateRotation = false;
                Vector3 toPlayer = Vector3.ProjectOnPlane(player - transform.position, Vector3.up);
                if (toPlayer.sqrMagnitude > 1e-4f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(toPlayer, Vector3.up), m_Agent.angularSpeed * Time.deltaTime);
                }

                return;
            }

            m_Agent.updateRotation = true;
            m_RepathIn -= Time.deltaTime;
            if (m_RepathIn <= 0f || !m_Agent.hasPath)
            {
                m_RepathIn = ChaseRepathSeconds;
                Vector3 away = Vector3.ProjectOnPlane(transform.position - player, Vector3.up);
                Vector3 inFront = player + (away.sqrMagnitude > 1e-4f ? away.normalized * stopAt : Vector3.zero);
                if (Sample(inFront, out Vector3 onMesh))
                {
                    if (m_WallGuard != null)
                    {
                        m_WallGuard.Goal = null;
                    }

                    m_Agent.SetDestination(onMesh);
                }
            }
        }

        /// <summary>The fight is over (not knocked out): back to the queue place, the booth or out.</summary>
        private void ResumeAfterFight()
        {
            if (HasVoted)
            {
                Leave();
                return;
            }

            if (m_ResumeInQueue && MoveTo(VoterState.Waiting, m_ResumePlace, null, m_ResumeFacing))
            {
                return;
            }

            if (m_Booth != null && MoveTo(VoterState.WalkingToBooth, m_Booth.VoterStandPosition,
                    Route != null ? Route.QueueToVoting : null, m_Booth.VoterStandRotation))
            {
                return;
            }

            Leave();
        }

        /// <summary>A jab or a cross by turns on the upper body - the voter's fist fight (#3556).</summary>
        private void PlayFightPunch()
        {
            HumanActions actions = Actions;
            if (actions == null)
            {
                return;
            }

            m_FightPunchCross = !m_FightPunchCross;
            actions.PlayAction(m_FightPunchCross ? HumanActions.PunchCrossState : HumanActions.PunchJabState,
                m_FightPunchCross ? PunchCrossSeconds : PunchJabSeconds);
        }

        /// <summary>Leaving the fighting state: bat away (dropped when knocked out), normal moves again.</summary>
        private void EndFightEffects(bool knockedOut)
        {
            m_FightsWithFists = false;
            m_Fight = null;
            m_FightTarget = null;
            m_ResumeInQueue = false;
            if (Actions != null)
            {
                Actions.HoldWithBothHands(null);
            }

            if (m_Bat != null)
            {
                if (knockedOut)
                {
                    m_Bat.Drop();
                }
                else
                {
                    m_Bat.PutAway();
                }
            }

        }

        private void ApplyState()
        {
            if (m_Agent == null || !m_Agent.enabled)
            {
                return;
            }

            bool fighting = State == VoterState.Fighting;
            m_Agent.speed = fighting ? FightSettings.ChaseSpeed : VoterStateMachine.SpeedFor(State, m_WalkSpeed, m_FleeSpeed * m_FleeSpeedFactor);
            if (m_Agent.isOnNavMesh)
            {
                // Fighting the voter steers the agent itself (UpdateFight); held it stands still,
                // and while it flinches at the water (#3609).
                m_Agent.isStopped = IsHeld || m_FlinchLeft > 0f || (!VoterStateMachine.IsMoving(State) && !fighting);
            }
        }

        #endregion
    }
}
