using System.Collections;
using System.Collections.Generic;
using Player;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Shop;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * The player's counting table - the counterpart of the voting booth. E with a box in the
     * hands puts it on the table and starts a counting session: the camera moves over the
     * table and the counting mini game (CountingMiniGameController) runs with the box. E with
     * free hands continues a box left on the table.
     *
     * Space leaves the table; the box stays on it as it is. Signing the record puts the
     * closed box into the hands - off to the collection bin. Caught while counting
     * (CountingCentre.Caught -> Confiscate) the session ends and the box is seized.
     *
     * The upgrades work here as in the booth: the Voting Stamp stamps the cross. Three more belong
     * to this table alone (#3543) and are set when a session starts:
     * - the sorter (UpgradeEffects.SortLevel) files what is already decided by itself. It used to
     *   ride on the Origami Handbook, which now only folds, in the booth;
     * - the eraser's level (EraserRadiusFactor / EraserSpeedFactor) - the one you start with is
     *   deliberately clumsy;
     * - the ready-made ballots in the player's pockets ([W] swaps one in, #3631/#3632). They come
     *   from the ballot printer in the management office (GameManager.Paper): sitting down hands
     *   the whole pocket to the mini game, getting up - however the session ends - puts back what
     *   is left. Running dry means walking to the printer for more.
     * The piles are arranged by role: the player's on the right (D), the opponent's on the
     * left (A), the invalid ones in the middle (S). How many of them end up there is nobody's
     * business any more (#3574): the box may be handed in however it was filled. Signing shows
     * a short stamp with what the box brought. The counting HUD (CountingHud) lies over the
     * session.
     *
     * While the player sits at the table the figure has no collision (#3703, PlayerPassThrough):
     * helpers and supervisor walk through it instead of bumping into it. From sitting down until
     * the camera is back - however the session ends, also when the table goes away meanwhile.
     */
    public class CountingTable : CountingStation
    {
        [SerializeField]
        private CountingMiniGameController m_MiniGame;

        [Tooltip("Where the box stands on the table while it is counted.")]
        [SerializeField]
        private Transform m_BoxSpot;

        [SerializeField]
        private float m_CameraTransitionDuration = 0.6f;

        private PlayerController m_Player;
        private bool m_SessionEnded;
        private CountingSessionEnd m_End;

        /// <summary>Ready-made ballots handed from the pocket to the running session (#3631).</summary>
        private bool m_HoldsPocket;

        /// <summary>The player's figure without collision while sitting here (#3703).</summary>
        private readonly PlayerPassThrough m_PassThrough = new();

        public CountingMiniGameController MiniGame => m_MiniGame;

        /// <summary>
        /// Ready-made ballots the player has at hand (#3631). While a session runs the mini game holds
        /// them (it is the one spending them), otherwise they are in his pockets.
        /// </summary>
        public int SwapSheets => m_MiniGame != null && m_MiniGame.IsSessionActive ? m_MiniGame.swapSheets
            : GameManager.Instance != null ? GameManager.Instance.Paper.Pocket : 0;

        /// <summary>The box on the table (counted right now or left there), null if none.</summary>
        public Urn CurrentUrn { get; private set; }

        /// <summary>The player sits at the table (from E until the camera is back).</summary>
        public bool IsInUse => m_Player != null;

        /// <summary>The counting mini game runs right now.</summary>
        public bool IsInSession => m_MiniGame != null && m_MiniGame.IsSessionActive;

        /// <summary>The player's figure has no collision right now (#3703, for tests and probes).</summary>
        public bool PlayerPassesThrough => m_PassThrough.IsActive;

        protected override bool CanUse(UrnCarrier carrier)
        {
            if (carrier == null || IsInUse || m_MiniGame == null)
            {
                return false;
            }

            if (CurrentUrn != null)
            {
                return carrier.HandsFree;
            }

            return carrier.Urn != null && !carrier.Urn.IsClosed;
        }

        protected override string ActionText(UrnCarrier carrier)
        {
            if (CurrentUrn != null)
            {
                return T("prompt_table_resume");
            }

            return carrier != null && carrier.Urn != null ? T("prompt_table_open") : string.Empty;
        }

        protected override string ReasonText(UrnCarrier carrier)
        {
            if (IsInUse)
            {
                return string.Empty;
            }

            if (CurrentUrn != null)
            {
                return T("table_busy");
            }

            if (carrier != null && carrier.Urn != null && carrier.Urn.IsClosed)
            {
                return T("table_closed_box");
            }

            return T("table_bring_box");
        }

        /// <summary>Caught while counting: the session ends, the box is no longer the player's. Returns the box.</summary>
        public Urn Confiscate()
        {
            Urn urn = CurrentUrn;
            if (urn == null)
            {
                return null;
            }

            CurrentUrn = null;
            if (m_MiniGame != null && m_MiniGame.IsSessionActive)
            {
                m_MiniGame.EndSession(CountingSessionEnd.Interrupted);
            }

            return urn;
        }

        /// <summary>The election is over: the player leaves the table (a session running right now ends like Space).</summary>
        public void LeaveForElectionEnd()
        {
            if (IsInSession)
            {
                m_MiniGame.EndSession(CountingSessionEnd.Left);
            }
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            UrnCarrier carrier = CarrierOf(player);
            if (CurrentUrn == null)
            {
                CurrentUrn = carrier.Release();
                CurrentUrn.Place = UrnPlace.Table;
                Place(Centre.ViewOf(CurrentUrn), m_BoxSpot != null ? m_BoxSpot : transform, Vector3.zero);
            }

            StartCoroutine(SessionRoutine(player));
        }

        private IEnumerator SessionRoutine(PlayerController player)
        {
            m_Player = player;
            m_SessionEnded = false;
            m_PassThrough.Begin(player, Walkers());

            yield return player.FocusCamera(m_MiniGame.cameraPoint, m_MiniGame.cameraFieldOfView, m_CameraTransitionDuration);

            Urn urn = CurrentUrn;
            if (urn == null || (GameManager.Instance != null && GameManager.Instance.IsElectionOver))
            {
                // Seized (or the election ended) while the camera was on the way.
                yield return player.ReleaseCamera(m_CameraTransitionDuration);
                m_PassThrough.End();
                m_Player = null;
                yield break;
            }

            GameManager manager = GameManager.Instance;
            m_MiniGame.stampMarks = manager != null && UpgradeEffects.Has(manager.Shop, ShopEffect.VotingStamp);
            // The ballots of this election, as they were cast: mixed, copied or with the misprint.
            m_MiniGame.difficulty = BallotDifficultyRules.Current;
            m_MiniGame.misprint = BallotDifficultyRules.CurrentMisprint;

            // In the game its timings belong to the game's clock: they stop with the pause
            // and follow the speed, instead of ticking on in real time behind both (#3488).
            m_MiniGame.scaledTime = true;

            // The equipment of the table (#3543). The own option is what his pile and his printed
            // sheets are: the sorter needs to know whose vote it is holding, the printer what to mark.
            ShopState shop = manager != null ? manager.Shop : null;
            m_MiniGame.ownOption = manager != null ? (int)manager.PlayerParty : -1;
            m_MiniGame.autoSortLevel = UpgradeEffects.SortLevel(shop);
            m_MiniGame.eraserRadiusFactor = UpgradeEffects.EraserRadiusFactor(shop);
            m_MiniGame.eraserSpeedFactor = UpgradeEffects.EraserSpeedFactor(shop);
            // The pocket goes onto the table with the player; OnSessionEnded puts back what is left.
            m_MiniGame.swapSheets = manager != null ? manager.Paper.TakeFromPocket(manager.Paper.Pocket) : 0;
            m_HoldsPocket = manager != null;
            if (manager != null)
            {
                // Dein Stapel rechts (D), der des Gegners links (A), ungültige in der Mitte (S).
                m_MiniGame.ArrangeForOwnOption((int)manager.PlayerParty);
                TintTrays();
            }

            m_MiniGame.Suspicious += OnSuspicious;
            m_MiniGame.SessionEnded += OnSessionEnded;

            PoliticalShift.Hud.CountingHud hud = PoliticalShift.Hud.ElectionHud.Instance != null ? PoliticalShift.Hud.ElectionHud.Instance.Counting : null;
            m_MiniGame.BeginSession(player.Camera.ViewCamera, urn);
            hud?.Begin(this);

            while (!m_SessionEnded)
            {
                yield return null;
            }

            m_MiniGame.Suspicious -= OnSuspicious;
            m_MiniGame.SessionEnded -= OnSessionEnded;

            // Unterschrieben: kurz der Stempel mit dem, was die Urne gebracht hat.
            if (m_End == CountingSessionEnd.Signed && CurrentUrn == urn && hud != null && manager != null)
            {
                hud.ShowSigned(urn.Swing(manager.PlayerParty));
                yield return new WaitForSecondsRealtime(1.3f);
            }

            hud?.End();

            if (m_End == CountingSessionEnd.Signed && CurrentUrn == urn)
            {
                CurrentUrn = null;
                urn.Place = UrnPlace.Player;
                CarrierOf(player).Take(urn, Centre.ViewOf(urn));
            }

            yield return player.ReleaseCamera(m_CameraTransitionDuration);
            m_PassThrough.End();
            m_Player = null;
        }

        /// <summary>The figures walking through the counting room: the helpers and the supervisor (#3703).</summary>
        private static IEnumerable<Component> Walkers()
        {
            CountingCentre centre = Centre;
            if (centre == null)
            {
                yield break;
            }

            if (centre.Helpers != null)
            {
                foreach (CountingHelper helper in centre.Helpers)
                {
                    yield return helper;
                }
            }

            yield return centre.Supervisor;
        }

        /// <summary>The session coroutine stops with the table: the figure gets its collision back all the same (#3703).</summary>
        protected override void OnDisable()
        {
            base.OnDisable();
            m_PassThrough.End();
        }

        /// <summary>Brightness of the trays against the party colour: the built red and blue trays are this much darker.</summary>
        public const float TrayShade = 0.72f;

        /// <summary>
        /// The trays in the running duel's party colours (#3512, Olaf against Fritz: red against
        /// black), as dark as the built ones; the tray for invalid ballots stays grey. Without a
        /// duel they keep their red and blue.
        /// </summary>
        private void TintTrays()
        {
            if (GameManager.CandidateOf(Party.Red) == null)
            {
                return;
            }

            for (int option = 0; option < BallotLayout.OptionCount; option++)
            {
                DropZone tray = m_MiniGame.TrayFor(option);
                if (tray != null)
                {
                    tray.NormalColor = PoliticalShift.Duels.PartyTint.Shaded(GameManager.PartyColorOf((Party)option), TrayShade);
                }
            }
        }

        private void OnSuspicious()
        {
            Centre.MarkSuspicious(0.6f);
        }

        private void OnSessionEnded(CountingSessionEnd end)
        {
            m_End = end;
            m_SessionEnded = true;

            // Whatever is left goes back into the pocket. Every way out of a session raises this
            // (signed, got up, seized, election over) - being caught costs the box, not the pocket.
            if (m_HoldsPocket && GameManager.Instance != null)
            {
                GameManager.Instance.Paper.Return(m_MiniGame.swapSheets);
            }

            m_HoldsPocket = false;
            m_MiniGame.swapSheets = 0;
        }
    }
}
