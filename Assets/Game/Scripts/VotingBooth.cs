using System.Collections;
using Interaction;
using Player;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.Localization;

/**
 * A voting booth: press E at its table and the ballot mini game starts. The
 * player stops moving, the camera moves over the booth's table and the clock
 * starts. Leaving in time (Escape / gamepad B) hands every valid ballot to the vote
 * counter, for the party it was marked for; when the time runs out the player is
 * caught and the votes are forfeit (CountVotes).
 * Either way the camera moves back and the player can walk again.
 *
 * The mini game (BallotMiniGame prefab) sits on the booth's table; its camera
 * point decides where the view ends up.
 *
 * After every visit the player is recognized (GameManager.Disguise): all booths
 * refuse him and tell him to change clothes first (DressingMirror in the storage
 * room) - or, once all costumes are used up, that he has no outfits left.
 * Without a GameManager (the mini game's test scene) nothing is blocked.
 *
 * Honest voters (VoterNpc) reserve a booth when they come in (BoothReservation):
 * while a voter is still on the way the player may take the booth anyway - the
 * voter turns back and leaves without voting; while a voter is voting the booth
 * refuses the player ("occupied"). Voters stand at VoterStandPoint, facing the
 * table; without one, 0.9 m in front of the booth.
 *
 * Booths only take votes while the polling station is open (GameManager.Schedule,
 * Voting window, #3455): outside it they refuse the player ("Polling station
 * closed"). A visit that started before the closing is played to the end.
 *
 * With the level HUD (ElectionHud) the booth HUD (BoothHud) lies over the mini game
 * instead of its own small HUD: the poll worker's approach, the ballot box, the exit.
 * After leaving in time it shows COUNTED for a moment before the camera moves back.
 * VisitEnded tells the HUD how the visit went.
 *
 * The streak of the booth mini game raises what the own votes pay (VoteMoney): the best
 * multiplier of a visit applies to all its own votes. A visit with more correct votes for
 * the player's party than ever before is a new record (BoothRecord) - celebrated, but
 * worth nothing extra.
 *
 * A visit only hands out so many ballots (GameManager.BallotStack): with the last one in
 * the box the mini game ends the visit by itself, just like leaving in time.
 *
 * The upgrades of the upgrade computer (UpgradeEffects) set up every visit: the time
 * until the poll worker comes (GameManager.BoothSeconds - 15 s, 30 s with the Lazy
 * Poll Worker), the Voting Stamp (click instead of drawing), the Origami Handbook
 * (a marked ballot folds itself), the Bigger Stack (more ballots per visit) and a
 * higher streak cap (StreakMax).
 *
 * The ready-made ballots in the player's pockets (#3631, GameManager.Paper - printed by the
 * ballot printer and taken from its tray) all lie on the table from the start, marked for
 * the player's party and folded, and come ON TOP of the stack: every one is a vote more. Nothing
 * refills them any more - an empty pocket means none. What is not in the box when the player
 * leaves goes back into the pocket; caught, the ones laid out are seized with the rest.
 */
public class VotingBooth : Interactable
{
    [SerializeField]
    private BallotMiniGameController m_MiniGame;

    [SerializeField, Min(0f)]
    private float m_CameraTransitionDuration = 0.8f;

    [Tooltip("Where a voter stands while voting, facing the table (its forward). Empty = 0.9 m in front of the booth.")]
    [SerializeField]
    private Transform m_VoterStandPoint;

    [Tooltip("#3692: the yellow arrow over the booth (a HintArrow), shown while the day guide sends the player to vote and this booth would take him (DayGuide.AtBooth). Empty = no arrow.")]
    [SerializeField]
    private GameObject m_Arrow;

    /// <summary>Shown instead of the hint while the polling station is closed.</summary>
    [SerializeField]
    private LocalizedString m_ClosedReason = new(DefaultTable, "polling_station_closed");

    /// <summary>Shown instead of the hint while a voter is voting here.</summary>
    [SerializeField]
    private LocalizedString m_OccupiedReason = new(DefaultTable, "voting_booth_occupied");

    /// <summary>Shown instead of the hint while the player is recognized.</summary>
    [SerializeField]
    private LocalizedString m_ChangeFirstReason = new(DefaultTable, "voting_booth_change_first");

    /// <summary>Shown instead of the hint while the player is recognized and has no costume left.</summary>
    [SerializeField]
    private LocalizedString m_NoOutfitsReason = new(DefaultTable, "no_outfits_left");

