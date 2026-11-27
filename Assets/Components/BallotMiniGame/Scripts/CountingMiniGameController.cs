using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>Wie eine Sitzung am Zähltisch geendet hat.</summary>
    public enum CountingSessionEnd
    {
        /// <summary>Tisch verlassen (Leertaste / Gamepad-B); die Urne bleibt, wie sie ist.</summary>
        Left,

        /// <summary>Protokoll unterschrieben: die Urne ist fertig ausgezählt.</summary>
        Signed,

        /// <summary>Von außen abgebrochen (z. B. erwischt) - die Urne gehört nicht mehr dem Spieler.</summary>
        Interrupted,
    }

    /// <summary>Was zuletzt am Tisch passiert ist (für Meldungen im HUD).</summary>
    public enum CountingFeedback
    {
        None,
        Filed,
        WrongTray,
        CannotSign,
        Undone,
        NothingToUndo,
        VoterInk,
        CrossUnfinished,
        Smeared,

        /// <summary>[W]: the ballot on the table was swapped for one from the player's pocket (#3543, #3632).</summary>
        Swapped,

        /// <summary>[W] on a ballot that is already a vote for the player - that would waste a sheet.</summary>
        SwapPointless,
    }

    /// <summary>Wo die Maus über dem Zettel steht (für Hinweise im HUD).</summary>
    public enum CountingHover
    {
        None,
        /// <summary>Am Rand: greifen und ziehen.</summary>
        Edge,
        /// <summary>Auf dem Papier außerhalb der Kreise: Gekritzel.</summary>
        Paper,
        /// <summary>In einem Kreis (HoverOption).</summary>
        Circle,
    }

    /// <summary>
    /// Das Minigame am Zähltisch: Die Zettel einer Urne (CountingBatch) kommen einer nach dem
    /// anderen offen auf den Tisch. Jeder kommt auf den Stapel, für den er zählt - je einer für
    /// jede Option und einer für ungültige. Ist die Urne leer, wird das Protokoll unterschrieben.
    ///
    /// Fälschen heißt: den Zettel ändern, bevor er auf den Stapel kommt - draufkritzeln macht
    /// ihn ungültig (+1, ein Strich), Kreuz wegradieren und neu setzen dreht die Stimme (+2,
    /// dauert). Wie viele Ungültige am Ende auf dem Stapel liegen, ist egal: Es gibt keine
    /// Obergrenze (#3574), der Preis der schnellen Fälschung ist nur ihr halber Ertrag.
    ///
    /// Kein Werkzeugwechsel - was die Maus tut, hängt davon ab, wo sie ansetzt (wie in der Kabine:
    /// auf dem Zettel malen, am Rand greifen):
    /// - links auf dem Zettel: Stift, überall - ein Kreuz im Kreis zählt, Gekritzel daneben oder
    ///   ein zweites Kreuz macht den Zettel ungültig; mit stampMarks setzt ein Klick in einen Kreis das Kreuz;
    /// - links am Rand des Zettels: greifen und auf einen Stapel ziehen;
    /// - links auf einen Stapel: den Zettel dorthin legen;
    /// - rechts gedrückt und reiben: Radierer - jede Tinte, auch das Kreuz des Wählers, aber nur
    ///   langsam: Wer schneller als safeEraseSpeed reibt (geglättet), zieht die Tinte unter dem
    ///   Radierer mit - nur dort, wo vorher Tinte war. Verschmiertes bleibt als Fleck, und ab
    ///   smearInvalidPixels ist der Zettel ungültig. Radieren lässt sich nicht rückgängig machen.
    ///
    /// Tasten: A / S / D legen auf den linken / mittleren / rechten Stapel, Backspace nimmt den
    /// letzten Strich mit dem Stift zurück. Die Leertaste (LeaveKey; nicht Escape, das gibt im
    /// Editor und im Browser den Mauszeiger frei - #3491) unterschreibt, sobald die Urne fertig
    /// ist, und verlässt sonst den Tisch (#3632: Enter gibt es dafür nicht mehr - nach dem
    /// Unterschreiben steht der Spieler ohnehin von selbst auf). W (SwapKey) tauscht den liegenden
    /// Zettel gegen einen fertigen aus der Tasche des Spielers (SwapSheet).
    ///
    /// Three things are bought at the upgrade computer and set from outside before a session
    /// (#3543), each one a different kind of help:
    /// - <see cref="autoSortLevel"/>: the sorter files what is already decided by itself. Never an
    ///   invalid or a blank ballot - those are still worth something by hand.
    /// - <see cref="eraserRadiusFactor"/> / <see cref="eraserSpeedFactor"/>: the eraser's level. The
    ///   starting one is deliberately clumsy; the big one rubs wider, the premium one may also be
    ///   moved faster before it smears.
    /// - <see cref="swapSheets"/>: ready-made ballots from the player's pocket (#3631), already marked
    ///   for <see cref="ownOption"/>, that [W] puts in the place of the one on the table. The swapped
    ///   one is thrown away and gone.
    ///
    /// Die Urne enthält neben gültigen Stimmen auch verdorbene Zettel (CountingBatch.Invalid):
    /// zwei Kreuze, gar keins, ein Kreuz mit Gekritzel - und an Tagen mit Fehldruck (misprint)
    /// eines beim dritten Kandidaten, der nicht zur Wahl steht.
    ///
    /// Gleiche Zettel, gleiches Papier und gleiche Kreuz-Erkennung wie das Wahlzettel-Minigame;
    /// gerechnet wird im lokalen Raum dieses Objekts (Tisch = lokale XZ-Ebene in Höhe tableHeight).
    /// Was das Spiel wissen muss, meldet es über Ereignisse: Suspicious bei jeder Handlung, die man
    /// nicht sehen darf (malen, radieren), BallotFiled und SessionEnded.
    /// </summary>
    public class CountingMiniGameController : MonoBehaviour
    {
        private enum Mode { None, Drag, Paint, Erase }

        /// <summary>Wie weit um den Kreis einer Option ein Klick noch zum Stift wird (Anteil des Radius).</summary>
        private const float PenReach = 1.7f;

        /// <summary>Breite des Griffrands am Zettel (Anteil von Breite bzw. Höhe).</summary>
        private const float GripMargin = 0.08f;

        /// <summary>
        /// How long the swap with [W] takes: the old ballot is thrown away while the printed one
        /// glides in from the player's side. Short enough for the rhythm of the night, long enough
        /// to see that the ballot on the table is not the one that came out of the box.
        /// </summary>
        private const float SwapSeconds = 0.42f;

        /// <summary>How long a ballot takes to fly onto the table at TransitionSpeed 1 (Ballot.ArriveOnTable).</summary>
        private const float ArriveSeconds = 0.22f;

        [Header("Papier und Kreuz")]
        public PaperSettings paper = new PaperSettings();
        public BallotFeelSettings feel = new BallotFeelSettings();
        public BallotValidationSettings validation = new BallotValidationSettings();
        public Material paperFront;
        public Material paperBack;
        public float tableHeight = 0f;

        [Header("Tisch")]
        [Tooltip("Ruheposition des Zettels, der gerade bearbeitet wird.")]
        public DropZone centerZone;
        [Tooltip("Stapel für Option 0, Option 1 und ungültige Zettel (in dieser Reihenfolge).")]
        public DropZone[] trays = new DropZone[BallotLayout.OptionCount + 1];
        [Tooltip("Stapel-Optik je Fach (gleiche Reihenfolge wie trays); wächst mit der Zahl der Zettel.")]
        public Transform[] trayStacks = new Transform[BallotLayout.OptionCount + 1];
        [Tooltip("Woher die Zettel aus der Urne kommen.")]
        public Transform urnSpot;

        [Header("Session")]
        [Tooltip("Kamerapose über dem Tisch, zu der die Spielerkamera fährt.")]
        public Transform cameraPoint;
        public float cameraFieldOfView = 45f;
        [Tooltip("Ein Klick in einen Kreis stempelt das Kreuz - kein Malen.")]
        public bool stampMarks;
        [Tooltip("Wie schwer die Zettel zu lesen sind: normal, gemischte Reihenfolge, gemischt als Schwarz-Weiß-Kopie.")]
        public BallotDifficulty difficulty = BallotDifficulty.Normal;
        [Tooltip("Fehldruck: die Zettel zeigen einen dritten Kandidaten, der nicht zur Wahl steht - ein Kreuz bei ihm macht den Zettel ungültig.")]
        public bool misprint;
        [Tooltip("Der Sortierer (UpgradeEffects.SortLevel): 0 aus, 1 legt Zettel weg, die schon eine Stimme für ownOption sind, 2 zusätzlich die des Gegners. Ungültige und leere nie.")]
        [Min(0)] public int autoSortLevel;
        public float autoSortDelay = 0.3f;

        [Tooltip("Extra seconds the sorter waits before it files a ballot that is NOT the player's own vote. Those are the ones worth faking: with the 0.55 s of autoSortDelay alone, level 2 took them off the table before the player could reach them (#3572).")]
        [Min(0f)]
        public float autoSortOpponentDelay = 2.5f;
        [Tooltip("Die Option des Spielers: sein Stapel, und wofür seine gedruckten Tauschblätter angekreuzt sind (-1 = keine).")]
        public int ownOption = -1;

        /// <summary>
        /// The clock the GAMEPLAY timings run on (#3488). Off, everything here runs in real
        /// time - right for the standalone test scene, where there is no game speed. On, the
        /// timings follow Time.timeScale like the rest of the game, which is what the game
        /// wants for two reasons: they stop in the pause instead of ticking on behind the
        /// card, and a measurement run may speed the whole game up without this minigame
        /// silently keeping its own pace - the sorter's grace period and the streak window
        /// would otherwise be the only things in the night still running at wall-clock speed.
        ///
        /// <see cref="Elapsed"/> turns a timestamp taken with it into seconds, so the HUD can
        /// ask "how long ago" without knowing which clock it was.
        /// </summary>
        public bool scaledTime;

        /// <summary>The clock of the gameplay timings - scaled or real, see <see cref="scaledTime"/>.</summary>
        public float Now => scaledTime ? Time.time : Time.unscaledTime;

        /// <summary>Seconds since <paramref name="timestamp"/>, which was taken with <see cref="Now"/>.</summary>
        public float Elapsed(float timestamp) => Now - timestamp;

        [Tooltip("Höhe eines Zettels im Stapel (lokale Einheiten).")]
        public float stackSheetHeight = 0.004f;

        [Header("Radierer")]
        [Tooltip("Bis zu diesem Tempo (Pixel der Zeichenfläche pro Sekunde, über ~0,12 s geglättet) radiert der Radierer sauber.")]
        public float safeEraseSpeed = 900f;
        [Tooltip("Ab diesem Tempo verschmiert er voll.")]
        public float smearEraseSpeed = 1900f;
        [Tooltip("So weit (Pixel) um die Tinte herum kann es verschmieren.")]
        public float smearMarginPx = 7f;
        [Tooltip("Ab so vielen verschmierten Pixeln ist der Zettel ungültig.")]
        public int smearInvalidPixels = 90;
        [Tooltip("Wie viel Tinte pro Sekunde Reiben verschwindet (1 = volle Deckkraft).")]
        public float eraseRate = 2.4f;
        [Tooltip("Radius des Radierers in Pixeln der Zeichenfläche: der kleine, mit dem jeder anfängt. Die Stufen multiplizieren ihn (eraserRadiusFactor).")]
        public float eraserRadiusPx = 10f;

        // The eraser has three levels (#3543), and the one you start with is meant to be bad: it is
        // the tool the whole table hangs on, so buying a better one has to be felt, not read. How
        // long a ballot takes is set by the area one stroke clears, so the radius is the knob:
        // measured, a cleanly rubbed-out cross took ~2.0 s at a radius of 12, which is why the
        // starting one is 10. Target times for one cross, to be checked after a bot run:
        //   level 0 (radius 10)                  ~2.4 s - the clumsy one
        //   level 1 (radius x1.7)                ~1.6 s - covers the cross in fewer strokes
        //   level 2 (radius x1.7, speed x1.5)    ~1.0 s - and the same stroke no longer smears
        // Both factors come from UpgradeEffects (EraserRadiusFactor / EraserSpeedFactor); the table
        // sets them when a session starts. Nothing bought means 1 and 1, i.e. the row above.
        [Tooltip("Faktor auf den Radierradius (UpgradeEffects.EraserRadiusFactor): mehr Fläche pro Strich, also weniger Striche.")]
        public float eraserRadiusFactor = 1f;
        [Tooltip("Faktor auf die Verschmier-Schwelle (UpgradeEffects.EraserSpeedFactor): so viel schneller darf gerieben werden, bevor es schmiert.")]
        public float eraserSpeedFactor = 1f;

        [Header("Tauschzettel")]
        [Tooltip("Fertige, für ownOption angekreuzte Zettel, die der Spieler in der Tasche hat ([W] tauscht einen ein, #3631). Der Zähltisch setzt den Vorrat beim Hinsetzen und schreibt den Rest beim Aufstehen zurück.")]
        [Min(0)] public int swapSheets;

        private readonly List<Ballot> m_Leaving = new List<Ballot>();
        /// <summary>Mischt die Zettel der Urne - nie zweimal hintereinander dieselbe Reihenfolge.</summary>
        private readonly BallotShuffle m_Shuffle = new BallotShuffle();
        private Camera m_Camera;
        private CountingBatch m_Batch;
        private Ballot m_Current;
        private int m_CurrentOriginal;
        private int m_CurrentVote = CountingBatch.Invalid;
        private BallotVerdict m_CurrentVerdict;
        private bool m_CurrentSmeared;
        private Mode m_Mode;
        private int m_PaintOption = -1;
        private Vector2 m_LastUV;
        private float m_LastEraseTime;
        private float m_EraseSpeed;
        private bool m_Tampered;
        private bool m_InputBlocked;
        private int m_UnblockedFrame = -1;
        private float m_NextBallotAt;
        private float m_AutoSortAt;
        private int m_StartFrame;
        private bool m_SwapArriving;

        /// <summary>Eine Handlung, bei der man nicht gesehen werden darf (malen, radieren).</summary>
        public event Action Suspicious;

        /// <summary>Ein Zettel liegt jetzt auf dem Stapel für diese Option (CountingBatch.Invalid = ungültig).</summary>
        public event Action<int> BallotFiled;

        public event Action<CountingSessionEnd> SessionEnded;

        public bool IsSessionActive { get; private set; }

        /// <summary>
        /// Eingaben ruhen (z. B. solange eine Erklärkarte offen ist oder nach dem Unterschreiben).
        /// Im Frame, in dem die Sperre fällt, zählt noch keine Taste - die Leertaste, die eine
        /// Karte schließt, verlässt nicht gleich den Tisch.
        /// </summary>
        public bool InputBlocked
        {
            get => m_InputBlocked;
            set
            {
                if (m_InputBlocked && !value)
                {
                    m_UnblockedFrame = Time.frameCount;
                }

                m_InputBlocked = value;
            }
        }

        public CountingBatch Batch => m_Batch;

        /// <summary>Der Zettel, der gerade auf dem Tisch liegt, null wenn keiner.</summary>
        public Ballot CurrentBallot => m_Current;

        /// <summary>Für wen der Zettel auf dem Tisch gerade zählt (CountingBatch.Invalid = ungültig).</summary>
        public int CurrentVote => m_CurrentVote;

        /// <summary>Wofür der Zettel ursprünglich gezählt hat (CountingBatch.Invalid = verdorben).</summary>
        public int CurrentOriginal => m_CurrentOriginal;

        /// <summary>Warum der Zettel auf dem Tisch so zählt (Valid oder der Grund, warum er ungültig ist).</summary>
        public BallotVerdict CurrentVerdict => m_CurrentVerdict;

        /// <summary>Der Zettel auf dem Tisch ist so verschmiert, dass er ungültig ist.</summary>
        public bool CurrentSmeared => m_CurrentSmeared;

        /// <summary>Am Zettel auf dem Tisch wurde etwas gemacht, das man nicht sehen darf (bemalt oder radiert).</summary>
        public bool CurrentTouched => m_Current != null && (m_Tampered || m_Current.HasAnyOwnInk);

        /// <summary>Wo die Maus über dem Zettel steht.</summary>
        public CountingHover Hover { get; private set; }

        /// <summary>Der Kreis, über dem die Maus gerade steht (-1: keiner).</summary>
        public int HoverOption { get; private set; } = -1;

        /// <summary>Tempo des Radierers: 0 = steht, 1 = Grenze zum Verschmieren, darüber verschmiert er.</summary>
        public float EraseSpeed01 { get; private set; }

        /// <summary>
        /// The radius the eraser actually rubs with, in pixels of the paint surface: the level's
        /// factor on <see cref="eraserRadiusPx"/>. A wider one covers the cross in fewer strokes -
        /// and smears over a wider area when it is moved too fast, which is the price of level 1.
        /// </summary>
        public float EraserRadius => Mathf.Max(1f, eraserRadiusPx * Mathf.Max(0.1f, eraserRadiusFactor));

        /// <summary>Up to this speed the eraser rubs cleanly - the level's factor on <see cref="safeEraseSpeed"/>.</summary>
        public float SafeEraseSpeed => Mathf.Max(1f, safeEraseSpeed * Mathf.Max(0.1f, eraserSpeedFactor));

        /// <summary>From this speed on it smears fully.</summary>
        public float SmearEraseSpeed => Mathf.Max(SafeEraseSpeed + 1f, smearEraseSpeed * Mathf.Max(0.1f, eraserSpeedFactor));

        /// <summary>Wann zuletzt verschmiert wurde (Now).</summary>
        public float LastSmearTime { get; private set; } = -100f;

        /// <summary>Steht im Kreis von <paramref name="option"/> gerade ein Kreuz (genug Tinte)?</summary>
        public bool IsMarked(int option) => m_Current != null && m_Current.IsCircleMarked(option, validation.minMarkPixels);

        public bool IsPainting => m_Mode == Mode.Paint;

        public bool IsErasing => m_Mode == Mode.Erase;

        public bool IsDragging => m_Mode == Mode.Drag;

        /// <summary>Der Zettel liegt still und lässt sich bearbeiten.</summary>
        public bool CurrentReady => m_Current != null && m_Current.State == BallotState.OnTable;

        /// <summary>Was zuletzt passiert ist, für eine kurze Meldung.</summary>
        public CountingFeedback LastFeedback { get; private set; }

        /// <summary>Wann LastFeedback kam (Now).</summary>
        public float LastFeedbackTime { get; private set; } = -100f;

        /// <summary>Wann zuletzt ein Zettel auf einen Stapel kam (Now) und wie viele davon zügig hintereinander.</summary>
        public float LastFiledTime { get; private set; } = -100f;

        public int Streak { get; private set; }

        #region Session

        /// <summary>Startet die Sitzung mit <paramref name="batch"/>; viewCamera ist die Kamera, durch die gespielt wird.</summary>
        public void BeginSession(Camera viewCamera, CountingBatch batch)
        {
            if (IsSessionActive || batch == null)
            {
                return;
            }

            m_Camera = viewCamera;
            m_Batch = batch;
            IsSessionActive = true;
            InputBlocked = false;
            m_Mode = Mode.None;
            m_StartFrame = Time.frameCount;
            m_NextBallotAt = 0f;
            m_SwapArriving = false;
            Streak = 0;
            LastFeedback = CountingFeedback.None;
            m_Shuffle.Reset();
            UpdateStacks();
            SetHighlights(false);
            SessionBegun?.Invoke(this);
        }

        /// <summary>A box is opened on a counting table (#3592: the lid of the urn).</summary>
        public static event Action<CountingMiniGameController> SessionBegun;

        /// <summary>A counting table's box is done with, as SessionEnded says how (#3592: the lid of the urn).</summary>
        public static event Action<CountingMiniGameController, CountingSessionEnd> SessionClosed;

        /// <summary>Beendet die Sitzung von außen. Interrupted: der Zettel auf dem Tisch geht nicht zurück in die Urne.</summary>
        public void EndSession(CountingSessionEnd end)
        {
            if (!IsSessionActive)
            {
                return;
            }

            IsSessionActive = false;
            m_Mode = Mode.None;
            HoverOption = -1;
            if (m_Current != null)
            {
                if (end != CountingSessionEnd.Interrupted && m_Batch != null && !m_Batch.IsClosed)
                {
                    m_Batch.PutBack(m_CurrentOriginal);
                }

                Destroy(m_Current.gameObject);
                m_Current = null;
            }

            foreach (Ballot ballot in m_Leaving)
            {
                if (ballot != null)
                {
                    Destroy(ballot.gameObject);
                }
            }

            m_Leaving.Clear();
            SetHighlights(false);
            SessionClosed?.Invoke(this, end);
            SessionEnded?.Invoke(end);
        }

        /// <summary>
        /// Stellt die Stapel so, dass der der eigenen Option rechts liegt (Taste D) und der des
        /// Gegners links (Taste A); die ungültigen bleiben in der Mitte (S).
        /// </summary>
        public void ArrangeForOwnOption(int ownOption)
        {
            if (ownOption < 0 || ownOption >= BallotLayout.OptionCount || trays[0] == null || trays[1] == null)
            {
                return;
            }

            if (TraySide(ownOption) > TraySide(1 - ownOption))
            {
                return;
            }

            (trays[0].transform.localPosition, trays[1].transform.localPosition) = (trays[1].transform.localPosition, trays[0].transform.localPosition);
            if (trayStacks[0] != null && trayStacks[1] != null)
            {
                Vector3 a = trayStacks[0].localPosition, b = trayStacks[1].localPosition;
                trayStacks[0].localPosition = new Vector3(b.x, a.y, b.z);
                trayStacks[1].localPosition = new Vector3(a.x, b.y, a.z);
            }
        }

        #endregion

        #region Unity Event Functions

        private void Update()
        {
            if (!IsSessionActive)
            {
                return;
            }

            m_Leaving.RemoveAll(b => b == null);

            // Die Taste, die die Sitzung gestartet hat, zählt nicht schon als Eingabe.
            bool inputReady = Time.frameCount > m_StartFrame + 1 && Time.frameCount > m_UnblockedFrame && !InputBlocked;
            if (inputReady)
            {
                HandleKeys();
                if (!IsSessionActive)
                {
                    return;
                }

                HandlePointer();
            }
            else if (m_Mode != Mode.None)
            {
                CancelPointer();
            }

            if (InputBlocked)
            {
                return;
            }

            if (m_Current == null && m_Batch.Remaining > 0 && Now >= m_NextBallotAt && m_Mode == Mode.None)
            {
                SpawnNext();
            }

            // A printed sheet glides in more slowly than a ballot out of the box; once it lies still
            // it moves like every other ballot again (filing it must not feel sluggish).
            if (m_SwapArriving && m_Current != null && m_Current.State == BallotState.OnTable)
            {
                m_Current.TransitionSpeed = 1f;
                m_SwapArriving = false;
            }

            // Files itself: untouched ballots the sorter is allowed to take (AutoSorts). A
            // ballot that is not the player's own vote gets a much longer grace period
            // (autoSortOpponentDelay, #3572) - it is loot, and the sorter must not snatch it
            // out of his hands before he can decide.
            if (m_Current != null && !CurrentTouched && m_Mode == Mode.None
                && m_Current.State == BallotState.OnTable
                && Now >= m_AutoSortAt + (m_CurrentOriginal == ownOption ? 0f : Mathf.Max(0f, autoSortOpponentDelay))
                && AutoSorts(autoSortLevel, m_CurrentOriginal, ownOption))
            {
                FileCurrent(m_CurrentOriginal);
            }
        }

        #endregion

        #region Public Actions

        /// <summary>Legt den Zettel auf den Stapel von <paramref name="option"/>, wenn er dafür zählt.</summary>
        public void Sort(int option)
        {
            if (!CurrentReady)
            {
                return;
            }

            RefreshVote();
            if (m_CurrentVote != option)
            {
                Feedback(CountingFeedback.WrongTray);
                Streak = 0;
                return;
            }

            FileCurrent(option);
        }

        /// <summary>Nimmt den letzten eigenen Strich zurück.</summary>
        public void UndoInk()
        {
            if (!CurrentReady)
            {
                return;
            }

            if (!m_Current.UndoOwnStroke())
            {
                Feedback(CountingFeedback.NothingToUndo);
                return;
            }

            RefreshVote();
            Feedback(CountingFeedback.Undone);
        }

        /// <summary>Jeder Zettel liegt auf einem Stapel - das Protokoll kann unterschrieben werden.</summary>
        public bool CanSign => m_Batch != null && SpaceSigns(m_Current != null, m_Batch.CanClose);

        /// <summary>
        /// Unterschreibt das Protokoll, sobald jeder Zettel auf einem Stapel liegt (beendet die
        /// Sitzung mit Signed). Keine Rückfrage: Wie die Stapel aussehen, fragt an der Abgabe
        /// niemand mehr nach (#3574).
        /// </summary>
        public void Sign()
        {
            if (!CanSign)
            {
                Feedback(CountingFeedback.CannotSign);
                return;
            }

            m_Batch.TryClose();
            EndSession(CountingSessionEnd.Signed);
        }

        /// <summary>
        /// [W]: throws the ballot on the table away and lays one from the player's pocket in its
        /// place - already marked for <see cref="ownOption"/> and, from here on, indistinguishable
        /// from a ballot a voter handed in: it has no invalid slot, no mark, nothing that could come
        /// out later. It is worth what a cleanly erased and re-crossed ballot is worth, only at once.
        /// The only limit is what the player carries (<see cref="swapSheets"/>, #3631) - the rest is
        /// at the printer in the management office.
        ///
        /// The swapped ballot is destroyed, not filed: it lands on no pile, so the number of ballots
        /// still matches the record and there is nothing left over to tidy up.
        /// </summary>
        public bool SwapSheet()
        {
            if (!CurrentReady || m_Mode != Mode.None)
            {
                return false;
            }

            RefreshVote();
            if (!CanSwap(swapSheets, m_CurrentVote, ownOption))
            {
                // Pressed on a ballot that is a vote for the player already: say so instead of
                // silently eating the key - and keep the sheet.
                if (swapSheets > 0 && m_CurrentVote == ownOption)
                {
                    Feedback(CountingFeedback.SwapPointless);
                }

                return false;
            }

            swapSheets--;
            ThrowAway(m_Current);
            m_Current = null;
            Spawn(ownOption, SwapSheetSpot, SwapSeconds);

            // The sorter must not snatch the printed sheet away before it has even landed.
            m_AutoSortAt = Now + SwapSeconds + autoSortDelay + 0.25f;
            Feedback(CountingFeedback.Swapped);

            // A sheet sliding in from your own side is a hand movement like any other: the
            // supervisor must not see it, which is the one thing the print run does not buy.
            Suspicious?.Invoke();
            return true;
        }

        #endregion

        #region Rules

        /// <summary>
        /// What the sorter files by itself at <paramref name="sortLevel"/> (UpgradeEffects.SortLevel):
        /// <paramref name="ballot"/> is what came out of the box (<see cref="CountingBatch.Invalid"/>
        /// for an invalid or a blank one), <paramref name="ownOption"/> the player's option.
        ///
        /// The sorter takes away only what is already decided. Everything still worth something by
        /// hand stays. That is the correction of #3543: it used to file invalid ballots too, as long
        /// as the invalid pile had room, and those are the two best ballots of the night - an invalid
        /// one can be rubbed out, a blank one is a single cross away from a vote for the player. Both
        /// are loot, so neither is ever filed, at no level.
        /// </summary>
        public static bool AutoSorts(int sortLevel, int ballot, int ownOption)
        {
            // Without a known own option the sorter cannot tell whose vote it is holding.
            if (sortLevel <= 0 || ownOption < 0 || ballot == CountingBatch.Invalid)
            {
                return false;
            }

            // Level 1 clears away your own votes - there is nothing to gain on those anyway. Level 2
            // the opponent's as well, which is a real decision: those are the ones worth faking.
            return ballot == ownOption || sortLevel >= 2;
        }

        /// <summary>
        /// What the leave key does at the table (#3632): it signs when there is no ballot on the
        /// table and the box can be closed (everything filed), otherwise it gets the player up.
        /// </summary>
        public static bool SpaceSigns(bool ballotOnTable, bool boxCanClose)
        {
            return !ballotOnTable && boxCanClose;
        }

        /// <summary>
        /// Whether [W] may swap: there has to be a ready-made ballot left in the pocket, and the ballot on the table
        /// must not count for the player already - a sheet spent on a vote you have got anyway buys
        /// nothing. The opponent's, invalid and blank ballots are all fair game.
        /// </summary>
        public static bool CanSwap(int sheetsLeft, int currentVote, int ownOption)
        {
            return sheetsLeft > 0 && ownOption >= 0 && currentVote != ownOption;
        }

        #endregion

        #region Input

        /// <summary>Die Taste zum Aufstehen (mit Gamepad-B) - und zum Unterschreiben einer fertigen Urne (#3632).</summary>
        public const Key LeaveKey = Key.Space;

        /// <summary>Die Taste, die den liegenden Zettel gegen einen aus der Tasche tauscht (#3632): direkt über S.</summary>
        public const Key SwapKey = Key.W;

        private void HandleKeys()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            if ((keyboard != null && keyboard[LeaveKey].wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
            {
                // Fertig sortiert: unterschreiben - der Tisch lässt den Spieler danach von selbst
                // aufstehen. Sonst aufstehen, die Urne bleibt, wie sie ist.
                if (CanSign && m_Mode == Mode.None)
                {
                    Sign();
                }
                else
                {
                    EndSession(CountingSessionEnd.Left);
                }

                return;
            }

            if (keyboard == null)
            {
                return;
            }

            if (m_Mode != Mode.None)
            {
                return;
            }

            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            {
                Sort(TrayAt(-1));
            }
            else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                Sort(TrayAt(1));
            }
            else if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
            {
                Sort(TrayAt(0));
            }
            else if (keyboard[SwapKey].wasPressedThisFrame)
            {
                SwapSheet();
            }
            else if (keyboard.backspaceKey.wasPressedThisFrame)
            {
                UndoInk();
            }
        }

        private void HandlePointer()
        {
            Mouse mouse = Mouse.current;
            Pointer pointer = Pointer.current;
            if (pointer == null || m_Camera == null)
            {
                return;
            }

            Ray ray = ToLocalRay(m_Camera.ScreenPointToRay(pointer.position.ReadValue()));
            UpdateHover(ray);

            if (m_Mode == Mode.None)
            {
                // Klicks auf Knöpfe im HUD (Unterschreiben) sind nicht für den Tisch.
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }

                if (mouse != null && mouse.rightButton.wasPressedThisFrame)
                {
                    BeginErase(ray);
                }
                else if (pointer.press.wasPressedThisFrame)
                {
                    BeginPointer(ray);
                }

                return;
            }

            if (m_Current == null)
            {
                CancelPointer();
                return;
            }

            bool held = m_Mode == Mode.Erase ? mouse != null && mouse.rightButton.isPressed : pointer.press.isPressed;
            if (held)
            {
                ContinuePointer(ray);
            }
            else
            {
                EndPointer(ray);
            }
        }

        private void UpdateHover(Ray ray)
        {
            HoverOption = -1;
            Hover = CountingHover.None;
            if (!CurrentReady || m_Mode == Mode.Drag || !m_Current.HitTest(ray, out _, out Vector2 uv))
            {
                return;
            }

            if (IsGrip(uv))
            {
                Hover = CountingHover.Edge;
                return;
            }

            HoverOption = OptionAt(uv, PenReach);
            Hover = HoverOption >= 0 ? CountingHover.Circle : CountingHover.Paper;
        }

        private static bool IsGrip(Vector2 uv) => uv.x < GripMargin || uv.x > 1f - GripMargin || uv.y < GripMargin || uv.y > 1f - GripMargin;

        private void BeginPointer(Ray ray)
        {
            if (!CurrentReady)
            {
                return;
            }

            // Ein Klick auf einen Stapel legt den Zettel dorthin.
            Vector3 table = TablePoint(ray);
            for (int i = 0; i < trays.Length; i++)
            {
                if (trays[i] != null && trays[i].Contains(table))
                {
                    Sort(TrayOption(i));
                    return;
                }
            }

            if (!m_Current.HitTest(ray, out Vector3 world, out Vector2 uv))
            {
                return;
            }

            if (IsGrip(uv))
            {
                m_Current.BeginDrag(world);
                m_Mode = Mode.Drag;
                return;
            }

            BeginPen(OptionAt(uv, PenReach), uv);
        }

        private void BeginPen(int option, Vector2 uv)
        {
            if (stampMarks && option >= 0)
            {
                if (!IsMarked(option))
                {
                    m_Current.BeginOwnStroke();
                    m_Current.StampCross(option);
                    m_Tampered = true;
                    RefreshVote();
                    Suspicious?.Invoke();
                }

                return;
            }

            m_PaintOption = option;
            m_Current.BeginOwnStroke();
            m_Tampered = true;
            m_Current.BeginStroke(uv);
            m_LastUV = uv;
            m_Mode = Mode.Paint;
            Suspicious?.Invoke();
        }

        private void BeginErase(Ray ray)
        {
            if (!CurrentReady || !m_Current.HitTest(ray, out _, out Vector2 uv))
            {
                return;
            }

            m_Mode = Mode.Erase;
            m_LastUV = uv;
            m_LastEraseTime = Now;
            m_EraseSpeed = 0f;
            EraseSpeed01 = 0f;
            // The wider eraser also smears over a wider area - that is the price of level 1.
            m_Current.BeginSmearZone(smearMarginPx * Mathf.Max(0.1f, eraserRadiusFactor));
        }

        /// <summary>
        /// Reibt von der letzten Stelle bis <paramref name="uv"/>: langsam geht die Tinte sauber weg,
        /// zu schnell verschmiert sie in Reibrichtung über den Zettel.
        /// </summary>
        private void Erase(Vector2 uv)
        {
            float now = Now;
            float dt = Mathf.Max(0.001f, now - m_LastEraseTime);
            Vector2 px = new Vector2((uv.x - m_LastUV.x) * BallotLayout.TexWidth, (uv.y - m_LastUV.y) * BallotLayout.TexHeight);
            float distance = px.magnitude;

            // Geglättetes Tempo: ein einzelner Ruckler der Maus verschmiert noch nichts.
            m_EraseSpeed = Mathf.Lerp(m_EraseSpeed, distance / dt, 1f - Mathf.Exp(-dt / 0.12f));

            // Both thresholds and the radius are the ones of the eraser the player bought (#3543).
            float safe = SafeEraseSpeed;
            float radius = EraserRadius;
            EraseSpeed01 = m_EraseSpeed / safe;
            m_LastEraseTime = now;

            float smear = Mathf.Clamp01((m_EraseSpeed - safe) / Mathf.Max(1f, SmearEraseSpeed - safe));
            bool smearing = m_EraseSpeed > safe && distance > 0.5f;
            Vector2 dir = distance > 0.001f ? px / distance : Vector2.zero;

            bool changed = false, smeared = false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / 4f));
            float amount = eraseRate * dt / steps * (smearing ? 1f - 0.7f * smear : 1f);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 at = Vector2.Lerp(m_LastUV, uv, i / (float)steps);
                if (smearing)
                {
                    // Zu schnell: die Tinte unter dem Radierer wird mitgezogen - nur dort, wo Tinte war.
                    smeared |= m_Current.SmearAt(at, dir, 2f + 5f * smear, radius * 0.8f, 0.7f + 0.25f * smear, 0.06f + 0.94f * smear * smear);
                }

                changed |= m_Current.EraseInk(at, radius, amount);
            }

            m_LastUV = uv;
            if (smeared)
            {
                LastSmearTime = now;
                if (LastFeedback != CountingFeedback.Smeared || now - LastFeedbackTime > 1.2f)
                {
                    Feedback(CountingFeedback.Smeared);
                }
            }

            if (changed || smeared)
            {
                m_Tampered = true;
                RefreshVote();
                Suspicious?.Invoke();
            }
        }

        private void ContinuePointer(Ray ray)
        {
            switch (m_Mode)
            {
                case Mode.Paint:
                    if (m_Current.PlanePoint(ray, out _, out Vector2 uv))
                    {
                        uv = new Vector2(Mathf.Clamp(uv.x, 0.02f, 0.98f), Mathf.Clamp(uv.y, 0.02f, 0.98f));
                        m_Current.PaintStroke(m_LastUV, uv);
                        m_LastUV = uv;
                        RefreshVote();
                    }

                    Suspicious?.Invoke();
                    break;

                case Mode.Erase:
                    if (m_Current.PlanePoint(ray, out _, out Vector2 eraseUV))
                    {
                        Erase(eraseUV);
                    }

                    break;

                case Mode.Drag:
                {
                    Vector3 p = DragPoint(ray);
                    m_Current.DragTo(p);
                    for (int i = 0; i < trays.Length; i++)
                    {
                        if (trays[i] != null)
                        {
                            trays[i].SetHighlight(trays[i].Contains(p));
                        }
                    }

                    break;
                }
            }
        }

        private void EndPointer(Ray ray)
        {
            Mode mode = m_Mode;
            m_Mode = Mode.None;
            SetHighlights(false);

            if (mode == Mode.Paint)
            {
                RefreshVote();
                if (m_PaintOption >= 0 && m_Current.HasOwnInk(m_PaintOption) && m_CurrentVote != ExpectedVoteWithCross(m_PaintOption))
                {
                    Feedback(CountingFeedback.CrossUnfinished);
                }

                m_PaintOption = -1;
                return;
            }

            if (mode == Mode.Erase)
            {
                EraseSpeed01 = 0f;
                RefreshVote();
                return;
            }

            Vector3 p = DragPoint(ray);
            for (int i = 0; i < trays.Length; i++)
            {
                if (trays[i] != null && trays[i].Contains(p))
                {
                    RefreshVote();
                    if (m_CurrentVote != TrayOption(i))
                    {
                        Feedback(CountingFeedback.WrongTray);
                        Streak = 0;
                        m_Current.EndDrag(CenterOrigin, BallotState.OnTable);
                        return;
                    }

                    FileCurrent(TrayOption(i));
                    return;
                }
            }

            m_Current.EndDrag(CenterOrigin, BallotState.OnTable);
        }

        private void CancelPointer()
        {
            if (m_Mode == Mode.Drag && m_Current != null)
            {
                m_Current.EndDrag(CenterOrigin, BallotState.OnTable);
            }

            if (m_Mode == Mode.Paint || m_Mode == Mode.Erase)
            {
                RefreshVote();
            }

            m_Mode = Mode.None;
            m_PaintOption = -1;
            EraseSpeed01 = 0f;
            SetHighlights(false);
        }

        #endregion

        #region Ballots

        /// <summary>Der Kreis einer Option auf dem Zettel auf dem Tisch, in dessen Reichweite <paramref name="uv"/> liegt (-1: keiner).</summary>
        private int OptionAt(Vector2 uv, float reach)
        {
            if (m_Current == null) return -1;
            Vector2 px = new Vector2(uv.x * BallotLayout.TexWidth, uv.y * BallotLayout.TexHeight);
            for (int o = 0; o < BallotLayout.OptionCount; o++)
            {
                if ((px - m_Current.Paint.CircleCenterPx(o)).magnitude <= BallotLayout.CircleRadiusPx * reach)
                {
                    return o;
                }
            }

            return -1;
        }

        /// <summary>
        /// Wofür der Zettel zählen würde, wenn bei <paramref name="option"/> ein fertiges Kreuz steht:
        /// ungültig, wenn der Wähler schon die andere Option angekreuzt hat, sonst diese Option.
        /// </summary>
        public int ExpectedVoteWithCross(int option)
        {
            for (int o = 0; o < BallotLayout.OptionCount; o++)
            {
                if (o != option && IsMarked(o))
                {
                    return CountingBatch.Invalid;
                }
            }

            return option;
        }

        private void FileCurrent(int option)
        {
            Ballot ballot = m_Current;
            m_Current = null;
            m_Mode = Mode.None;
            m_Batch.File(option, m_CurrentOriginal);
            UpdateStacks();
            Streak = Now - LastFiledTime < 2.5f ? Streak + 1 : 1;
            LastFiledTime = Now;
            Feedback(CountingFeedback.Filed);
            BallotFiled?.Invoke(option);
            SendAway(ballot, TrayPoint(option));
            m_NextBallotAt = Now + 0.08f;
        }

        private void SpawnNext()
        {
            if (!m_Batch.TryTakeNext(out int ballot))
            {
                return;
            }

            Spawn(ballot, urnSpot != null ? Local(urnSpot) : CenterOrigin);
            m_AutoSortAt = Now + autoSortDelay + 0.25f;
        }

        /// <summary>
        /// Where the player's printed sheets come in from: just off the near edge of the table, his
        /// own side. The ballots out of the box fly in from the urnSpot, so a swap never looks like
        /// the next ballot arriving.
        /// </summary>
        private Vector3 SwapSheetSpot
        {
            get
            {
                Vector3 c = CenterOrigin;
                return new Vector3(c.x, c.y, c.z - paper.height * 1.3f);
            }
        }

        /// <summary>
        /// Swipes a ballot off the near edge of the table, down out of sight, and destroys it. It
        /// lands on no pile and leaves nothing behind: as far as the record is concerned the swapped
        /// ballot never existed, so there is nothing left to tidy up later.
        /// </summary>
        private void ThrowAway(Ballot ballot)
        {
            if (ballot == null)
            {
                return;
            }

            Vector3 away = SwapSheetSpot;
            away = new Vector3(away.x, away.y - 0.45f, away.z - paper.height * 0.4f);

            // Ballot.EndDrag flies in dropTime (a flick of the wrist); stretched to SwapSeconds so
            // the throw and the sheet gliding in are one movement the player can follow.
            float drop = Mathf.Clamp(Vector3.Distance(ballot.VisibleCenter, away) / Mathf.Max(0.01f, feel.returnSpeed), feel.dropTime.x, feel.dropTime.y);
            ballot.TransitionSpeed = drop / SwapSeconds;

            m_Leaving.Add(ballot);
            if (ballot.State != BallotState.Dragging)
            {
                ballot.BeginDrag(ballot.VisibleCenter);
            }

            ballot.EndDrag(away, BallotState.Done, () => Destroy(ballot.gameObject));
        }

        /// <summary>
        /// Puts a ballot on the table. <paramref name="seconds"/> above 0 stretches its flight in
        /// (the printed sheet of a swap takes longer than one out of the box).
        /// </summary>
        private void Spawn(int ballot, Vector3 from, float seconds = 0f)
        {
            var go = new GameObject("CountedBallot");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            var sheet = go.AddComponent<Ballot>();
            sheet.Init(paper, feel, paperFront, paperBack, SurfaceHeight, CenterOrigin, m_Shuffle.Next(difficulty, misprint));
            if (ballot == CountingBatch.Invalid)
            {
                PaintSpoiled(sheet.Paint);
            }
            else
            {
                BallotMarks.PaintCross(sheet.Paint, ballot, feel.brushRadiusPx);
            }

            // Was jetzt drauf ist, ist vom Wähler. A printed sheet is no exception: its cross counts
            // as the voter's ink, which is what makes it indistinguishable from a real ballot.
            sheet.MarkOriginal();
            if (seconds > 0f)
            {
                sheet.TransitionSpeed = ArriveSeconds / seconds;
                m_SwapArriving = true;
            }

            sheet.ArriveOnTable(new Vector3(from.x, tableHeight + 0.12f, from.z));
            m_Current = sheet;
            m_Tampered = false;
            m_CurrentOriginal = ballot;
            RefreshVote();
        }

        /// <summary>
        /// Ein verdorbener Zettel, wie Wähler sie abgeben: zwei Kreuze, gar keins oder ein Kreuz mit
        /// Gekritzel - an Tagen mit Fehldruck auch mal ein Kreuz beim dritten Kandidaten, der nicht
        /// zur Wahl steht (der gehört damit auf den Stapel der ungültigen).
        /// </summary>
        private void PaintSpoiled(BallotPaintSurface paint)
        {
            float roll = UnityEngine.Random.value;
            if (paint.Print.Misprint && roll < 0.3f)
            {
                BallotMarks.PaintCross(paint, BallotLayout.MisprintOption, feel.brushRadiusPx);
                return;
            }

            if (roll < 0.5f)
            {
                for (int option = 0; option < BallotLayout.OptionCount; option++)
                {
                    BallotMarks.PaintCross(paint, option, feel.brushRadiusPx);
                }
            }
            else if (roll < 0.75f)
            {
                BallotMarks.PaintCross(paint, UnityEngine.Random.Range(0, BallotLayout.OptionCount), feel.brushRadiusPx);
                BallotMarks.PaintScribble(paint, feel.brushRadiusPx, UnityEngine.Random.value);
            }

            // Sonst bleibt er leer: kein Kreuz.
        }

        /// <summary>Lässt einen fertigen Zettel zu <paramref name="target"/> fliegen und dort verschwinden.</summary>
        private void SendAway(Ballot ballot, Vector3 target)
        {
            if (ballot == null)
            {
                return;
            }

            m_Leaving.Add(ballot);
            if (ballot.State != BallotState.Dragging)
            {
                ballot.BeginDrag(ballot.VisibleCenter);
            }

            ballot.EndDrag(target, BallotState.Done, () => Destroy(ballot.gameObject));
        }

        /// <summary>Wertet das Kreuz des Zettels auf dem Tisch neu aus.</summary>
        private void RefreshVote()
        {
            if (m_Current == null)
            {
                return;
            }

            BallotResult result = BallotValidator.Evaluate(m_Current.Paint, validation);
            m_CurrentVote = result.IsValid ? result.option : CountingBatch.Invalid;
            m_CurrentVerdict = result.verdict;

            // Verschmiert: so zählt der Zettel für niemanden mehr.
            m_CurrentSmeared = m_Current.SmearedPixels >= smearInvalidPixels;
            if (m_CurrentSmeared)
            {
                m_CurrentVote = CountingBatch.Invalid;
            }
        }

        private void Feedback(CountingFeedback feedback)
        {
            LastFeedback = feedback;
            LastFeedbackTime = Now;
            FeedbackGiven?.Invoke(this, feedback);
        }

        /// <summary>Every feedback of every counting table as it comes (#3592: the sounds of filing right or wrong).</summary>
        public static event Action<CountingMiniGameController, CountingFeedback> FeedbackGiven;

        #endregion

        #region Trays

        /// <summary>Die Option des Fachs mit Index <paramref name="index"/> (das letzte ist das der ungültigen).</summary>
        public static int TrayOption(int index) => index < BallotLayout.OptionCount ? index : CountingBatch.Invalid;

        private static int TrayIndex(int option) => option == CountingBatch.Invalid ? BallotLayout.OptionCount : option;

        /// <summary>Der Stapel links (-1), in der Mitte (0) oder rechts (1) - nach seiner Lage auf dem Tisch.</summary>
        public int TrayAt(int side)
        {
            int best = CountingBatch.Invalid;
            float bestX = side < 0 ? float.MaxValue : float.MinValue;
            for (int i = 0; i < trays.Length; i++)
            {
                if (trays[i] == null)
                {
                    continue;
                }

                if (side == 0)
                {
                    if (TrayOption(i) == CountingBatch.Invalid)
                    {
                        return CountingBatch.Invalid;
                    }

                    continue;
                }

                float x = Local(trays[i].transform).x;
                if ((side < 0 && x < bestX) || (side > 0 && x > bestX))
                {
                    bestX = x;
                    best = TrayOption(i);
                }
            }

            return best;
        }

        /// <summary>Die Lage des Stapels (lokaler Raum, x links/rechts).</summary>
        public float TraySide(int option)
        {
            DropZone tray = trays[TrayIndex(option)];
            return tray != null ? Local(tray.transform).x : 0f;
        }

        /// <summary>Die Ablage für <paramref name="option"/> (für das HUD).</summary>
        public DropZone TrayFor(int option) => trays[TrayIndex(option)];

        private Vector3 TrayPoint(int option)
        {
            DropZone tray = trays[TrayIndex(option)];
            Vector3 p = tray != null ? Local(tray.transform) : CenterOrigin;
            return new Vector3(p.x, tableHeight + paper.restOffset, p.z);
        }

        private void UpdateStacks()
        {
            if (m_Batch == null)
            {
                return;
            }

            for (int i = 0; i < trayStacks.Length; i++)
            {
                Transform stack = trayStacks[i];
                if (stack == null)
                {
                    continue;
                }

                int count = m_Batch.Pile(TrayOption(i));
                stack.gameObject.SetActive(count > 0);
                float h = Mathf.Max(0.002f, count * stackSheetHeight);
                Vector3 scale = stack.localScale;
                stack.localScale = new Vector3(scale.x, h, scale.z);
                Vector3 pos = stack.localPosition;
                stack.localPosition = new Vector3(pos.x, tableHeight + h * 0.5f, pos.z);
            }
        }

        private void SetHighlights(bool on)
        {
            foreach (DropZone tray in trays)
            {
                if (tray != null)
                {
                    tray.SetHighlight(on);
                }
            }
        }

        #endregion

        #region Local Space

        public Vector3 CenterOrigin
        {
            get
            {
                Vector3 c = centerZone != null ? Local(centerZone.transform) : Vector3.zero;
                return new Vector3(c.x, tableHeight + paper.restOffset, c.z);
            }
        }

        private Vector3 Local(Transform t) => transform.InverseTransformPoint(t.position);

        public Ray ToLocalRay(Ray worldRay)
        {
            return new Ray(transform.InverseTransformPoint(worldRay.origin), transform.InverseTransformVector(worldRay.direction));
        }

        public float SurfaceHeight(float x, float z) => tableHeight;

        private Vector3 TablePoint(Ray ray) => PointAtHeight(ray, tableHeight);

        private Vector3 DragPoint(Ray ray) => PointAtHeight(ray, tableHeight + feel.liftHeight);

        private static Vector3 PointAtHeight(Ray ray, float h)
        {
            if (Mathf.Abs(ray.direction.y) < 1e-5f)
            {
                return new Vector3(ray.origin.x, h, ray.origin.z);
            }

            Vector3 p = ray.GetPoint((h - ray.origin.y) / ray.direction.y);
            p.y = h;
            return p;
        }

        #endregion
    }
}
