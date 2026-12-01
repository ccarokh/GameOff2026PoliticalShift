using System.Collections.Generic;
using PoliticalShift.Automation;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * A poll worker in the counting room. He sits at his table; when a box has waited on a
     * delivery platform longer than CountingSettings.HelperPatience, he fetches it
     * (CountingCentre.TryClaimWaitingUrn), counts it at his table (HelperCountSeconds), writes
     * the record (CountingCentre.CloseByHelper) and hands it in at the collection bin
     * (CountingCentre.SubmitByHelper). A box the player took away first: he goes back
     * empty-handed - he only ever takes boxes nobody is working on.
     *
     * What he writes depends on the role the night gave him (HelperRoles, #3543) - the same
     * figures, no new ones: honest, bought by the player, or the opponent's forger. The role is
     * the only difference in his behaviour; the walking, the waiting and the timing are the
     * same for all three, so nothing about the room's rhythm gives him away.
     *
     * Two things can take him off the table for the rest of the election (IsOut): the player
     * reporting him (HelperReport - the station he adds to himself on Awake), or, if he is the
     * player's own man at the loud level, the supervisor looking in while he is rewriting a box
     * and nobody warned him (#3582).
     *
     * That second one used to be a chance rolled when he closed a box, out of the player's
     * suspicion. It is now a visible moment: the supervisor walks over, the last
     * CountingSettings.WarnSeconds of his approach put a red "!" over this figure's head, and
     * [G] from anywhere in the room (WarnKey) makes him put his pen down until the room is
     * quiet again (Warn, IsPaused). Unwarned, the catch is certain. Doing nothing is exactly
     * what the old roll did on average - the warning is the new thing, and it is paid for in
     * counting time, not in boxes.
     *
     * He walks along fixed points (m_ToPlatforms, m_ToBin: from his seat out into the aisle),
     * not over the NavMesh - his collider carves it.
     *
     * He is animated like the voters (#3556): the humanoid avatar with idle and walk, and he
     * reaches for the box at the platform, at his table and at the bin (PickUp_Table). He
     * carries it in both hands in front of his belly (#3564, CarryRules), and while he counts
     * it both hands work on the table top (#3564, CountingHandRules).
     */
    public class CountingHelper : MonoBehaviour
    {
        private enum State { Idle, ToPlatform, BackWithBox, Counting, ToBin, BackHome, Waiting, Leaving }

        [Tooltip("Where he sits. Empty = where he stands at the start.")]
        [SerializeField]
        private Transform m_Seat;

        [Tooltip("Where the box stands while he counts it.")]
        [SerializeField]
        private Transform m_DeskSpot;

        [Tooltip("The points from the seat to the delivery platforms (without the platform's stand point).")]
        [SerializeField]
        private Transform[] m_ToPlatforms = new Transform[0];

        [Tooltip("The points from the seat to the collection bin (without the bin's stand point).")]
        [SerializeField]
        private Transform[] m_ToBin = new Transform[0];

        private readonly List<Vector3> m_Path = new();
        private CountingCentre m_Centre;
        private State m_State = State.Idle;
        private Urn m_Urn;
        private DeliveryPlatform m_Platform;
        private Vector3 m_SeatPosition;
        private Quaternion m_SeatRotation;
        private float m_Timer;
        private float m_Think;
        private GameObject m_Pen;
        private bool m_Dressed;

        /// <summary>The sign over his head and his nerves (#3582, #3580). He has no mood of his own, so it writes his face itself.</summary>
        private CharacterTell m_Tell;

        /// <summary>The player warned him during this visit of the supervisor.</summary>
        private bool m_Warned;

        /// <summary>The supervisor was already out when he sat down, so he has not started yet.</summary>
        private bool m_Holding;

        /// <summary>0 to 1 while he counts a box, else 0 (for a progress hint).</summary>
        public float CountProgress => m_State == State.Counting && m_Centre != null ? 1f - Mathf.Clamp01(m_Timer / m_Centre.Settings.HelperCountSeconds) : 0f;

        public Urn CurrentUrn => m_Urn;

        private const float PickUpSeconds = 0.8f;

        // The box is carried a little smaller than it stands (as before), the hands this far
        // outside its sides, the arms stretched to this share of their length, the box this far
        // into the round of the belly.
        private const float CarryScale = 0.85f;
        private const float GripOut = 0.03f;
        private const float CarryReach = 0.95f;
        private const float BellyTuck = 0.07f;
        private static readonly Quaternion CarryTurn = Quaternion.Euler(0f, 180f, 0f);

        private Transform m_RightGrip;
        private Transform m_LeftGrip;

        // His table while he counts (#3564): the top's height and a point on its near edge
        // (world), where he stands to work, his shoulders and reach (his own space).
        private bool m_Working;
        private float m_TableTop;
        private Vector3 m_TableEdge;
        private Vector3 m_WorkPosition;
        private Vector3 m_RightShoulder;
        private Vector3 m_LeftShoulder;
        private float m_Reach;
        private float m_WorkTime;

        private HumanActions m_Actions;

        // Sitting at the table (#3668): on his chair while idle and while counting, up to fetch and hand in a box.
        private bool m_Sitting;
        private bool m_SatOnce;
        private Vector3? m_SitRoot;
        private Vector3 m_BlendFrom;
        private Vector3 m_BlendTo;
        private float m_BlendLeft;
        private bool m_WorkPending;
        private bool m_CarryPending;
        private float m_SeatedFor;

        /// <summary>Whose man he is tonight (#3543). Rolled once a night by the CountingCentre.</summary>
        public HelperRole Role { get; private set; } = HelperRole.Honest;

        /// <summary>He counts a box at his table right now.</summary>
        public bool IsCounting => m_State == State.Counting && m_Urn != null;

        /// <summary>He sits at his table with nothing to do.</summary>
        public bool IsIdle => m_State == State.Idle && m_Urn == null;

        /// <summary>Where the box he is after or working on is (#3589); null if he has none.</summary>
        public UrnPlace? BoxPlace => m_Urn != null ? m_Urn.Place : null;

        /// <summary>The night's work is done and he is on his way home (#3589, HelperFarewell): nothing here moves him any more.</summary>
        public bool IsLeaving => m_State == State.Leaving;

        /// <summary>
        /// Without a box and free to take one (#3589): at his table, or on his way back to it.
        /// Not when he is out.
        /// </summary>
        public bool IsFree => !IsOut && IsDone;

        /// <summary>No box of his and at (or on his way to) his seat: nothing to do there for now.</summary>
        private bool IsDone => m_Urn == null && (m_State is State.Idle or State.BackHome);

        /// <summary>
        /// Nothing to do at his table and not just sitting down: he can get up and go to the middle
        /// of the room. Also when he is off the table (#3589): a caught one doesn't stay at his empty desk.
        /// </summary>
        public bool CanStepOut => IsDone && !Blending;

        /// <summary>
        /// He sits at his table, counting or waiting there for a box (#3682): the only time the
        /// player can report him. Not while he sits down or gets up, walks, waits in the middle or chats.
        /// </summary>
        public bool IsSeatedAtTable => m_Sitting && !Blending && m_State is (State.Idle or State.Counting);

        /// <summary>Done for now, he stands in the middle of the room or walks there or back (#3589): HelperFarewell walks him.</summary>
        public bool IsWaiting => m_State == State.Waiting;

        /// <summary>He is sitting down or getting up (#3668): nothing should walk him yet.</summary>
        public bool IsGettingUp => Blending;

        /// <summary>
        /// Nothing left for him to count (#3589): he gets up (or stops on his way back to his
        /// seat) and leaves the walking to HelperFarewell, which takes him to the middle of the room.
        /// </summary>
        public void StepOut()
        {
            if (!CanStepOut)
            {
                return;
            }

            m_Path.Clear();
            StandUp(false);
            m_State = State.Waiting;
        }

        /// <summary>
        /// A box for him after all (#3589): HelperFarewell has walked him back into the aisle by
        /// his table; from there he goes to his seat and sits down, as he does coming from the bin.
        /// </summary>
        public void BackToSeat()
        {
            if (m_State != State.Waiting)
            {
                return;
            }

            SetPath(null, m_SeatPosition, false);
            m_State = State.BackHome;
        }

        /// <summary>The first point out of his seat into the aisle (#3589).</summary>
        public Vector3 AisleExit => m_ToPlatforms.Length > 0 && m_ToPlatforms[0] != null ? m_ToPlatforms[0].position : m_SeatPosition;

        /// <summary>Where he sits.</summary>
        public Vector3 SeatPosition => m_SeatPosition;

        /// <summary>His upper-body actions (talking, a glance at the watch), null before his avatar is built.</summary>
        public HumanActions Actions => m_Actions;

        /// <summary>
        /// The last box is counted (#3589): he gets up and leaves the work to the farewell -
        /// from now on HelperFarewell walks and turns him.
        /// </summary>
        public void BeginFarewell()
        {
            EndWork();
            m_WorkPending = false;
            StandUp(true); // the farewell walks him from where he stands

            // A box he was after that the player has now is not his any more (#3589).
            if (m_Urn != null && !FarewellRules.IsOpenForHelpers(m_Urn.Place))
            {
                m_Urn = null;
                m_Platform = null;
            }

            m_State = State.Leaving;
        }

        /// <summary>
        /// He is forging for the opponent at this very moment - the pen is in his hand. The
        /// only state in which reporting him (HelperReport) is a hit: a forger who is walking
        /// is doing nothing wrong yet, and reporting him then is a wrong report like any other.
        /// </summary>
        public bool IsForgingNow => Role == HelperRole.Forger && IsCounting;

        /// <summary>
        /// The opponent's forger wears his yellow "?" right now (#3691: the moment the forger card
        /// explains it - the same rule as the sign itself, ShowTell).
        /// </summary>
        public bool ShowsForgerSign => Role == HelperRole.Forger && m_Centre != null
                                       && WarnRules.ShowsForgerSign(IsCounting, CountProgress, m_Centre.Settings.ForgerTellShare);

        #region Warning and the catch at the door (#3582)

        /// <summary>
        /// He is the kind of poll worker the supervisor can catch at the door: the player's own
        /// man, and only at the loud level that rewrites a box (WarnRules.CanBeCaught). The quiet
        /// level 1 is never caught and never shows a sign - a couple of opponent ballots on the
        /// invalid pile is within the normal.
        /// </summary>
        public bool Fakes => m_Centre != null && WarnRules.CanBeCaught(Role, m_Centre.BoughtHelperLevel);

        /// <summary>
        /// He is rewriting a box at this very moment. False while he is holding back (he had not
        /// started when the supervisor set off, so he waits) - there is nothing to catch then.
        /// </summary>
        public bool IsFakingNow => Fakes && IsCounting && !m_Holding;

        /// <summary>The player warned him during this visit of the supervisor: he puts the pen down.</summary>
        public bool IsWarned => m_Warned;

        /// <summary>
        /// He is not working on the box in front of him: either warned, or waiting because the
        /// supervisor was already out when he sat down. Either way the counting clock stands
        /// still, which is what a warning costs - time, not the box.
        /// </summary>
        public bool IsPaused => m_Warned || m_Holding;

        /// <summary>
        /// The player warned him (WarnKey). He stops writing until the supervisor has left the
        /// door and finishes the box afterwards - so the box stays his and the warning is paid
        /// for in throughput.
        /// </summary>
        public void Warn()
        {
            m_Warned = true;
        }

        /// <summary>
        /// The supervisor is back in his room: whoever was warned or waiting gets back to work.
        /// Called by the CountingCentre for every poll worker at once, so the room starts up
        /// again together.
        /// </summary>
        public void SupervisorGone()
        {
            m_Warned = false;
            m_Holding = false;
        }

        #endregion

        /// <summary>
        /// Off the table for the rest of the election: caught over his own record, or reported
        /// by the player. He keeps his seat and stops taking boxes.
        /// </summary>
        public bool IsOut { get; private set; }

        /// <summary>The player has already reported him this election - right or wrong.</summary>
        public bool IsReported { get; private set; }

        private void Awake()
        {
            m_SeatPosition = m_Seat != null ? m_Seat.position : transform.position;
            m_SeatRotation = m_Seat != null ? m_Seat.rotation : transform.rotation;

            // His own figure is the station: the player looks at the man, not at a marker next
            // to him, and the collider that carves the NavMesh is the one the ray hits.
            gameObject.AddComponent<HelperReport>().Bind(this);

            // He has no mood of his own, so the tell writes his face itself (#3580) - the way
            // GuardSight does it for the guard.
            m_Tell = gameObject.AddComponent<CharacterTell>();
            m_Tell.WritesFace = true;
        }

        private void Start()
        {
            // The helper's look (HelperShirt) has no avatar of its own: give him one, so he
            // stands, walks and handles the boxes like the voters (#3556).
            if (TryGetComponent(out CharacterAppearance appearance))
            {
                Transform visual = transform.Find("Visual");
                if (visual != null && !visual.TryGetComponent(out Animator _))
                {
                    appearance.BuildAvatar();
                }

                m_Actions = visual != null ? visual.GetComponent<HumanActions>() : null;
            }
        }

        /// <summary>He reaches for the box (or puts it down) - PickUp_Table on his upper body.</summary>
        private void PlayPickUp()
        {
            m_Actions?.PlayAction(HumanActions.PickUpState, PickUpSeconds, 0.1f);
        }

        public void BeginNight(CountingCentre centre, HelperRole role)
        {
            m_Centre = centre;
            Role = role;
            EndWork();
            IsOut = false;
            IsReported = false;
            m_State = State.Idle;
            m_Think = Random.Range(0f, 1.5f);
            m_Warned = false;
            m_Holding = false;
            m_Tell?.Clear();
        }

        /// <summary>
        /// The marker of the role, once per level: the player's party markers for a bought one,
        /// the pen for the forger (HelperLook). Nothing for an honest one.
        ///
        /// Tried from Update, not from BeginNight: the counting centre runs its Start before
        /// everybody else (DefaultExecutionOrder), so a night that is already open when the
        /// level loads would dress a figure whose capsule look has not been built yet - and the
        /// markers need its bones.
        /// </summary>
        private void Dress()
        {
            if (m_Dressed || Role == HelperRole.Honest)
            {
                m_Dressed = true;
                return;
            }

            GameManager manager = GameManager.Instance;
            if (manager == null || !HelperLook.IsBuilt(this))
            {
                return;
            }

            m_Dressed = true;
            if (Role == HelperRole.Bought)
            {
                HelperLook.ShowBought(this, manager.PlayerParty);
            }
            else
            {
                m_Pen = HelperLook.MakePen(this);
            }
        }

        /// <summary>
        /// He is out for the rest of the election (caught over his record, or reported). A box
        /// he still carries is handed in as usual - the record on it has been corrected already.
        /// </summary>
        public void TakeOffTheTable()
        {
            IsOut = true;
        }

        /// <summary>The player reported him - once per election, whatever came of it.</summary>
        public void MarkReported()
        {
            IsReported = true;
        }

        /// <summary>
        /// Reported for nothing (#3641): he looks annoyed for as long as a voter does
        /// (VoterMood.AnnoyedSeconds) - only the face, he goes on counting at his table.
        /// </summary>
        public void Annoy()
        {
            m_Tell?.React(Expression.Annoyed, Voters.VoterMood.AnnoyedSeconds);
        }

        /// <summary>
        /// The box on his desk is taken off him (the player reported him while he was forging):
        /// it is no longer his, and he goes back to his seat. Null if he has none.
        /// </summary>
        public Urn GiveUpUrn()
        {
            Urn urn = m_Urn;
            if (urn == null)
            {
                return null;
            }

            m_Urn = null;
            m_Platform = null;
            EndWork();
            m_WorkPending = false;

            // Sitting, he stays on his chair (#3668); otherwise the step back to his seat, then idle.
            if (m_Sitting)
            {
                m_State = State.Idle;
                m_Think = 1f;
                return urn;
            }

            SetPath(null, m_SeatPosition, false);
            m_State = State.BackHome;
            return urn;
        }

        private void Update()
        {
            if (m_Centre == null || !m_Centre.IsNight)
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            if (manager != null && manager.IsElectionOver)
            {
                return;
            }

            float dt = Time.deltaTime;
            Dress();
            ShowPen();
            ShowTell();
            UpdateBlend(dt);
            switch (m_State)
            {
                case State.Idle:
                    // On his chair (#3668): at once the first time (the night begins), else he sits down.
                    if (!m_Sitting && !Blending)
                    {
                        SitDown(!m_SatOnce);
                    }

                    transform.rotation = Quaternion.Slerp(transform.rotation, m_SeatRotation, dt * 6f);
                    m_Think -= dt;
                    if (m_Think <= 0f)
                    {
                        m_Think = 0.5f;

                        // Off the table: he sits there, he just does not count any more.
                        if (!IsOut && !Blending && m_Centre.TryClaimWaitingUrn(out Urn urn, out DeliveryPlatform platform))
                        {
                            StandUp(false);
                            m_Urn = urn;
                            m_Platform = platform;
                            SetPath(m_ToPlatforms, platform.StandPoint.position, false);
                            m_State = State.ToPlatform;
                        }
                    }

                    break;

                case State.ToPlatform:
                    if (Blending)
                    {
                        break; // still getting up
                    }

                    if (!StillMine())
                    {
                        // Somebody else took it: back to the seat.
                        ReturnHome(m_ToPlatforms);
                        break;
                    }

                    if (Walk(dt))
                    {
                        if (m_Platform.TryRemove(m_Urn))
                        {
                            m_Urn.Place = UrnPlace.Helper;
                            PlayPickUp();
                            Carry();
                            m_Centre.ReportHelperTook(m_Urn);
                            SetPath(m_ToPlatforms, m_SeatPosition, true);
                            m_State = State.BackWithBox;
                        }
                        else
                        {
                            ReturnHome(m_ToPlatforms);
                        }
                    }

                    break;

                case State.BackWithBox:
                    if (Walk(dt))
                    {
                        PlayPickUp();
                        PutOnDesk();

                        // He sits down to count (#3668); his hands go to the table once he sits.
                        SitDown(false);
                        m_WorkPending = true;
                        m_SeatedFor = 0f;
                        m_Timer = m_Centre.Settings.HelperCountSeconds;

                        // Nobody starts rewriting a box while the supervisor is already out
                        // (#3582): the player could not answer that one, since the box would
                        // begin after his window. He sits there looking harmless instead and
                        // starts when the room is quiet again (SupervisorGone).
                        m_Holding = WarnRules.HoldsBack(Fakes, m_Centre.IsSupervisorComing);
                        m_State = State.Counting;
                    }

                    break;

                case State.Counting:
                    transform.rotation = Quaternion.Slerp(transform.rotation, m_SeatRotation, dt * 6f);
                    if (m_WorkPending)
                    {
                        m_SeatedFor = Blending ? 0f : m_SeatedFor + dt;
                        if (m_SeatedFor >= HelperSeatRules.SettleSeconds)
                        {
                            m_WorkPending = false;
                            BeginWork();
                        }
                    }

                    Work(dt);

                    // Warned or holding back: the clock stands still, while his hands keep
                    // going over the box - which is how he looks harmless. That is what a
                    // warning costs: the time, not the box (#3582).
                    if (!IsPaused)
                    {
                        m_Timer -= dt;
                    }

                    if (m_Timer <= 0f)
                    {
                        EndWork();
                        PlayPickUp();
                        // The record is written here, not at the bin: this is the moment the
                        // roll of ExposureChance belongs to (once per closed box, #3543).
                        m_Centre.CloseByHelper(this, m_Urn);
                        m_WorkPending = false;
                        StandUp(false);

                        // The box into his arms once he stands: measured on his standing shoulders.
                        m_CarryPending = true;
                        SetPath(m_ToBin, m_Centre.Bin != null ? m_Centre.Bin.StandPoint.position : m_SeatPosition, false);
                        m_State = State.ToBin;
                    }

                    break;

                case State.ToBin:
                    if (Blending)
                    {
                        break; // still getting up
                    }

                    if (m_CarryPending)
                    {
                        m_CarryPending = false;
                        Carry();
                    }

                    if (Walk(dt))
                    {
                        PlayPickUp();
                        Release();
                        m_Centre.SubmitByHelper(this, m_Urn);
                        m_Urn = null;
                        m_Platform = null;
                        ReturnHome(m_ToBin);
                    }

                    break;

                case State.BackHome:
                    if (Walk(dt))
                    {
                        m_State = State.Idle;
                        m_Think = 1f;
                    }

                    break;

                case State.Waiting:
                    // Done for now (#3589): HelperFarewell walks him to the middle of the room or back.
                    break;

                case State.Leaving:
                    // Home time (#3589): HelperFarewell has him now.
                    break;
            }
        }

        /// <summary>
        /// The forger holds his pen only while he is writing in a box's record (#3543). That is
        /// the one window in which reporting him is a hit, so the tell and the chance are the
        /// same thing - and a player who never looks at the tables never sees it.
        /// </summary>
        private void ShowPen()
        {
            if (m_Pen != null && m_Pen.activeSelf != IsForgingNow)
            {
                m_Pen.SetActive(IsForgingNow);
            }
        }

        /// <summary>
        /// The sign over his head and his nerves (#3582), worked out fresh every frame because
        /// both of them hang on where the supervisor is:
        ///
        /// - The player's own man at the loud level wears the red "!" while the supervisor is
        ///   within WarnSeconds of the door and nobody has warned him yet. [G] then saves him.
        /// - The opponent's forger wears the yellow "?" over the end of every box he writes
        ///   (ForgerTellShare) - the far tell, inside the window in which reporting him is a
        ///   hit, so it adds no way to be wrong. The pen stays the near tell.
        /// - Both glance about nervously while they are actually rewriting a box.
        ///
        /// The quiet level 1 shows nothing at all, and that is on purpose in both halves: he
        /// cannot be caught, so a sign would be a lie, and a couple of opponent ballots on the
        /// invalid pile is not something he would sweat over.
        /// </summary>
        private void ShowTell()
        {
            if (m_Tell == null)
            {
                return;
            }

            CountingSettings settings = m_Centre.Settings;
            bool inWindow = WarnRules.InWindow(m_Centre.SupervisorArrivesIn, settings.WarnSeconds);
            bool own = WarnRules.ShowsSign(IsFakingNow, m_Warned, inWindow);
            bool forger = ShowsForgerSign;
            bool nervous = IsFakingNow || (Role == HelperRole.Forger && IsCounting);
            m_Tell.Show(WarnRules.SignFor(own, forger), nervous);
        }

        /// <summary>The box he walks to is still on its platform and nobody else has it.</summary>
        private bool StillMine()
        {
            return m_Urn != null && m_Urn.Place == UrnPlace.Platform && m_Urn.Claimed;
        }

        private void ReturnHome(Transform[] route)
        {
            if (m_Urn != null && m_Urn.Place == UrnPlace.Platform)
            {
                m_Urn.Claimed = false;
            }

            m_Urn = null;
            m_Platform = null;
            SetPath(route, m_SeatPosition, true);
            m_State = State.BackHome;
        }

        /// <summary>The route points (reversed: towards the seat), then <paramref name="end"/>.</summary>
        private void SetPath(Transform[] route, Vector3 end, bool reversed)
        {
            m_Path.Clear();
            if (route != null)
            {
                if (reversed)
                {
                    for (int i = route.Length - 1; i >= 0; i--)
                    {
                        if (route[i] != null)
                        {
                            m_Path.Add(route[i].position);
                        }
                    }
                }
                else
                {
                    foreach (Transform point in route)
                    {
                        if (point != null)
                        {
                            m_Path.Add(point.position);
                        }
                    }
                }
            }

            // Already standing at the first point (e.g. coming back from the platform): skip it.
            if (m_Path.Count > 0 && Flat(m_Path[0] - transform.position).sqrMagnitude < 0.04f)
            {
                m_Path.RemoveAt(0);
            }

            m_Path.Add(end);
        }

        private bool Walk(float dt)
        {
            if (m_Path.Count == 0)
            {
                return true;
            }

            Vector3 target = m_Path[0];
            target.y = transform.position.y;
            Vector3 to = target - transform.position;
            float step = m_Centre.Settings.HelperWalkSpeed * dt;
            if (to.magnitude <= step)
            {
                transform.position = target;
                m_Path.RemoveAt(0);
            }
            else
            {
                transform.position += to.normalized * step;
                Vector3 flat = Flat(to);
                if (flat.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), dt * 10f);
                }
            }

            return m_Path.Count == 0;
        }

        /// <summary>
        /// Takes the box in both hands (#3564): in front of his belly, clear of the body and
        /// within the reach of his arms, a hand on each side of it (HumanActions.HoldBetweenHands).
        /// </summary>
        private void Carry()
        {
            GameObject view = m_Centre.ViewOf(m_Urn);
            Transform box = view.transform;

            // The box's own size: measured turned as it is carried, at the scale it is carried at.
            // Its number faces away from him, so the room can read it.
            box.SetParent(null, false);
            box.SetPositionAndRotation(Vector3.zero, CarryTurn);
            box.localScale = Vector3.one * CarryScale;
            Bounds bounds = BoundsOf(view);

            box.SetParent(transform, false);
            box.localRotation = CarryTurn;
            box.localPosition = CarryPosition(bounds) - bounds.center;
            box.localScale = Vector3.one * CarryScale;
            Release();

            if (m_Actions == null)
            {
                return;
            }

            // The grips: high on each side, where a box has its handles, a little out, so the mittens close round it.
            Vector3 grip = box.localPosition + bounds.center + Vector3.up * HandleHeight(bounds);
            m_RightGrip = new GameObject("Grip Right").transform;
            m_RightGrip.SetParent(transform, false);
            m_RightGrip.localPosition = grip + Vector3.right * (bounds.extents.x + GripOut);
            m_LeftGrip = new GameObject("Grip Left").transform;
            m_LeftGrip.SetParent(transform, false);
            m_LeftGrip.localPosition = grip + Vector3.left * (bounds.extents.x + GripOut);
            m_Actions.HoldBetweenHands(m_RightGrip, m_LeftGrip);
        }

        /// <summary>
        /// The middle of the carried box, in his own space: against his belly (the box hides
        /// how it rests on the round capsule), and as low as his arms reach to its handles. The
        /// figures' arms are short for their round bodies, so it is held high on the belly.
        /// </summary>
        private Vector3 CarryPosition(Bounds box)
        {
            float forward = BodyFront() + box.extents.z - BellyTuck;
            Transform visual = transform.Find("Visual");
            Animator animator = visual != null ? visual.GetComponent<Animator>() : null;
            if (m_Actions == null || animator == null || animator.avatar == null)
            {
                return new Vector3(0f, 0.75f, forward);
            }

            // His own space: the arm's length as his scale shrinks or stretches it.
            Vector3 shoulder = transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position);
            float reach = m_Actions.ArmLength / Mathf.Max(1e-4f, transform.lossyScale.y) * CarryReach;
            float hands = CarryRules.Height(shoulder, box.extents.x + GripOut, forward, reach);
            return new Vector3(0f, hands - HandleHeight(box), forward);
        }

        /// <summary>How far above the box's middle its handles are: near the top of its sides.</summary>
        private static float HandleHeight(Bounds box) => Mathf.Max(0f, box.extents.y - 0.05f);

        /// <summary>How far in front of his middle the belly is (his own space): the capsule's radius as the look scaled it.</summary>
        private float BodyFront()
        {
            Transform visual = transform.Find("Visual");
            float scale = visual != null ? visual.lossyScale.z / Mathf.Max(1e-4f, transform.lossyScale.z) : 1f;
            return HumanMeshBuilder.Radius * scale;
        }

        private static Bounds BoundsOf(GameObject view)
        {
            Renderer[] renderers = view.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return new Bounds(Vector3.zero, Vector3.one * 0.3f);
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        /// <summary>The hands let go of the box (put down, handed in).</summary>
        private void Release()
        {
            if (m_Actions != null)
            {
                m_Actions.HoldBetweenHands(null, null);
            }

            if (m_RightGrip != null)
            {
                Destroy(m_RightGrip.gameObject);
            }

            if (m_LeftGrip != null)
            {
                Destroy(m_LeftGrip.gameObject);
            }

            m_RightGrip = m_LeftGrip = null;
        }

        private void PutOnDesk()
        {
            Release();
            if (m_DeskSpot == null)
            {
                return;
            }

            CountingStation.Place(m_Centre.ViewOf(m_Urn), m_DeskSpot, Vector3.zero);
        }

        /// <summary>
        /// He starts counting the box on his desk (#3564): finds the top and the near edge of
        /// the table under it, steps up to the edge if he stands back from it, and puts both
        /// hands on the top (CountingHandRules). Without a table (no desk spot, nothing under it)
        /// his arms stay as they are.
        /// </summary>
        private void BeginWork()
        {
            m_Working = false;
            if (m_Actions == null || m_DeskSpot == null || !FindTable(out m_TableTop, out m_TableEdge))
            {
                return;
            }

            Transform visual = transform.Find("Visual");
            Animator animator = visual != null ? visual.GetComponent<Animator>() : null;
            if (animator == null || animator.avatar == null)
            {
                return;
            }

            CountingHandRules.Square(
                transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position),
                transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position),
                out m_RightShoulder, out m_LeftShoulder);
            m_Reach = m_Actions.ArmLength / Mathf.Max(1e-4f, transform.lossyScale.y);

            // Sitting he stays on his chair (#3668); standing he steps up to the edge, every bit closer is reach.
            float edge = transform.InverseTransformPoint(m_TableEdge).z;
            m_WorkPosition = m_Sitting
                ? transform.position
                : transform.position + transform.TransformVector(new Vector3(0f, 0f, CountingHandRules.StepIn(BodyFront(), edge)));
            m_WorkTime = Random.Range(0f, CountingHandRules.CycleSeconds);

            Release();
            m_RightGrip = new GameObject("Grip Right").transform;
            m_RightGrip.SetParent(transform, false);
            m_LeftGrip = new GameObject("Grip Left").transform;
            m_LeftGrip.SetParent(transform, false);
            m_Working = true;
            Work(0f);
            m_Actions.HoldBetweenHands(m_RightGrip, m_LeftGrip, CountingHandRules.ElbowHint);
        }

        /// <summary>One frame of the hands at work: the step to the edge, then the grips wander over the top.</summary>
        private void Work(float dt)
        {
            if (!m_Working || m_RightGrip == null || m_LeftGrip == null)
            {
                return;
            }

            m_WorkTime += dt;
            transform.position = Vector3.MoveTowards(transform.position, m_WorkPosition, m_Centre.Settings.HelperWalkSpeed * 0.5f * dt);

            float top = transform.InverseTransformPoint(new Vector3(transform.position.x, m_TableTop, transform.position.z)).y;
            float edge = transform.InverseTransformPoint(m_TableEdge).z;
            CountingHandRules.Hands(m_WorkTime, m_RightShoulder, m_LeftShoulder, m_Reach, top, edge, out Vector3 right, out Vector3 left);
            m_RightGrip.localPosition = right;
            m_LeftGrip.localPosition = left;
        }

        /// <summary>The hands leave the table (done counting, or the box was taken off him).</summary>
        private void EndWork()
        {
            if (!m_Working)
            {
                return;
            }

            m_Working = false;
            Release();
        }

        /// <summary>
        /// The table under his desk spot: the height of its top and the point of its edge nearest
        /// to him (world). False if nothing is under the spot. The box on it and he himself don't count.
        /// </summary>
        private bool FindTable(out float top, out Vector3 edge)
        {
            top = 0f;
            edge = Vector3.zero;
            GameObject view = m_Urn != null ? m_Centre.ViewOf(m_Urn) : null;
            RaycastHit[] hits = Physics.RaycastAll(m_DeskSpot.position + Vector3.up * 0.6f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                Transform t = hit.collider.transform;
                if (t.IsChildOf(transform) || (view != null && t.IsChildOf(view.transform)))
                {
                    continue;
                }

                top = hit.point.y;

                // The near edge: the point of the table closest to him, a little below the top.
                Vector3 me = new(transform.position.x, top - 0.02f, transform.position.z);
                Collider c = hit.collider;
                edge = c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider mesh && mesh.convex)
                    ? c.ClosestPoint(me)
                    : c.bounds.ClosestPoint(me);
                edge.y = top;
                return true;
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        #region Sitting (#3668)

        private bool Blending => m_BlendLeft > 0f;

        /// <summary>He sits down on the chair at his seat: the sitting pose, the root moving onto the chair.</summary>
        private void SitDown(bool instant)
        {
            if (m_Actions == null || (!m_SitRoot.HasValue && !MeasureSitting()))
            {
                return;
            }

            m_SatOnce = true;
            m_Sitting = true;
            m_Actions.SetSitting(HumanActions.SitIdleState);
            MoveTo(m_SitRoot.Value, instant);
        }

        /// <summary>He gets up from his chair onto his feet at his seat.</summary>
        private void StandUp(bool instant)
        {
            if (!m_Sitting)
            {
                return;
            }

            m_Sitting = false;
            m_Actions?.SetSitting(null);
            MoveTo(m_SeatPosition, instant);
        }

        private void MoveTo(Vector3 to, bool instant)
        {
            if (instant)
            {
                transform.SetPositionAndRotation(to, m_SeatRotation);
                m_BlendLeft = 0f;
                return;
            }

            m_BlendFrom = transform.position;
            m_BlendTo = to;
            m_BlendLeft = HelperSeatRules.SitSeconds;
        }

        /// <summary>Sitting down or getting up: the root slides between his seat and the chair as the pose changes.</summary>
        private void UpdateBlend(float dt)
        {
            if (m_BlendLeft <= 0f)
            {
                return;
            }

            m_BlendLeft = Mathf.Max(0f, m_BlendLeft - dt);
            float t = Mathf.SmoothStep(0f, 1f, 1f - m_BlendLeft / HelperSeatRules.SitSeconds);
            transform.position = Vector3.Lerp(m_BlendFrom, m_BlendTo, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, m_SeatRotation, t);
        }

        /// <summary>
        /// Where his root goes to sit on his chair (#3668, as the bench sitter does it, #3611): his
        /// sitting pose evaluated once, the bottom of his body on the chair's seat
        /// (HelperSeatRules.ChairSeatHeight above the floor of his seat), his hips over its middle.
        /// </summary>
        private bool MeasureSitting()
        {
            Transform visual = transform.Find("Visual");
            Animator animator = visual != null ? visual.GetComponent<Animator>() : null;
            if (animator == null || !animator.isHuman || animator.GetBoneTransform(HumanBodyBones.Hips) == null)
            {
                return false;
            }

            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            AnimatorCullingMode culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            transform.SetPositionAndRotation(m_SeatPosition, m_SeatRotation);
            animator.Play(HumanActions.SitIdleState, 0, 0f);
            animator.Update(0f);
            Vector3 hips = Quaternion.Inverse(m_SeatRotation) * (animator.GetBoneTransform(HumanBodyBones.Hips).position - m_SeatPosition);
            animator.Play(HumanActions.LocomotionState, 0, 0f);
            animator.Update(0f);
            animator.cullingMode = culling;
            transform.SetPositionAndRotation(position, rotation);

            float hipsAboveBottom = HumanRig.HipsAboveBottom * visual.lossyScale.y;
            Vector3 root = m_SeatPosition - m_SeatRotation * new Vector3(hips.x, 0f, hips.z);
            root.y = PoliticalShift.Seating.SeatRules.SitterRootHeight(m_SeatPosition.y + HelperSeatRules.ChairSeatHeight, hips.y, hipsAboveBottom);
            m_SitRoot = root;
            return true;
        }

        #endregion
    }

    /// <summary>The counting helpers' chairs and tables (#3668): they sit to count, the tables at their elbows.</summary>
    public static class HelperSeatRules
    {
        /// <summary>Height (m) of a chair's seat at the counting tables: low enough for the figures' short legs.</summary>
        public const float ChairSeatHeight = 0.30f;

        /// <summary>Height (m) of the counting tables' top: at the elbows of a figure sitting on such a chair.</summary>
        public const float TableTop = 0.82f;

        /// <summary>Seconds he takes to sit down or get up.</summary>
        public const float SitSeconds = 0.35f;

        /// <summary>Seconds he sits before his hands go to the table.</summary>
        public const float SettleSeconds = 0.3f;

        /// <summary>How much room (m) is left between a sitting helper's belly and the table's edge.</summary>
        public const float BellyClearance = 0.04f;

        /// <summary>
        /// How far behind the table's near edge (m) a helper's seat has to be for his belly to stay
        /// clear of it: his body's radius and the clearance.
        /// </summary>
        public static float SeatBehindEdge(float bodyRadius) => Mathf.Max(0f, bodyRadius) + BellyClearance;
    }

    /// <summary>
    /// Where a counting helper's hands work on his table while he counts a box (#3564), as pure
    /// functions, all in his own space (x to his right, y up, z ahead).
    ///
    /// The standing tables are as high as the figures' shoulders, so the hands lie on the top
    /// with the arms stretched forward: never below the top (an earlier pose reached into the
    /// edge), never closer than just behind the near edge, never farther than the arm reaches.
    /// The right hand takes a ballot from towards the box, brings it to its pile on the right
    /// and taps it down; the left one sorts with short strokes on the left.
    /// </summary>
    public static class CountingHandRules
    {
        /// <summary>Seconds for one round of the right hand: to the box, to the pile, tap, back.</summary>
        public const float CycleSeconds = 2.6f;

        /// <summary>How far above the top the hand's goal lies (his space): the mitten rests on it.</summary>
        public const float Lift = 0.04f;

        /// <summary>The hands keep this far behind the near edge (his space).</summary>
        public const float EdgeMargin = 0.05f;

        /// <summary>Share of the arm's reach the hands stretch to at most: the elbows stay a little bent.</summary>
        public const float ReachShare = 0.92f;

        /// <summary>He stands this far from the edge with his belly while he counts (his space).</summary>
        public const float BellyGap = 0.03f;

        /// <summary>How high the right hand lifts when it taps the ballots down on the pile (his space).</summary>
        public const float TapHeight = 0.05f;

        /// <summary>
        /// Where the elbows bend while the hands work (the right arm's, HumanActions.HoldBetweenHands):
        /// out to the sides and a little down. The top is as high as the shoulders, so elbows
        /// bending down would fold each arm into a V with the forearm standing up.
        /// </summary>
        public static readonly Vector3 ElbowHint = new(1f, -0.35f, -0.2f);

        /// <summary>
        /// How far he steps towards the table to count: from <paramref name="bodyFront"/> (how far
        /// ahead of his middle his belly is) to <paramref name="edge"/> (how far ahead the near
        /// edge is), up to <see cref="BellyGap"/> short of it. 0 if he stands close enough already.
        /// </summary>
        public static float StepIn(float bodyFront, float edge)
        {
            return Mathf.Max(0f, edge - bodyFront - BellyGap);
        }

        /// <summary>
        /// His shoulders as he stands square to the table, from where they are right now: the
        /// average of both, mirrored. He starts counting in the middle of putting the box down
        /// (PickUp_Table), with his upper body turned - read as they are, one hand would work
        /// from a shoulder pulled back, the other from one pushed forward.
        /// </summary>
        public static void Square(Vector3 right, Vector3 left, out Vector3 squareRight, out Vector3 squareLeft)
        {
            float x = (Mathf.Abs(right.x) + Mathf.Abs(left.x)) * 0.5f;
            float y = (right.y + left.y) * 0.5f;
            float z = (right.z + left.z) * 0.5f;
            squareRight = new Vector3(x, y, z);
            squareLeft = new Vector3(-x, y, z);
        }

        /// <summary>
        /// The farthest ahead a hand at <paramref name="x"/> and <paramref name="y"/> reaches from
        /// <paramref name="shoulder"/> with <paramref name="reach"/> (times ReachShare). Out of
        /// reach sideways or up: right in front of the shoulder.
        /// </summary>
        public static float MaxAhead(Vector3 shoulder, float reach, float x, float y)
        {
            float r = reach * ReachShare;
            float left = r * r - (x - shoulder.x) * (x - shoulder.x) - (y - shoulder.y) * (y - shoulder.y);
            return shoulder.z + Mathf.Sqrt(Mathf.Max(0f, left));
        }

        /// <summary>
        /// How far the right hand is on its way from the box to the pile (0 at the box, 1 on the
        /// pile) at <paramref name="phase"/> (0..1) of its round: a beat at the box, over, a while
        /// on the pile (the taps), back.
        /// </summary>
        public static float ToPile(float phase)
        {
            phase = Mathf.Repeat(phase, 1f);
            if (phase < 0.15f)
            {
                return 0f;
            }

            if (phase < 0.45f)
            {
                return Mathf.SmoothStep(0f, 1f, (phase - 0.15f) / 0.3f);
            }

            return phase < 0.8f ? 1f : Mathf.SmoothStep(1f, 0f, (phase - 0.8f) / 0.2f);
        }

        /// <summary>
        /// The goals of both hands <paramref name="time"/> seconds into counting: on the top at
        /// <paramref name="top"/>, behind the near edge at <paramref name="edge"/>, within reach of
        /// each shoulder. The right hand stays right of the left one.
        /// </summary>
        public static void Hands(float time, Vector3 rightShoulder, Vector3 leftShoulder, float reach, float top, float edge,
            out Vector3 right, out Vector3 left)
        {
            float y = top + Lift;
            float near = edge + EdgeMargin;
            float width = Mathf.Max(0.05f, rightShoulder.x - leftShoulder.x);

            // Right hand: towards the box (in front of the middle, as far as it reaches), to the
            // pile (out to the right, nearer), taps there, back.
            float phase = Mathf.Repeat(time / CycleSeconds, 1f);
            float toPile = ToPile(phase);
            // Every bit a hand goes in towards the middle costs reach ahead: both stay near their shoulders.
            float rx = Mathf.Lerp(rightShoulder.x - width * 0.25f, rightShoulder.x + width * 0.02f, toPile);
            float rFar = Mathf.Max(near, MaxAhead(rightShoulder, reach, rx, y));
            float rz = Mathf.Lerp(rFar, Mathf.Lerp(near, rFar, 0.45f), toPile);
            float tap = phase >= 0.5f && phase < 0.8f ? Mathf.Abs(Mathf.Sin((phase - 0.5f) / 0.3f * 2f * Mathf.PI)) * TapHeight : 0f;
            right = new Vector3(rx, y + tap, rz);

            // Left hand: short strokes to and fro on the left, half a round behind the right one.
            float stroke = Mathf.Sin((time / CycleSeconds + 0.5f) * 3f * Mathf.PI);
            float lx = Mathf.Min(leftShoulder.x + width * 0.2f + stroke * width * 0.08f, rx - 0.05f);
            float lFar = Mathf.Max(near, MaxAhead(leftShoulder, reach, lx, y));
            float lz = Mathf.Lerp(near, lFar, 0.6f + 0.15f * Mathf.Cos(time / CycleSeconds * 2f * Mathf.PI));
            left = new Vector3(lx, y, lz);
        }
    }

    /// <summary>Where a helper holds the box he carries (#3564), as pure functions.</summary>
    public static class CarryRules
    {
        /// <summary>
        /// The height of the hands on the box (his own space), <paramref name="halfGrip"/> to
        /// each side of its middle and <paramref name="forward"/> in front of him: as low as the
        /// arm from <paramref name="shoulder"/> reaches with <paramref name="reach"/> (the elbows
        /// a little bent), never above the shoulder. Arms too short for the box: at shoulder height.
        /// </summary>
        public static float Height(Vector3 shoulder, float halfGrip, float forward, float reach)
        {
            float across = Mathf.Abs(shoulder.x) - halfGrip;
            float ahead = forward - shoulder.z;
            float left = reach * reach - across * across - ahead * ahead;
            return shoulder.y - Mathf.Sqrt(Mathf.Max(0f, left));
        }
    }
}