    private string m_ChangeFirstReasonText = string.Empty;
    private string m_NoOutfitsReasonText = string.Empty;
    private string m_OccupiedReasonText = string.Empty;
    private string m_ClosedReasonText = string.Empty;

    /// <summary>Distance of the fallback stand point in front of the booth (no VoterStandPoint).</summary>
    private const float FallbackStandDistance = 0.9f;

    private readonly BoothReservation<VoterNpc> m_Reservation = new();

    private static readonly Party[] Parties = (Party[])System.Enum.GetValues(typeof(Party));

    private PlayerController m_Player;
    private bool m_SessionEnded;

    /// <summary>Ready-made ballots taken out of the pocket for the running visit (#3631).</summary>
    private int m_PocketLaidOut;
    private BallotSessionSummary m_LastSummary;

    /// <summary>The last visit beat the booth record (most correct votes in one visit).</summary>
    public bool LastVisitSetRecord { get; private set; }

    /// <summary>A booth visit is over (the camera is back, the player recognized): which booth, and how it went.</summary>
    public static event System.Action<VotingBooth, BallotSessionSummary> VisitEnded;

    /// <summary>True from the press until the player has control again.</summary>
    public bool IsInUse => m_Player != null;

    /// <summary>Nobody has the booth: no voter reserved it and the player isn't inside.</summary>
    public bool IsFreeForVoter => m_Reservation.IsFree(IsInUse);

    /// <summary>The voter that reserved the booth (on the way or voting), null if none.</summary>
    public VoterNpc ReservedBy => m_Reservation.Voter;

    /// <summary>A voter is voting here right now.</summary>
    public bool IsOccupiedByVoter => m_Reservation.IsOccupied;

    /// <summary>Where a voter stands while voting.</summary>
    public Vector3 VoterStandPosition => m_VoterStandPoint != null
        ? m_VoterStandPoint.position
        : transform.position + transform.forward * FallbackStandDistance;

    /// <summary>Which way a voter faces while voting: towards the table.</summary>
    public Quaternion VoterStandRotation => m_VoterStandPoint != null
        ? Quaternion.LookRotation(Vector3.ProjectOnPlane(m_VoterStandPoint.forward, Vector3.up), Vector3.up)
        : Quaternion.LookRotation(Vector3.ProjectOnPlane(-transform.forward, Vector3.up), Vector3.up);

    /// <summary>The player was recognized at a booth and has to change clothes first.</summary>
    private static bool IsPlayerRecognized => GameManager.Instance != null && GameManager.Instance.Disguise.IsRecognized;

    /// <summary>The polling station is closed. Without a GameManager (the mini game's test scene) it is always open.</summary>
    private static bool IsPollingStationClosed => GameManager.Instance != null && !GameManager.Instance.IsPollingStationOpen;

    public override string BlockedReason
    {
        get
        {
            if (IsPollingStationClosed)
            {
                return DressingMirror.FormatError(m_ClosedReasonText);
            }

            if (IsOccupiedByVoter)
            {
                return m_OccupiedReasonText;
            }

            if (!IsPlayerRecognized)
            {
                return string.Empty;
            }

            return GameManager.Instance.Disguise.CostumesLeft > 0
                ? m_ChangeFirstReasonText
                : DressingMirror.FormatError(m_NoOutfitsReasonText);
        }
    }

    #region Unity Event Functions

    protected override void OnEnable()
    {
        base.OnEnable();

        if (m_ChangeFirstReason != null && !m_ChangeFirstReason.IsEmpty)
        {
            m_ChangeFirstReason.StringChanged += OnChangeFirstReasonChanged;
        }

        if (m_NoOutfitsReason != null && !m_NoOutfitsReason.IsEmpty)
        {
            m_NoOutfitsReason.StringChanged += OnNoOutfitsReasonChanged;
        }

        if (m_OccupiedReason != null && !m_OccupiedReason.IsEmpty)
        {
            m_OccupiedReason.StringChanged += OnOccupiedReasonChanged;
        }

        if (m_ClosedReason != null && !m_ClosedReason.IsEmpty)
        {
            m_ClosedReason.StringChanged += OnClosedReasonChanged;
        }
    }

