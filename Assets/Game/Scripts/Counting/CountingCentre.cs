using System;
using System.Collections.Generic;
using Player;
using PoliticalShift.Automation;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Hud;
using PoliticalShift.Shop;
using TMPro;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /// <summary>Something the HUD may want to tell the player about the counting night.</summary>
    public enum CountingNews
    {
        /// <summary>The supervisor set off towards the counting room.</summary>
        Footsteps,

        /// <summary>The player handed in a box (value: the lead it brought).</summary>
        Counted,

        /// <summary>A poll worker took a box from a platform (value: its number).</summary>
        HelperTook,

        /// <summary>Caught faking: a box was seized (value: its number).</summary>
        CaughtBox,

        /// <summary>Caught faking at no station in particular.</summary>
        Caught,

        /// <summary>The first postal ballots of the day came in (value: the ballots the whole pile will bring).</summary>
        PostalStarted,

        /// <summary>The last postal ballots are in (value: the opponent's lead before counting).</summary>
        Postal,

        /// <summary>
        /// The player warned his own man in time (#3582; value: how many he warned). The box
        /// stays the man's - the warning costs counting time, not the box.
        /// </summary>
        OwnManWarned,

        /// <summary>
        /// The supervisor read the record of the player's man at the door and nobody had warned
        /// him (#3582; value: the lead that comes back out of the result again).
        /// </summary>
        OwnManExposed,
    }

    /**
     * The counting centre of the scene (#3428): runs the counting night.
     *
     * The ballot boxes: when the night begins, all votes of the day and the postal votes
     * (GameManager.Votes) are packed into boxes (UrnPacker) which already stand on the
     * delivery platforms. From there the player takes them to the counting table
     * (CountingTable), the poll workers (CountingHelper) take the ones that waited too long -
     * only ever boxes nobody is working on. A box handed in at the
     * collection bin (SubmissionBin) adds its piles to the official result
     * (GameManager.Official); a poll worker hands in what his record says. At the end of the
     * night (GameManager, CountRest) every box nobody counted is counted honestly.
     *
     * Spoiled ballots: some voters cross both, nothing or scribble - every voter's ballot is
     * invalid with the chance CountingSettings.SpoiledShare, rolled when it is cast
     * (GameManager.CastBallots, #3620), so the boxes are packed without any chance left and the
     * lead the HUD shows by day is exactly what an honest count finds.
     *
     * Postal votes: the postal ballots come in over the whole day (PostalDelivery, #3573) -
     * CountingSettings.PostalVotes of them, mostly for the opponent, exactly enough more to
     * put him the head start of the election ahead (#3520). A delivery every
     * CountingSettings.PostalEveryMinutes, so the projection in the HUD is a real statement
     * all day instead of being obsolete until the night begins; whatever the day did not
     * bring arrives when the counting centre opens. They are added to the cast votes, go
     * into the boxes like all others - and make sure the night always has something to turn
     * around.
     *
     * Money: a box the player hands in pays every vote it brings the player beyond an honest
     * count (Urn.Swing), like a booth vote (GameManager.RewardPerVote).
     *
     * What a box brings is never checked at the collection bin (#3574): faking never changes
     * how many ballots are in it, only what their marks say, so counting the stack there could
     * not find anything anyway. There used to be a cap of invalid ballots per box that sent it
     * to a recount; it only took the fast fake away from the player instead of pricing it. The
     * price of the night is the clock and the supervisor - the strike through an opponent's
     * cross is worth +1 and is done in a moment, rubbing it out and crossing again is worth +2
     * and costs the seconds the next box is waiting for.
     *
     * The poll workers (#3543): every figure in the room gets a role for the night
     * (HelperRules.Assign, rolled once in BeginNight) - honest, bought by the player
     * (ShopEffect.BoughtHelperLevel) or, from CountingSettings.FirstForgerElection on, the
     * opponent's forger. The bought one is always a single man; what he dares is his level
     * (#3505):
     * - level 1, the quiet one: he moves CountingSettings.BoughtHelperInvalid opponent ballots
     *   onto the invalid pile (HelperRules.InvalidatedBallots) - as much as his nerve allows,
     *   which is his whole yield. He is looked at only half as closely
     *   (CountingSettings.InvalidExposureFactor).
     * - level 2, the loud one: he writes a record that puts the player
     *   CountingSettings.BoughtHelperLead votes ahead in his box instead of the roughly 7 an
     *   honest count costs.
     * Either way the player does nothing for it. The price is a risk, not a chore: whenever
     * such a record is closed, the player's own suspicion is rolled against it
     * (HelperRules.ExposureChance, plus a base chance no clean night takes away) - caught,
     * every box that man ever faked is recounted, his
     * whole plus is taken back out of the official result and he is off the table for the
     * rest of the election.
     *
     * The forger is the only place in the game where suspicion goes down: reporting him while
     * the pen is in his hand (HelperReport) recounts his box, pays
     * CountingSettings.ForgerReportReward and takes ForgerReportSuspicion off. Getting it wrong
     * adds FalseReportSuspicion.
     *
     * Being caught: only the player's hands give him away - drawing or erasing at the table
     * (MarkSuspicious). While the supervisor sees the player doing that, his attention
     * (Detection) fills; full, the player is caught: the box on the table is seized and
     * counted honestly (Caught) and the suspicion rises (GameManager.Suspicion).
     *
     * Also the shared texts of the counting stations (Texts, string table "Hud").
     */
    [DefaultExecutionOrder(-20)]
    public class CountingCentre : MonoBehaviour
    {
        [SerializeField]
        private DeliveryPlatform[] m_Platforms = Array.Empty<DeliveryPlatform>();

        [SerializeField]
        private CountingTable m_Table;

        [SerializeField]
        private SubmissionBin m_Bin;

        [SerializeField]
        private ElectionSupervisor m_Supervisor;

        [SerializeField]
        private CountingHelper[] m_Helpers = Array.Empty<CountingHelper>();

        /// <summary>Whether the supervisor was out last frame, to release the warnings on the edge (#3582).</summary>
        private bool m_SupervisorWasComing;

        [Tooltip("Material of the ballot boxes. Empty = a plain dark grey.")]
        [SerializeField]
        private Material m_UrnMaterial;

        [Tooltip("Material of the seal on the boxes. Empty = red.")]
        [SerializeField]
        private Material m_SealMaterial;

        /// <summary>One faked record of the night (#3543) - what it moved, so it can be taken back.</summary>
        private struct HelperRecord
        {
            public CountingHelper Helper;
            public Urn Urn;
            public int PlayerVotes;
            public int OpponentVotes;

            /// <summary>Ballots his record calls invalid beyond the ones that really are - the level-1 man's whole trick (#3505).</summary>
            public int InvalidVotes;
        }

        private readonly List<Urn> m_Urns = new();
        private readonly Dictionary<Urn, GameObject> m_Views = new();
        private readonly List<HelperRecord> m_Records = new();
        private readonly HashSet<Urn> m_Withdrawn = new();
        private System.Random m_Random;
        private int m_PackedRed;
        private int m_PackedBlue;
        private int m_PackedInvalid;
        private readonly PostalDelivery m_Postal = new();
        private float m_SuspiciousUntil = -1f;
        private HudTexts m_Texts;
        private Material m_DefaultUrnMaterial;
        private Material m_DefaultSealMaterial;

        public static CountingCentre Instance { get; private set; }

        /// <summary>The counting centre is open and the night has begun.</summary>
        public bool IsNight { get; private set; }

        public IReadOnlyList<Urn> Urns => m_Urns;

        public IReadOnlyList<DeliveryPlatform> Platforms => m_Platforms;

        public CountingTable Table => m_Table;

        public SubmissionBin Bin => m_Bin;

        public ElectionSupervisor Supervisor => m_Supervisor;

        /// <summary>0 to 1: how close the supervisor is to having seen enough.</summary>
        public float Detection { get; private set; }

        /// <summary>The player is doing something right now that must not be seen.</summary>
        public bool PlayerIsRisky => Time.time < m_SuspiciousUntil;

        /// <summary>The player was caught (the stations undo what was going on).</summary>
        public event Action PlayerCaught;

        /// <summary>News for the HUD, with a number (see CountingNews).</summary>
        public event Action<CountingNews, int> News;

        /// <summary>The texts of the counting stations and HUD (string table "Hud").</summary>
        public HudTexts Texts => m_Texts ??= new HudTexts();

        public CountingSettings Settings => GameManager.Instance != null ? GameManager.Instance.CountingSettings : FallbackSettings;

        private static CountingSettings s_Fallback;

        private static CountingSettings FallbackSettings => s_Fallback != null ? s_Fallback : s_Fallback = CountingSettings.CreateDefault();

        #region Unity Event Functions

        /// <summary>The [G] key of the night (#3582), added here so no scene had to be re-wired.</summary>
        public WarnKey WarnKey { get; private set; }

        private void Awake()
        {
            Instance = this;
            m_Random = new System.Random();
            if (!TryGetComponent(out WarnKey key))
            {
                key = gameObject.AddComponent<WarnKey>();
            }

            WarnKey = key;
        }

        private void Start()
        {
            // The poll workers' end of the night, once the last box is counted (#3589).
            HelperFarewell.Apply(this);

            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            manager.Schedule.Counting.Opened += OnCountingOpened;
            if (manager.Schedule.Counting.IsOpen)
            {
                BeginNight();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            GameManager manager = GameManager.Instance;
            if (manager != null)
            {
                manager.Schedule.Counting.Opened -= OnCountingOpened;
            }

            if (m_Supervisor != null)
            {
                m_Supervisor.ReachedDoor -= CatchAtTheDoor;
            }

            m_Texts?.Dispose();
            if (m_DefaultUrnMaterial != null)
            {
                Destroy(m_DefaultUrnMaterial);
            }

            if (m_DefaultSealMaterial != null)
            {
                Destroy(m_DefaultSealMaterial);
            }
        }

        private void Update()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsElectionOver)
            {
                return;
            }

            // The postal ballots trickle in all day long (#3573): the live standing of the HUD
            // is only worth something while it already has them in it.
            DeliverPostalVotes(manager);
            if (!IsNight)
            {
                return;
            }

            if (!manager.Schedule.IsPollingStationOpen)
            {
                // Votes cast after the night began (extended opening hours): their boxes go on the platforms too.
                PlaceOnPlatforms(PackNewVotes());
            }

            UpdateDetection(Time.deltaTime);

            // He has gone back out of sight: whoever was warned or waiting gets to work again
            // (#3582). Once on the edge, not every frame.
            bool coming = IsSupervisorComing;
            if (m_SupervisorWasComing && !coming)
            {
                ReleaseWarnings();
            }

            m_SupervisorWasComing = coming;
        }

        #endregion

        #region Night

        private void OnCountingOpened(TimeSystem.ScheduledWindow window)
        {
            BeginNight();
        }

        /// <summary>The counting centre opens: the rest of the postal votes arrives, all boxes stand on the platforms, the supervisor goes to his room.</summary>
        public void BeginNight()
        {
            if (IsNight)
            {
                return;
            }

            IsNight = true;
            FinishPostalVotes();
            PlaceOnPlatforms(PackNewVotes());
            Detection = 0f;
            m_SupervisorWasComing = false;
            if (m_Supervisor != null)
            {
                m_Supervisor.BeginNight(this);

                // The one moment the catch is decided (#3582). Taken off first, so a second
                // night cannot subscribe twice.
                m_Supervisor.ReachedDoor -= CatchAtTheDoor;
                m_Supervisor.ReachedDoor += CatchAtTheDoor;
            }

            // The roles first: the figures have to know whose men they are before they start
            // working, and they are rolled once a night so the room stays the same all night.
            HelperRole[] roles = AssignRoles();
            int next = 0;
            foreach (CountingHelper helper in m_Helpers)
            {
                if (helper != null)
                {
                    helper.BeginNight(this, next < roles.Length ? roles[next] : HelperRole.Honest);
                    next++;
                }
            }
        }

        /// <summary>
        /// The postal ballots of the day: as much of the pile as the day has come to is in
        /// the count (PostalDelivery, #3573). Nothing left to do once it is all in.
        /// </summary>
        private void DeliverPostalVotes(GameManager manager)
        {
            PlanPostalVotes(manager);
            if (m_Postal.IsComplete)
            {
                return;
            }

            float progress = PostalDelivery.Progress(
                manager.Clock.ElapsedMinutes, manager.Schedule.Counting.StartMinute, Settings.PostalEveryMinutes);
            HandOverPostalVotes(manager, progress);
        }

        /// <summary>
        /// The rest of the postal pile right now - the halftime screen asks for it before it reads the
        /// standing, so its headline already has every postal ballot in it (#3620). The start of the
        /// night does the same; a pile that is complete brings nothing a second time.
        /// </summary>
        public void CompletePostalVotes()
        {
            FinishPostalVotes();
        }

        /// <summary>The rest of the pile, at the start of the night: the count always has all of it.</summary>
        private void FinishPostalVotes()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            PlanPostalVotes(manager);
            HandOverPostalVotes(manager, 1f);
        }

        /// <summary>
        /// Plans the pile of this election, once: mostly for the opponent, split so that he
        /// ends up exactly the head start of the election ahead (#3520,
        /// GameManager.OpponentHeadStart); the volume stays the postal ballots of the
        /// settings, so the night always has something to turn around.
        /// </summary>
        private void PlanPostalVotes(GameManager manager)
        {
            m_Postal.Plan(Settings.PostalVotes, manager.OpponentHeadStart);
        }

        /// <summary>
        /// Puts what <paramref name="progress"/> of the day has brought into the count. The
        /// first delivery makes the news, the last one says how far behind the player goes
        /// into the count - that one only when the election gives the opponent a head start
        /// at all (the first one gives him none).
        /// </summary>
        private void HandOverPostalVotes(GameManager manager, float progress)
        {
            bool first = !m_Postal.HasStarted;
            if (!m_Postal.Deliver(progress, out int forPlayer, out int forOpponent))
            {
                return;
            }

            // Postal voters spoil their ballots like everybody else, decided as they arrive (#3620).
            manager.CastBallots(manager.OpponentParty, forOpponent);
            manager.CastBallots(manager.PlayerParty, forPlayer);
            if (first)
            {
                News?.Invoke(CountingNews.PostalStarted, m_Postal.Total);
            }

            if (m_Postal.IsComplete && manager.OpponentHeadStart > 0)
            {
                News?.Invoke(CountingNews.Postal, manager.Votes.LeadOf(manager.OpponentParty));
            }
        }

        /// <summary>Packs the votes cast since the last packing into new boxes and returns them (none: an empty list).</summary>
        private IReadOnlyList<Urn> PackNewVotes()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return Array.Empty<Urn>();
            }

            VoteCounter votes = manager.Votes;
            int red = votes.Get(Party.Red) - m_PackedRed;
            int blue = votes.Get(Party.Blue) - m_PackedBlue;
            // The player's invalid ballots and the ones the voters spoiled when they cast them (#3620).
            int invalid = votes.AllInvalid - m_PackedInvalid;
            if (red + blue + invalid <= 0)
            {
                return Array.Empty<Urn>();
            }

            m_PackedRed += Mathf.Max(0, red);
            m_PackedBlue += Mathf.Max(0, blue);
            m_PackedInvalid += Mathf.Max(0, invalid);
            // No spoiling here any more: it was decided when the ballots were cast (#3620).
            List<Urn> packed = UrnPacker.Pack(red, blue, invalid, Settings.BallotsPerUrn, m_Random, m_Urns.Count + 1);
            m_Urns.AddRange(packed);
            return packed;
        }

        /// <summary>Puts the boxes on the platforms, always on the emptiest one.</summary>
        private void PlaceOnPlatforms(IReadOnlyList<Urn> urns)
        {
            foreach (Urn urn in urns)
            {
                DeliveryPlatform target = null;
                foreach (DeliveryPlatform platform in m_Platforms)
                {
                    if (platform != null && (target == null || platform.Count < target.Count))
                    {
                        target = platform;
                    }
                }

                if (target == null)
                {
                    // No platform in the scene: the boxes are counted honestly at the end of the night.
                    return;
                }

                target.Put(urn);
            }
        }

        /// <summary>The supervisor set off towards the counting room.</summary>
        public void ReportFootsteps()
        {
            News?.Invoke(CountingNews.Footsteps, 0);
        }

        public void ReportHelperTook(Urn urn)
        {
            News?.Invoke(CountingNews.HelperTook, urn.Id);
        }

        /// <summary>
        /// A box waits on a platform and no poll worker is on the way to it yet - the oldest
        /// first. Only boxes nobody is working on: one in the player's hands or on his table is
        /// never taken off him, whatever its number says (#3543).
        /// </summary>
        public bool TryClaimWaitingUrn(out Urn urn, out DeliveryPlatform platform)
        {
            urn = null;
            platform = null;
            float patience = Settings.HelperPatience;
            Urn onTable = m_Table != null ? m_Table.CurrentUrn : null;
            foreach (DeliveryPlatform candidate in m_Platforms)
            {
                if (candidate == null)
                {
                    continue;
                }

                Urn top = candidate.Top;
                if (top != null && !top.Claimed && top.Place == UrnPlace.Platform && top != onTable
                    && Time.time - top.PlacedAt >= patience && (urn == null || top.PlacedAt < urn.PlacedAt))
                {
                    urn = top;
                    platform = candidate;
                }
            }

            if (urn != null)
            {
                urn.Claimed = true;
            }

            return urn != null;
        }

        #endregion

        #region Counting

        /// <summary>
        /// The player hands in a signed box: its piles go into the official result, whatever they
        /// say. Nothing is checked here (#3574) - the box holds exactly as many ballots as the
        /// record names, so only a recount of the marks could find anything, and nobody recounts
        /// a box that was handed in signed.
        /// </summary>
        public void SubmitByPlayer(Urn urn)
        {
            GameManager manager = GameManager.Instance;
            if (urn == null || urn.Place == UrnPlace.Counted || manager == null)
            {
                return;
            }

            AddToOfficial(urn.Pile((int)Party.Red), urn.Pile((int)Party.Blue), urn.InvalidPile);
            urn.Place = UrnPlace.Counted;
            DestroyView(urn);

            // Every vote the box brings beyond an honest count pays like a booth vote.
            int swing = urn.Swing(manager.PlayerParty);
            if (swing > 0)
            {
                manager.Wallet.Add(swing * manager.RewardPerVote);
                manager.Stats.RecordNightVotes(swing, manager.RewardPerVote);
            }

            News?.Invoke(CountingNews.Counted, swing);
        }

        /// <summary>An honest count of <paramref name="urn"/> (poll worker, seized box, the morning shift).</summary>
        public void CountHonestly(Urn urn)
        {
            if (urn == null || urn.Place == UrnPlace.Counted)
            {
                return;
            }

            AddToOfficial(urn.TrueRed, urn.TrueBlue, urn.TrueInvalid);
            urn.Place = UrnPlace.Counted;
            DestroyView(urn);
        }

        /// <summary>
        /// The end of the night: every box nobody counted - wherever it is - and the votes
        /// that were never packed are counted honestly. Called by the GameManager.
        /// </summary>
        public void CountRest()
        {
            foreach (Urn urn in m_Urns)
            {
                if (urn.Place != UrnPlace.Counted)
                {
                    AddToOfficial(urn.TrueRed, urn.TrueBlue, urn.TrueInvalid);
                    urn.Place = UrnPlace.Counted;
                }
            }

            GameManager manager = GameManager.Instance;
            if (manager != null)
            {
                VoteCounter votes = manager.Votes;
                AddToOfficial(votes.Get(Party.Red) - m_PackedRed, votes.Get(Party.Blue) - m_PackedBlue, votes.AllInvalid - m_PackedInvalid);
                m_PackedRed = votes.Get(Party.Red);
                m_PackedBlue = votes.Get(Party.Blue);
                m_PackedInvalid = votes.AllInvalid;
            }
        }

        /// <summary>
        /// How the election would end if the rest were counted as it is now: the official
        /// result plus every box nobody counted yet (with what the player changed in it) plus
        /// the votes never packed.
        /// </summary>
        public void Projection(out int red, out int blue)
        {
            GameManager manager = GameManager.Instance;
            red = manager != null ? manager.Official.Get(Party.Red) : 0;
            blue = manager != null ? manager.Official.Get(Party.Blue) : 0;
            foreach (Urn urn in m_Urns)
            {
                if (urn.Place == UrnPlace.Counted)
                {
                    continue;
                }

                // A faked record counts honestly when the man who wrote it was caught (#3543).
                bool recounted = m_Withdrawn.Contains(urn);
                red += recounted ? urn.TrueRed : urn.CountNow((int)Party.Red);
                blue += recounted ? urn.TrueBlue : urn.CountNow((int)Party.Blue);
            }

            // The ballot on the table is out of its box (not in CountNow).
            Urn onTable = m_Table != null ? m_Table.CurrentUrn : null;
            if (onTable != null && m_Table.MiniGame != null && m_Table.MiniGame.CurrentBallot != null)
            {
                int vote = m_Table.MiniGame.CurrentVote;
                red += vote == (int)Party.Red ? 1 : 0;
                blue += vote == (int)Party.Blue ? 1 : 0;
            }

            if (manager != null)
            {
                red += manager.Votes.Get(Party.Red) - m_PackedRed;
                blue += manager.Votes.Get(Party.Blue) - m_PackedBlue;
            }
        }

        private static void AddToOfficial(int red, int blue, int invalid)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return;
            }

            manager.Official.Add(Party.Red, Mathf.Max(0, red));
            manager.Official.Add(Party.Blue, Mathf.Max(0, blue));
            manager.Official.AddInvalid(Mathf.Max(0, invalid));
        }

        #endregion

        #region Poll Workers (#3543)

        /// <summary>
        /// How far the poll worker on the player's payroll goes tonight
        /// (ShopEffect.BoughtHelperLevel, #3505): 0 nobody is bought, 1 he marks opponent
        /// ballots invalid, 2 he counts them as the player's.
        /// </summary>
        public int BoughtHelperLevel { get; private set; }

        /// <summary>
        /// The lead the player's own people have brought him so far: every faked record of a
        /// bought poll worker that is in the official result and has not been taken back. This
        /// is the one number the end screen shows about them (ElectionEndScreen).
        /// </summary>
        public int HelperLead
        {
            get
            {
                int lead = 0;
                foreach (HelperRecord record in m_Records)
                {
                    if (record.Helper != null && record.Helper.Role == HelperRole.Bought
                        && record.Urn.Place == UrnPlace.Counted && !m_Withdrawn.Contains(record.Urn))
                    {
                        lead += record.PlayerVotes - record.OpponentVotes;
                    }
                }

                return lead;
            }
        }

        /// <summary>
        /// Who is whose man tonight: from BoughtHelperLevel 1 on the first figure is the
        /// player's (the shop pays for people who already work here, and a higher level buys
        /// the same man more nerve, never a second one), and from
        /// CountingSettings.FirstForgerElection on one of the others forges for the opponent.
        /// </summary>
        private HelperRole[] AssignRoles()
        {
            GameManager manager = GameManager.Instance;
            BoughtHelperLevel = manager != null ? UpgradeEffects.BoughtHelperLevel(manager.Shop) : 0;
            int election = manager != null ? manager.Election : 1;
            m_Records.Clear();
            m_Withdrawn.Clear();
            return HelperRules.Assign(m_Helpers, BoughtHelperLevel, election, Settings.FirstForgerElection, (float)m_Random.NextDouble());
        }

        /// <summary>
        /// <paramref name="helper"/> has finished counting <paramref name="urn"/> and writes its
        /// record. An honest one writes what was in the box (nothing happens here); the other two
        /// shift the split - the number of ballots stays exactly the same, so only a recount of
        /// the marks can catch it, never counting the stack at the collection bin.
        ///
        /// What a bought man writes is his level (#3505): at HelperRules.InvalidLevel he only
        /// moves opponent ballots onto the invalid pile - CountingSettings.BoughtHelperInvalid
        /// of them, as many as his nerve allows - and at HelperRules.ForgeLevel he counts them
        /// as the player's. The forger of the opponent always forges: whatever a bought man is
        /// worth to the player, he is worth to the opponent.
        ///
        /// No risk is decided here any more (#3582). A roll used to sit at the end of this
        /// method - the chance his record was looked at, out of the player's suspicion. It made
        /// the biggest risk of the game invisible and, measured over 522 boxes, fired in 44 % of
        /// the beginner's nights and 0 % of the expert's. The catch now happens where the player
        /// can see it coming, at <see cref="CatchAtTheDoor"/>.
        /// </summary>
        public void CloseByHelper(CountingHelper helper, Urn urn)
        {
            GameManager manager = GameManager.Instance;
            if (helper == null || urn == null || manager == null || urn.Place == UrnPlace.Counted
                || helper.Role == HelperRole.Honest)
            {
                return;
            }

            Party player = manager.PlayerParty;
            Party opponent = manager.OpponentParty;
            int truePlayer = urn.TrueCount(player);
            int trueOpponent = urn.TrueCount(opponent);
            int forPlayer;
            int forOpponent;
            int invalid = urn.TrueInvalid;
            if (helper.Role == HelperRole.Bought && BoughtHelperLevel <= HelperRules.InvalidLevel)
            {
                // Level 1: opponent ballots become spoiled ones. Every vote he takes off the
                // opponent is a vote of lead, and his nerve is the ceiling - nothing in the room
                // stops him since the invalid limit went (#3574).
                int spoiled = HelperRules.InvalidatedBallots(trueOpponent, Settings.BoughtHelperInvalid);
                if (spoiled <= 0)
                {
                    return;
                }

                forPlayer = truePlayer;
                forOpponent = trueOpponent - spoiled;
                invalid += spoiled;
            }
            else
            {
                // Never against his own side: his man writes at least the truth, the
                // opponent's forger at most (#3488).
                int lead = HelperRules.ForgedLead(truePlayer - trueOpponent, Settings.BoughtHelperLead,
                    helper.Role != HelperRole.Forger);
                HelperRules.Record(truePlayer + trueOpponent, lead, out forPlayer, out forOpponent);
            }

            if (!Write(urn, player, forPlayer, opponent, forOpponent, invalid))
            {
                return;
            }

            m_Records.Add(new HelperRecord
            {
                Helper = helper,
                Urn = urn,
                PlayerVotes = forPlayer - truePlayer,
                OpponentVotes = forOpponent - trueOpponent,
                InvalidVotes = invalid - urn.TrueInvalid,
            });

        }

        /// <summary>
        /// <paramref name="helper"/> hands <paramref name="urn"/> in at the collection bin: what
        /// his record says goes into the official result. An honest record and a record that was
        /// taken back when he was caught count honestly instead.
        /// </summary>
        public void SubmitByHelper(CountingHelper helper, Urn urn)
        {
            if (helper == null || urn == null || urn.Place == UrnPlace.Counted)
            {
                return;
            }

            // Only a box this poll worker actually wrote a record for goes in as his record says.
            // An honest one writes nothing (CloseByHelper returns early for HelperRole.Honest), so
            // his box is counted honestly - booking his empty piles would throw its ballots away.
            if (!HasRecordFor(urn) || m_Withdrawn.Contains(urn))
            {
                CountHonestly(urn);
                return;
            }

            AddToOfficial(urn.Pile((int)Party.Red), urn.Pile((int)Party.Blue), urn.InvalidPile);
            urn.Place = UrnPlace.Counted;
            DestroyView(urn);
        }

        /// <summary>A poll worker wrote a record for this box tonight that still stands.</summary>
        private bool HasRecordFor(Urn urn)
        {
            foreach (HelperRecord record in m_Records)
            {
                if (record.Urn == urn)
                {
                    return true;
                }
            }

            return false;
        }

        #region Warning your own man and the catch at the door (#3582)

        /// <summary>The poll workers of the room, in the order the scene lists them.</summary>
        public IReadOnlyList<CountingHelper> Helpers => m_Helpers;

        /// <summary>Real seconds until the supervisor reaches the door; -1 while he is not on his way.</summary>
        public float SupervisorArrivesIn => m_Supervisor != null ? m_Supervisor.ArrivesAtDoorIn : -1f;

        /// <summary>
        /// Whether the player is close enough to warn (#3582): within CountingSettings.WarnRange
        /// of the counting table, which is what "in the room" means here. The table is the anchor
        /// rather than a point of its own, so no scene had to be re-wired for it - it stands in
        /// the middle of the room, and the range reaches the delivery platforms and the
        /// collection bin from there.
        ///
        /// Sitting at the table always counts: that is where the player cannot see anything of
        /// the room at all, and it is the case the whole key exists for.
        /// </summary>
        public bool IsPlayerInRoom
        {
            get
            {
                if (m_Table != null && m_Table.IsInUse)
                {
                    return true;
                }

                PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
                if (player == null)
                {
                    return false;
                }

                Transform anchor = m_Table != null ? m_Table.transform : transform;
                float distance = Vector3.Distance(player.transform.position, anchor.position);
                return WarnRules.InRoom(distance, Settings.WarnRange, false);
            }
        }

        /// <summary>
        /// The supervisor is on his way to the counting room or standing in its door. While he
        /// is, nobody starts rewriting a box (CountingHelper, WarnRules.HoldsBack).
        /// </summary>
        public bool IsSupervisorComing => m_Supervisor != null && m_Supervisor.IsAtTheDoorOrComing;

        /// <summary>
        /// Somebody of the player's is showing the red "!" right now - what the HUD line and the
        /// [G] key go by. It does not care where the player stands; the key does.
        /// </summary>
        public bool CanWarnAnybody
        {
            get
            {
                foreach (CountingHelper helper in m_Helpers)
                {
                    if (helper != null && !helper.IsOut
                        && WarnRules.ShowsSign(helper.IsFakingNow, helper.IsWarned,
                            WarnRules.InWindow(SupervisorArrivesIn, Settings.WarnSeconds)))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// The player pressed [G] (WarnKey): every one of his people who is showing the sign puts
        /// his pen down until the supervisor has gone. Returns how many were warned, so the HUD
        /// can report what the press achieved - 0 means the press did nothing and is not worth a
        /// message.
        ///
        /// One key for all of them because at night the player is sitting in the counting table's
        /// mini game: he cannot see the figures, and standing up would cost him the box he is
        /// faking himself. <paramref name="inRoom"/> is the whole condition, and at the table it
        /// is always true.
        /// </summary>
        public int WarnOwnPeople(bool inRoom)
        {
            bool inWindow = WarnRules.InWindow(SupervisorArrivesIn, Settings.WarnSeconds);
            int warned = 0;
            foreach (CountingHelper helper in m_Helpers)
            {
                if (helper == null || helper.IsOut
                    || !WarnRules.CanWarn(helper.IsFakingNow, helper.IsWarned, inWindow, inRoom))
                {
                    continue;
                }

                helper.Warn();
                warned++;
            }

            if (warned > 0)
            {
                News?.Invoke(CountingNews.OwnManWarned, warned);
            }

            return warned;
        }

        /// <summary>
        /// The supervisor has reached the door and looks in: everybody of the player's who is
        /// still rewriting a box and was not warned is caught, for certain (WarnRules.IsCaught).
        /// Nothing is rolled - that is the whole point of #3582. Every catch is announced three
        /// times over: the HUD lane turns amber when he sets off, and the sign and the nerves
        /// come CountingSettings.WarnSeconds before he gets here.
        /// </summary>
        private void CatchAtTheDoor()
        {
            if (!IsNight)
            {
                return;
            }

            foreach (CountingHelper helper in m_Helpers)
            {
                if (helper != null && !helper.IsOut && WarnRules.IsCaught(helper.IsFakingNow, helper.IsWarned))
                {
                    Expose(helper);
                }
            }
        }

        /// <summary>
        /// He is back out of sight: whoever was warned or waiting gets back to work, together, so
        /// the room starts up again as one.
        /// </summary>
        private void ReleaseWarnings()
        {
            foreach (CountingHelper helper in m_Helpers)
            {
                helper?.SupervisorGone();
            }
        }

        #endregion

        /// <summary>Pressing E on a poll worker would do something: at night, once per figure and election.</summary>
        public bool CanReportHelper(CountingHelper helper)
        {
            return IsNight && helper != null && !helper.IsOut && !helper.IsReported;
        }

        /// <summary>
        /// The player reports <paramref name="helper"/> to the supervisor (HelperReport). Caught
        /// with the pen in his hand, the forger's box is recounted honestly, the player is paid
        /// and the suspicion drops - the only place in the game where it does. Anybody else was
        /// counting honestly at that moment, and the wrong report raises it instead.
        /// </summary>
        public HelperReportResult ReportHelper(CountingHelper helper)
        {
            if (!CanReportHelper(helper))
            {
                return HelperReportResult.None;
            }

            GameManager manager = GameManager.Instance;
            helper.MarkReported();
            bool caught = helper.IsForgingNow;
            if (!caught)
            {
                manager?.Suspicion.Add(Settings.FalseReportSuspicion);
                return HelperReportResult.False;
            }

            // Off his desk and counted as it really is: his forgery never reaches the result.
            Urn urn = helper.GiveUpUrn();
            if (urn != null)
            {
                m_Withdrawn.Add(urn);
                CountHonestly(urn);
            }

            helper.TakeOffTheTable();
            if (manager != null)
            {
                manager.Wallet.Add(Settings.ForgerReportReward);
                // Booked separately from the ballot money, or the end screen's day accounting
                // (ElectionStats.EndMoney) would no longer match the wallet.
                manager.Stats?.RecordBounty(Settings.ForgerReportReward);
                manager.Suspicion.Remove(Settings.ForgerReportSuspicion);
            }

            return HelperReportResult.Forger;
        }

        /// <summary>
        /// A bought poll worker was caught over his record: every box he ever faked tonight is
        /// recounted - the ones already in the official result are corrected back to the honest
        /// count, the one he still carries is handed in honestly - he is off the table for the
        /// rest of the election and the suspicion jumps.
        /// </summary>
        private void Expose(CountingHelper helper)
        {
            GameManager manager = GameManager.Instance;
            int takenBack = 0;
            foreach (HelperRecord record in m_Records)
            {
                if (record.Helper != helper || !m_Withdrawn.Add(record.Urn))
                {
                    continue;
                }

                // What the night loses by this one catch - the whole lead his records brought,
                // for the report the player gets (#3582). Counted here rather than from
                // HelperLead, which only sees the boxes that are still standing.
                takenBack += record.PlayerVotes - record.OpponentVotes;

                // Withdrawn is enough for a box he still carries - it is handed in honestly
                // (SubmitByHelper). One that is already in the official result has to be
                // corrected there: the difference his record made comes back out again.
                if (manager != null && record.Urn.Place == UrnPlace.Counted)
                {
                    manager.Official.Add(manager.PlayerParty, -record.PlayerVotes);
                    manager.Official.Add(manager.OpponentParty, -record.OpponentVotes);
                    manager.Official.AddInvalid(-record.InvalidVotes);
                }
            }

            helper.TakeOffTheTable();
            manager?.Suspicion.Add(Settings.ExposureSuspicion);
            News?.Invoke(CountingNews.OwnManExposed, takenBack);
        }

        /// <summary>
        /// Writes the record of <paramref name="urn"/>: every ballot comes out of the box and
        /// goes on the pile the record names - <paramref name="invalid"/> of them on the invalid
        /// one, which is more than the box really holds when a level-1 man has spoiled a few
        /// (#3505) - and then the record is signed. False when the piles do not add up to the
        /// ballots in the box: such a record would be caught by simply counting the stack, so
        /// nothing is written at all.
        /// </summary>
        private static bool Write(Urn urn, Party player, int forPlayer, Party opponent, int forOpponent, int invalid)
        {
            // Only an untouched box: one the player already filed ballots in and put back would
            // end up with piles that no longer match its stack.
            if (urn.IsClosed || urn.Counted != 0 || urn.Remaining != urn.Target)
            {
                return false;
            }

            if (forPlayer < 0 || forOpponent < 0 || invalid < 0 || forPlayer + forOpponent + invalid != urn.Target)
            {
                return false;
            }

            while (urn.TryTakeNext(out int _))
            {
            }

            for (int i = 0; i < forPlayer; i++)
            {
                urn.File((int)player);
            }

            for (int i = 0; i < forOpponent; i++)
            {
                urn.File((int)opponent);
            }

            for (int i = 0; i < invalid; i++)
            {
                urn.File(CountingBatch.Invalid);
            }

            return urn.TryClose();
        }

        #endregion

        #region Being Caught

        /// <summary>The player just did something that must not be seen, for <paramref name="seconds"/>.</summary>
        public void MarkSuspicious(float seconds = 0.6f)
        {
            m_SuspiciousUntil = Mathf.Max(m_SuspiciousUntil, Time.time + seconds);
        }

        private void UpdateDetection(float dt)
        {
            GameManager manager = GameManager.Instance;
            bool seen = m_Supervisor != null && manager.Player != null && PlayerIsRisky && m_Supervisor.CanSee(manager.Player.Camera.ViewCamera.transform.position);
            if (seen)
            {
                Detection += dt / Settings.DetectSeconds;
            }
            else
            {
                Detection = Mathf.Max(0f, Detection - dt * Settings.DetectDecay);
            }

            if (Detection >= 1f)
            {
                Caught();
            }
        }

        /// <summary>Caught faking: the box on the table is seized and counted honestly, the suspicion rises.</summary>
        public void Caught()
        {
            Detection = 0f;
            m_SuspiciousUntil = -1f;
            GameManager manager = GameManager.Instance;

            CountingNews news = CountingNews.Caught;
            int value = 0;
            if (m_Table != null && m_Table.CurrentUrn != null && m_Table.IsInSession)
            {
                Urn urn = m_Table.Confiscate();
                if (urn != null)
                {
                    CountHonestly(urn);
                    news = CountingNews.CaughtBox;
                    value = urn.Id;
                }
            }

            PlayerCaught?.Invoke();
            if (m_Supervisor != null)
            {
                m_Supervisor.OnPlayerCaught();
            }

            News?.Invoke(news, value);
            if (manager != null)
            {
                manager.Suspicion.Add(Settings.SuspicionPerCatch);
            }
        }

        #endregion

        #region Ballot Box Views

        /// <summary>The visible box of <paramref name="urn"/>, made on first use.</summary>
        public GameObject ViewOf(Urn urn)
        {
            if (urn == null)
            {
                return null;
            }

            if (m_Views.TryGetValue(urn, out GameObject view) && view != null)
            {
                return view;
            }

            view = new GameObject("Ballot Box " + urn.Id);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(view.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.17f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.34f, 0.34f);
            body.GetComponent<Renderer>().sharedMaterial = UrnMaterial;

            GameObject seal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seal.name = "Seal";
            Destroy(seal.GetComponent<Collider>());
            seal.transform.SetParent(view.transform, false);
            seal.transform.localPosition = new Vector3(0f, 0.341f, 0f);
            seal.transform.localScale = new Vector3(0.08f, 0.004f, 0.36f);
            seal.GetComponent<Renderer>().sharedMaterial = SealMaterial;

            CreateNumberLabel(view.transform, urn.Id, Settings.NumberFont);

            m_Views[urn] = view;
            return view;
        }

        /// <summary>
        /// The box's number on its front (#3565): a TextMeshPro in the world in the font of the
        /// signs (<paramref name="font"/>, CountingSettings.NumberFont; null = the default TMP
        /// font), depth tested - a figure in front of the box covers it. (A legacy TextMesh with
        /// its built-in font material is drawn over everything.)
        /// </summary>
        public static TextMeshPro CreateNumberLabel(Transform view, int id, TMP_FontAsset font = null)
        {
            // Inactive until the font is set: so TMP doesn't load (and touch) its default font first.
            var go = new GameObject("Number");
            go.SetActive(false);
            go.transform.SetParent(view, false);
            var label = go.AddComponent<TextMeshPro>();
            if (font != null)
            {
                label.font = font;
            }

            go.SetActive(true);
            label.transform.localPosition = new Vector3(0f, 0.19f, -0.172f);
            label.rectTransform.sizeDelta = new Vector2(0.4f, 0.3f);
            label.text = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSize = 2.6f;
            label.color = Color.white;
            label.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return label;
        }

        public void DestroyView(Urn urn)
        {
            if (urn != null && m_Views.TryGetValue(urn, out GameObject view))
            {
                if (view != null)
                {
                    Destroy(view);
                }

                m_Views.Remove(urn);
            }
        }

        private Material UrnMaterial
        {
            get
            {
                if (m_UrnMaterial != null)
                {
                    return m_UrnMaterial;
                }

                return m_DefaultUrnMaterial != null ? m_DefaultUrnMaterial : m_DefaultUrnMaterial = MakeMaterial(new Color(0.18f, 0.2f, 0.24f));
            }
        }

        private Material SealMaterial
        {
            get
            {
                if (m_SealMaterial != null)
                {
                    return m_SealMaterial;
                }

                return m_DefaultSealMaterial != null ? m_DefaultSealMaterial : m_DefaultSealMaterial = MakeMaterial(new Color(0.78f, 0.2f, 0.18f));
            }
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader);
            material.color = color;
            return material;
        }

        #endregion
    }
}