    protected override void OnDisable()
    {
        if (m_ChangeFirstReason != null)
        {
            m_ChangeFirstReason.StringChanged -= OnChangeFirstReasonChanged;
        }

        if (m_NoOutfitsReason != null)
        {
            m_NoOutfitsReason.StringChanged -= OnNoOutfitsReasonChanged;
        }

        if (m_OccupiedReason != null)
        {
            m_OccupiedReason.StringChanged -= OnOccupiedReasonChanged;
        }

        if (m_ClosedReason != null)
        {
            m_ClosedReason.StringChanged -= OnClosedReasonChanged;
        }

        base.OnDisable();
    }

    private void Reset()
    {
        Button = InteractionButton.Use;
        m_MiniGame = GetComponentInChildren<BallotMiniGameController>();
        m_VoterStandPoint = transform.Find("VoterStandPoint");
    }

    /// <summary>The arrow follows the day guide (#3692): over every booth the player could take right now.</summary>
    private void Update()
    {
        if (m_Arrow == null)
        {
            return;
        }

        bool takesPlayer = !IsInUse && m_MiniGame != null && m_Reservation.PlayerMayUse && !IsPollingStationClosed;
        bool show = PoliticalShift.Shifts.DayGuide.AtBooth(PoliticalShift.Shifts.PunchClock.Guide, takesPlayer);
        if (m_Arrow.activeSelf != show)
        {
            m_Arrow.SetActive(show);
        }
    }

    #endregion

    #region Public Methods

    public override bool CanInteract(PlayerController player)
    {
        return base.CanInteract(player) && !IsInUse && m_MiniGame != null && !IsPlayerRecognized
               && m_Reservation.PlayerMayUse && !IsPollingStationClosed;
    }

    /// <summary>Reserves the booth for <paramref name="voter"/>; false if it isn't free.</summary>
    public bool TryReserve(VoterNpc voter)
    {
        return m_Reservation.TryReserve(voter, IsInUse);
    }

    /// <summary><paramref name="voter"/> arrived and starts voting; false if the booth isn't (any more) its own.</summary>
    public bool TryOccupy(VoterNpc voter)
    {
        return m_Reservation.TryOccupy(voter, IsInUse);
    }

    /// <summary>Frees the booth if <paramref name="voter"/> has it.</summary>
    public void Release(VoterNpc voter)
    {
        m_Reservation.Release(voter);
    }

    /// <summary>
    /// Hands the votes of one booth visit to the counter: if the player left in time,
    /// every valid ballot counts for the party it was marked for (ballot option =
    /// Party) and the invalid ones go to the counter's invalid row; if the player was
    /// caught, nothing counts.
    /// </summary>
    public static void CountVotes(VoteCounter votes, BallotSessionSummary summary)
    {
        if (votes == null || summary.Result != BallotSessionResult.Left)
        {
            return;
        }

        foreach (Party party in Parties)
        {
            votes.Add(party, summary.ValidFor((int)party));
        }

        votes.AddInvalid(summary.InvalidVotes);
    }

    /// <summary>
    /// What one booth visit is worth to the player: the money of the votes for playerParty
    /// (VoteMoney: reward per vote, times the best multiplier of the visit), minus penalty
    /// for every vote for the other party (WrongBallots). Invalid ballots are neutral - no
    /// money either way (#3529). 0 if the player was caught - the votes are forfeit, and so
    /// is the money.
    /// </summary>
    public static int Payout(BallotSessionSummary summary, Party playerParty, int reward, int penalty)
    {
        if (summary.Result != BallotSessionResult.Left)
        {
            return 0;
        }

        return VoteMoney(summary, playerParty, reward) - WrongBallots(summary, playerParty) * penalty;
    }

    /// <summary>
    /// The ballots of a visit that cost money: the valid ones for anybody but
    /// <paramref name="playerParty"/>. Invalid ballots don't count here - they are neutral (#3529).
    /// </summary>
    public static int WrongBallots(BallotSessionSummary summary, Party playerParty)
    {
        return summary.ValidVotes - summary.ValidFor((int)playerParty);
    }

    /// <summary>
    /// The money of the votes for <paramref name="playerParty"/> of one visit: all of them with
    /// the best multiplier the streak reached (RewardUnits = votes × multiplier), rounded -
    /// without that information (RewardUnits -1) simply reward per vote.
    /// </summary>
    public static int VoteMoney(BallotSessionSummary summary, Party playerParty, int reward)
    {
        float units = summary.RewardUnits >= 0f ? summary.RewardUnits : summary.ValidFor((int)playerParty);
        return Mathf.RoundToInt(units * reward);
    }

    /// <summary>
    /// The ready-made ballots that go back into the pocket after a visit (#3631): the ones laid out
    /// minus the ones that ended up in the box - if the player got out in time. Caught: none.
    /// </summary>
    public static int PocketReturned(int laidOut, BallotSessionSummary summary)
    {
        return summary.Result == BallotSessionResult.Left ? System.Math.Max(0, laidOut - summary.PreparedUsed) : 0;
    }

    /// <summary>Books the Payout of one booth visit on the wallet, as one change (one Changed event).</summary>
    public static void PayVotes(Wallet wallet, BallotSessionSummary summary, Party playerParty, int reward, int penalty)
    {
        if (wallet != null)
        {
            wallet.Add(Payout(summary, playerParty, reward, penalty));
        }
    }

    #endregion

    #region Protected Methods

    /// <summary>The election is over: a visit running right now ends like Space.</summary>
    public void LeaveForElectionEnd()
    {
        if (IsInUse && m_MiniGame != null)
        {
            m_MiniGame.RequestLeave();
        }
    }

    /// <summary>E was pressed at the booth's table.</summary>
    protected override void OnInteractionStarted(PlayerController player)
    {
        // A voter still on the way loses the booth to the player and turns back.
        VoterNpc displaced = m_Reservation.DisplaceForPlayer();
        if (displaced != null)
        {
            displaced.TurnAway();
        }

        StartCoroutine(PlayRoutine(player));
    }

    #endregion

    #region Private Methods

    private IEnumerator PlayRoutine(PlayerController player)
    {
        m_Player = player;
        m_SessionEnded = false;

        yield return player.FocusCamera(m_MiniGame.cameraPoint, m_MiniGame.cameraFieldOfView, m_CameraTransitionDuration);

        GameManager manager = GameManager.Instance;
        PoliticalShift.Hud.BoothHud boothHud = PoliticalShift.Hud.ElectionHud.Instance != null ? PoliticalShift.Hud.ElectionHud.Instance.Booth : null;
        m_MiniGame.showBuiltInHud = boothHud == null;

        // The round runs on the game's clock, not on wall time (#3488): it stops with the
        // pause and follows the speed, like everything else in the day.
        m_MiniGame.scaledTime = true;

        m_PocketLaidOut = 0;
        if (manager != null)
        {
            ApplyUpgrades(m_MiniGame, manager);

            // Everything in the pockets goes onto the table, on top of the stack (#3631).
            m_PocketLaidOut = manager.Paper.TakeFromPocket(manager.Paper.Pocket);
            m_MiniGame.preparedBallots = m_PocketLaidOut;
            m_MiniGame.ballotStack = manager.BallotStack + m_PocketLaidOut;
        }

        m_MiniGame.SessionEnded += OnSessionEnded;
        m_MiniGame.BeginSession(player.Camera.ViewCamera);
        if (boothHud != null && manager != null)
        {
            boothHud.Begin(m_MiniGame, player, manager.PlayerParty, manager.RewardPerVote, manager.PenaltyPerWrongBallot);
        }

        while (!m_SessionEnded)
        {
            yield return null;
        }

        m_MiniGame.SessionEnded -= OnSessionEnded;

        if (boothHud != null)
        {
            // Left in time: COUNTED (shown since OnSessionEnded) stays until its receipt is read -
            // or skipped with a click or Space.
            if (m_LastSummary.Result == BallotSessionResult.Left)
            {
                while (boothHud.IsShowingResult)
                {
                    yield return null;
                }
            }

            boothHud.End();
        }

        yield return player.ReleaseCamera(m_CameraTransitionDuration);

        // Seen voting - left in time or caught alike.
        if (manager != null)
        {
            manager.Disguise.MarkRecognized();

            // The day guide (#3692) has taught the way to the booths: no more "Vote in a free booth".
            PoliticalShift.Savegame.SeenCards.MarkSeen(PoliticalShift.Shifts.DayGuide.BoothLearntKey);
        }

        m_Player = null;
        VisitEnded?.Invoke(this, m_LastSummary);
    }

    /// <summary>Booth time and the helpers of the mini game from what the player owns.</summary>
    private static void ApplyUpgrades(BallotMiniGameController miniGame, GameManager manager)
    {
        PoliticalShift.Shop.ShopState shop = manager.Shop;
        miniGame.roundDuration = manager.BoothSeconds;
        miniGame.stampMarks = PoliticalShift.Shop.UpgradeEffects.Has(shop, PoliticalShift.Shop.ShopEffect.VotingStamp);
        miniGame.autoFold = PoliticalShift.Shop.UpgradeEffects.Has(shop, PoliticalShift.Shop.ShopEffect.AutoFold);
        // The ready-made ones come from the pockets (PlayRoutine, #3631) - none by default.
        miniGame.preparedBallots = 0;
        miniGame.preparedOption = (int)manager.PlayerParty;
        // The stack of the visit, raised by Bigger Stack; the pocket's ballots are added on top.
        miniGame.ballotStack = manager.BallotStack;
        // The streak follows the votes for the player's party.
        miniGame.ownOption = (int)manager.PlayerParty;
        miniGame.streakMaxMultiplier = PoliticalShift.Shop.UpgradeEffects.StreakMax(shop, BallotStreak.DefaultMaxMultiplier);
        miniGame.streakWindow = manager.StreakWindow;
        // Later elections: the names in a new order on every ballot, then as a black-and-white
        // copy - and on some the misprinted third candidate.
        miniGame.difficulty = PoliticalShift.BallotDifficultyRules.Current;
        miniGame.misprint = PoliticalShift.BallotDifficultyRules.CurrentMisprint;
    }

    private void OnSessionEnded(BallotSessionSummary summary)
    {
        m_LastSummary = summary;

        // The record: most correct votes for the own party in one counted visit.
        GameManager manager = GameManager.Instance;
        int previousRecord = 0;
        LastVisitSetRecord = manager != null && summary.Result == BallotSessionResult.Left
                             && PoliticalShift.Savegame.BoothRecord.Submit(summary.ValidFor((int)manager.PlayerParty), out previousRecord);

        // Right away, before the HUD reads the mini game's counts, which start over now.
        PoliticalShift.Hud.BoothHud boothHud = PoliticalShift.Hud.ElectionHud.Instance != null ? PoliticalShift.Hud.ElectionHud.Instance.Booth : null;
        if (boothHud != null && boothHud.IsActive && summary.Result == BallotSessionResult.Left)
        {
            boothHud.ShowCounted(summary, LastVisitSetRecord, previousRecord);
        }

        // Out in time: the ready-made ballots that are not in the box go back into the pocket. Caught,
        // they are seized with the box (#3631).
        if (manager != null && summary.Result == BallotSessionResult.Left)
        {
            manager.Paper.Return(PocketReturned(m_PocketLaidOut, summary));
        }

        m_PocketLaidOut = 0;

        // Without a GameManager (the mini game's test scene) there is nothing to count into.
        VoteCounter votes = manager != null ? manager.Votes : null;
        CountVotes(votes, summary);

        int payout = 0;
        if (manager != null)
        {
            payout = Payout(summary, manager.PlayerParty, manager.RewardPerVote, manager.PenaltyPerWrongBallot);
            PayVotes(manager.Wallet, summary, manager.PlayerParty, manager.RewardPerVote, manager.PenaltyPerWrongBallot);
        }

        string perParty = string.Join(", ", System.Array.ConvertAll(Parties, party => $"{party} {summary.ValidFor((int)party)}"));
        string counted = summary.Result == BallotSessionResult.Left && votes != null ? "counted" : "not counted";
        string money = manager != null ? $", money {payout:+0;-0;0} (now {manager.Wallet.Balance})" : string.Empty;
        Debug.Log($"{nameof(VotingBooth)} {name}: {summary.Result} - valid {perParty}, {summary.InvalidVotes} invalid - {counted}{money}.", this);

        // Caught in the booth: the suspicion of this election rises (at 100 it is lost).
        if (manager != null && summary.Result == BallotSessionResult.Caught)
        {
            manager.Suspicion.Add(manager.CountingSettings.SuspicionPerCatch);
        }

        m_SessionEnded = true;
    }

    private void OnChangeFirstReasonChanged(string value)
    {
        m_ChangeFirstReasonText = value ?? string.Empty;
    }

    private void OnNoOutfitsReasonChanged(string value)
    {
        m_NoOutfitsReasonText = value ?? string.Empty;
    }

    private void OnOccupiedReasonChanged(string value)
    {
        m_OccupiedReasonText = value ?? string.Empty;
    }

    private void OnClosedReasonChanged(string value)
    {
        m_ClosedReasonText = value ?? string.Empty;
    }

    #endregion
}
