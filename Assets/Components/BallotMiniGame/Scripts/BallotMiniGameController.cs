using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Rundenablauf des Wahlzettel-Minigames: Timer, Wertung, Zettel-Nachschub und HUD.
    ///
    /// Alles wird im lokalen Raum dieses Objekts gerechnet (Tisch = lokale XZ-Ebene in
    /// Höhe tableHeight). Dadurch läuft das Minigame auch gedreht und skaliert, z.B. auf
    /// dem Tisch einer Wahlkabine. Gespielt wird in einer Session: BeginSession mit der
    /// Kamera, durch die geschaut wird; sie endet mit SessionEnded.
    ///
    /// In der Wahlkabine (autoStart aus) ist die Session ein kurzer Versuch: Der Timer
    /// läuft ab BeginSession in Echtzeit. Leertaste / Gamepad-B vor Ablauf verlässt die
    /// Kabine (Left, siehe LeavePressed); läuft die Zeit ab, ist der Spieler erwischt, sieht kurz
    /// "Erwischt - Stimmen verfallen" und die Session endet von selbst (Caught).
    /// In der Test-Szene (autoStart an) startet der Timer mit dem ersten Griff und nach
    /// Ablauf beginnt ein Klick eine neue Runde.
    ///
    /// Hilfen (vom Spiel vor BeginSession gesetzt, z. B. durch Upgrades): stampMarks setzt
    /// das Kreuz mit einem Klick statt zu malen, autoFold faltet den Zettel von selbst,
    /// sobald er fertig angekreuzt ist (Stempel: sofort, Malen: nach dem Strich, sobald
    /// das Kreuz gültig ist; sonst faltet ein Klick), preparedBallots legt zu Beginn der Session so viele fertig angekreuzte
    /// (preparedOption) und gefaltete Zettel auf den Tisch, die nur noch in die Urne müssen.
    ///
    /// Stapel (ballotStack, BallotStack): So viele Zettel gibt ein Besuch überhaupt her - die
    /// vorbereiteten gehören dazu. Liegt der letzte in der Urne, endet die Session von selbst
    /// wie ein normales Verlassen (Left). 0 = unbegrenzt (Test-Szene).
    ///
    /// Serie (Wahlkabine): Jede eigene gültige Stimme (ownOption) startet ein Zeitfenster;
    /// kommt die nächste rechtzeitig, wächst der Multiplikator (Streak, BallotStreak).
    /// Abgerechnet wird am Ende: der beste Multiplikator des Besuchs gilt für alle eigenen
    /// Stimmen (RewardUnits in der Zusammenfassung) - Geld macht das Spiel daraus.
    ///
    /// Fehldruck (misprint): Auf den Zetteln steht eine Zeile mehr - ein dritter Kandidat, der
    /// gar nicht zur Wahl steht. Ein Kreuz bei ihm macht den Zettel ungültig.
    ///
    /// Druck des nächsten Zettels (nextPrint, BallotShuffle): Er steht schon fest, solange der
    /// Zettel noch auf dem Stapel liegt, und die Oberseite des Stapels zeigt genau ihn
    /// (ApplyStackTexture). Dadurch liegt jeder Zettel von der ersten Bildwiederholung an
    /// richtig da - nichts wechselt mehr, wenn der nächste nachrückt. Gemischt kommt nie
    /// zweimal hintereinander dieselbe Reihenfolge.
    /// </summary>
    public class BallotMiniGameController : MonoBehaviour
    {
        enum RoundState { Waiting, Running, Finished }

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        /// <summary>So lange steht "Erwischt" da, bevor die Session von selbst endet (Echtzeit).</summary>
        const float CaughtMessageDuration = 1.5f;

        /// <summary>So lange fällt der letzte Zettel noch, bevor die Session von selbst endet (Echtzeit).</summary>
        const float StackEmptyDelay = 0.6f;

        [Header("Runde")]
        public float roundDuration = 60f;
        [Tooltip("So viele Zettel gibt ein Besuch heraus (vorbereitete Zettel zählen dazu). 0 = unbegrenzt.")]
        [Min(0)] public int ballotStack;
        [Tooltip("Anzahl der Zettel, die der Stapel zu Beginn zeigt.")]
        public int stackSheets = 50;
        public int minStackSheets = 6;
        public float sheetThickness = 0.0012f;

        [Tooltip("Dicke eines Zettels im begrenzten Stapel (ballotStack > 0): Der Stapel zeigt genau die Zettel, die der Besuch noch hergibt, und ist leer, wenn alle heraus sind.")]
        [Min(0.0005f)]
        public float limitedSheetThickness = 0.004f;

        [Header("Hilfen")]
        [Tooltip("Ein Klick in eine Zeile des Zettels stempelt das Kreuz - kein Malen.")]
        public bool stampMarks;
        [Tooltip("Der Zettel faltet sich von selbst, sobald er fertig angekreuzt ist; ein Klick faltet einen anders bemalten.")]
        public bool autoFold;
        [Tooltip("Tempo der Übergänge (Einrasten, Falten, Einwerfen), solange stampMarks oder autoFold an ist. 1 = normal.")]
        [Min(1f)] public float helperTransitionSpeed = 2.5f;
        [Tooltip("So viele fertige, gefaltete Zettel fliegen zu Beginn einer Session auf den Tisch.")]
        [Min(0)] public int preparedBallots;
        [Tooltip("Die Option (Zeile), die auf den vorbereiteten Zetteln angekreuzt ist.")]
        public int preparedOption;
        [Tooltip("Abstand der Ruheposition vorbereiteter Zettel von der Tischmitte nach hinten (lokales z).")]
        public float preparedRowZ = 0.64f;
        [Tooltip("Abstand der vorbereiteten Zettel nebeneinander (lokales x).")]
        public float preparedSpacing = 0.46f;
        [Tooltip("Höchstens so viele vorbereitete Zettel liegen nebeneinander, weitere kommen versetzt obendrauf.")]
        [Min(1)] public int preparedPerRow = 3;

        [Header("Zettel")]
        [Tooltip("Wie schwer die Zettel zu lesen sind: normal, gemischte Reihenfolge, gemischt als Schwarz-Weiß-Kopie.")]
        public BallotDifficulty difficulty = BallotDifficulty.Normal;
        [Tooltip("Fehldruck: eine Zeile mehr mit einem dritten Kandidaten, der nicht zur Wahl steht - ein Kreuz bei ihm macht den Zettel ungültig.")]
        public bool misprint;

        [Header("Serie")]
        [Tooltip("Die Option (Zeile), deren gültige Stimmen die Serie tragen (die Partei des Spielers). -1 = jede gültige Stimme.")]
        public int ownOption = -1;
        [Tooltip("So viele Sekunden hat die nächste eigene Stimme, damit die Serie hält.")]
        public float streakWindow = BallotStreak.DefaultWindow;
        [Tooltip("So viel mehr zählt jede weitere Stimme der Serie (×1, ×1,25, ...).")]
        public float streakStep = BallotStreak.DefaultStep;
        [Tooltip("Höchster Multiplikator der Serie; er gilt am Ende für alle eigenen Stimmen des Besuchs.")]
        public float streakMaxMultiplier = BallotStreak.DefaultMaxMultiplier;

        [Header("Gefühl und Physik")]
        public PaperSettings paper = new PaperSettings();
        public BallotFeelSettings feel = new BallotFeelSettings();
        public BallotValidationSettings validation = new BallotValidationSettings();

        [Header("Szene")]
        public float tableHeight = 0f;
        public Transform stackBody;
        public Renderer stackTop;
        public DropZone centerZone;
        public DropZone urnZone;
        public Renderer urnBody;
        public Transform urnSlot;
        public GameObject foldHints;
        public Material paperFront;
        public Material paperBack;

        [Header("Session")]
        [Tooltip("Startet beim Laden selbst eine Session (Test-Szene). Aus, wenn das Spiel die Session startet (Wahlkabine).")]
        public bool autoStart = true;

        /// <summary>
        /// The clock the GAMEPLAY timings run on (#3488). Off, everything here runs in real
        /// time - right for the standalone test scene, where there is no game speed. On, the
        /// timings follow Time.timeScale like the rest of the game, which is what the game
        /// wants for two reasons: they stop in the pause instead of ticking on behind the
        /// card, and a measurement run may speed the whole game up without this minigame
        /// silently keeping its own pace.
        ///
        /// Purely visual timings (fades, tickers, the result screen) stay in real time on
        /// purpose: a frozen screen should still be readable.
        /// </summary>
        public bool scaledTime;

        /// <summary>The clock of the gameplay timings - scaled or real, see <see cref="scaledTime"/>.</summary>
        private float Now => scaledTime ? Time.time : Time.unscaledTime;

        /// <summary>The step of the gameplay timings - scaled or real, see <see cref="scaledTime"/>.</summary>
        private float Delta => scaledTime ? Time.deltaTime : Time.unscaledDeltaTime;

        public BallotInput input;
        [Tooltip("Kamerapose über dem Tisch, zu der die Spielerkamera fährt.")]
        public Transform cameraPoint;
        public float cameraFieldOfView = 40f;
        [Tooltip("Wird nur während einer Session gezeigt. Leer = HUD bleibt, wie es ist.")]
        public GameObject hud;
        [Tooltip("Eigenes HUD (Timer, Zähler, Hinweis) zeigen. Aus, wenn das Spiel ein eigenes Kabinen-HUD darüberlegt.")]
        public bool showBuiltInHud = true;

        [Header("HUD")]
        public Text timerText;
        public Text validText;
        public Text invalidText;
        public Text hintText;
        public Text resultText;
        [Tooltip("String-Tabelle mit allen HUD-Texten (Schlüssel siehe UpdateHud).")]
        public LocalizedStringTable textTable = new LocalizedStringTable { TableReference = "BallotMiniGame" };

        public Ballot CurrentBallot { get; private set; }

        /// <summary>Alle Zettel dieser Runde: der aktuelle, eingeworfene auf dem Weg in die Urne und vorbereitete.</summary>
        public IReadOnlyList<Ballot> Ballots => ballots;
        public bool InputAllowed => IsSessionActive && !TimerHeld && state != RoundState.Finished && Time.frameCount != resetFrame;

        public bool IsSessionActive { get; private set; }

        /// <summary>Der Timer steht (z. B. solange das Spiel eine Erklärung zeigt); Zettel lassen sich dann nicht greifen.</summary>
        public bool TimerHeld { get; private set; }

        /// <summary>Verbleibende Zeit der Runde (Sekunden).</summary>
        public float TimeLeft => timeLeft;

        public float RoundDuration => roundDuration;

        /// <summary>Die Zeit ist abgelaufen (Wahlkabine: erwischt, die Session endet gleich von selbst).</summary>
        public bool IsRoundFinished => state == RoundState.Finished;

        public int ValidVotes => validVotes;

        /// <summary>Eine eigene gültige Stimme ist in der Urne: Länge der Serie und ihr Multiplikator.</summary>
        public event Action<int, float> OwnVoteCounted;

        /// <summary>Ein ungültiger Zettel oder eine fremde Stimme ist in der Urne (true: eine Serie ist gerissen).</summary>
        public event Action<bool> WrongBallotCounted;

        /// <summary>Die Serie dieses Besuchs (Multiplikator, Zeitfenster, was die eigenen Stimmen wert sind).</summary>
        public BallotStreak Streak { get; } = new BallotStreak();

        /// <summary>Der Stapel dieses Besuchs: wie viele Zettel er noch hergibt (nie null).</summary>
        public BallotStack Stack => stack;

        public int InvalidVotes => invalidVotes;

        /// <summary>Gültige Zettel für Option <paramref name="option"/> in dieser Session.</summary>
        public int ValidFor(int option) => option >= 0 && option < validPerOption.Length ? validPerOption[option] : 0;

        /// <summary>
        /// Session vorbei: gültige und ungültige Stimmen, die gültigen je Option, und wie
        /// sie geendet hat. Die Zahlen sind die rohen Zählungen - ob sie verfallen
        /// (Caught) und für wen sie zählen, entscheidet das Spiel.
        /// </summary>
        public event Action<BallotSessionSummary> SessionEnded;
        public Vector3 CenterOrigin
        {
            get
            {
                Vector3 c = Local(centerZone.transform);
                return new Vector3(c.x, tableHeight + paper.restOffset, c.z);
            }
        }

        readonly List<Ballot> ballots = new List<Ballot>();
        /// <summary>Mischt die Zettel dieses Besuchs - nie zweimal hintereinander gleich.</summary>
        readonly BallotShuffle shuffle = new BallotShuffle();
        /// <summary>Der Druck des Zettels, der oben auf dem Stapel liegt und als Nächstes drankommt.</summary>
        BallotPrint nextPrint;
        BallotStack stack = new BallotStack(0);
        RoundState state;
        float timeLeft;
        float finishedAt;
        /// <summary>Wann die Session endet, weil der Stapel leer ist (Now); -1 = nicht.</summary>
        float stackEmptyAt = -1f;
        int validVotes, invalidVotes;

        /// <summary>Vorbereitete Zettel, die in dieser Session in der Urne gelandet sind.</summary>
        int preparedUsed;
        readonly int[] validPerOption = new int[BallotLayout.OptionCount];
        int sheetsLeft;
        int resetFrame = -1;
        GlowFrame stackGlow, foldGlowTop, foldGlowBottom, ballotGlow, urnGlow;
        StringTableHandler texts;

        void Awake()
        {
            // Lädt die Tabelle und hält sie bei einem Sprachwechsel aktuell.
            texts = new StringTableHandler(textTable);
        }

        void Start()
        {
            var glow = new Color(1f, 0.82f, 0.25f, 0.95f);
            stackGlow = GlowFrame.Create("StackGlow", transform, glow);
            foldGlowTop = GlowFrame.Create("FoldGlowTop", transform, glow, 0.025f, 0.22f);
            foldGlowBottom = GlowFrame.Create("FoldGlowBottom", transform, glow, 0.025f, 0.22f);
            ballotGlow = GlowFrame.Create("BallotGlow", transform, glow);
            urnGlow = GlowFrame.Create("UrnGlow", transform, glow, 0.04f);
            DetachOverlayHud();
            ResetRound();

            if (autoStart)
            {
                BeginSession(input != null ? input.viewCamera : null);
            }
            else
            {
                SetSessionVisuals(false);
            }
        }

        // ------------------------------------------------------------------ Session

        /// <summary>Startet eine Session; viewCamera ist die Kamera, durch die gespielt wird.</summary>
        public void BeginSession(Camera viewCamera)
        {
            if (IsSessionActive) return;
            if (input != null && viewCamera != null) input.viewCamera = viewCamera;
            IsSessionActive = true;
            ResetRound();
            // In der Wahlkabine läuft die Zeit sofort, nicht erst ab dem ersten Griff.
            if (!autoStart) state = RoundState.Running;
            SetSessionVisuals(true);
            SpawnPreparedBallots();
        }

        /// <summary>
        /// Legt den Druck des nächsten Zettels fest und zeigt ihn auf der Oberseite des Stapels.
        /// So steht schon fest, was auf dem Zettel steht, bevor er herausgegeben wird: Der
        /// Spieler sieht auf dem Stapel genau den Zettel, der gleich vor ihm liegt - nichts
        /// wechselt mehr, wenn der nächste nachrückt.
        /// </summary>
        void DrawNextPrint()
        {
            nextPrint = shuffle.Next(difficulty, misprint);
            ApplyStackTexture();
        }

        /// <summary>Die Oberseite des Stapels zeigt den Zettel, der als Nächstes drankommt.</summary>
        void ApplyStackTexture()
        {
            if (stackTop == null) return;
            var block = new MaterialPropertyBlock();
            block.SetTexture(BaseMapId, BallotLayout.TextureFor(nextPrint));
            stackTop.SetPropertyBlock(block);
        }

        /// <summary>
        /// Hält den Timer an oder lässt ihn laufen. Beim Loslassen wird die Eingabe für diesen
        /// Frame gesperrt, damit der Klick, der z. B. eine Erklärung schließt, keinen Zettel greift.
        /// </summary>
        public void HoldTimer(bool hold)
        {
            if (TimerHeld && !hold) resetFrame = Time.frameCount;
            TimerHeld = hold;
        }

        /// <summary>Verlässt die Kabine wie Leertaste / Gamepad-B - nur solange die Zeit noch läuft.</summary>
        public void RequestLeave()
        {
            if (IsSessionActive && !autoStart && state != RoundState.Finished) EndSession(BallotSessionResult.Left);
        }

        /// <summary>Beendet die Session mit dem Ergebnis result und legt einen frischen Zettel bereit.</summary>
        public void EndSession(BallotSessionResult result)
        {
            if (!IsSessionActive) return;
            // Vor ResetRound festhalten - das setzt die Zählungen zurück.
            IsSessionActive = false;
            var summary = new BallotSessionSummary(validVotes, invalidVotes, result, validPerOption,
                Streak.RewardUnits, Streak.Best, Streak.BestMultiplier, preparedUsed);
            ResetRound();
            SetSessionVisuals(false);
            SessionEnded?.Invoke(summary);
        }

        /// <summary>
        /// Ein Overlay-Canvas unter einem gedrehten Objekt (Wahlkabine) dreht sich mit und
        /// sitzt dann schief auf dem Bildschirm - als Wurzelobjekt bleibt es gerade.
        /// </summary>
        void DetachOverlayHud()
        {
            if (hud == null || hud.transform.parent == null) return;
            var canvas = hud.GetComponent<Canvas>();
            if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
            hud.transform.SetParent(null, false);
            detachedHud = true;
        }

        void OnDestroy()
        {
            texts?.Dispose();
            if (detachedHud && hud != null) Destroy(hud);
        }

        /// <summary>
        /// Text aus der String-Tabelle in der aktuellen Sprache, mit string.Format-Platzhaltern
        /// ({0}, {1}, ...). Leer, solange die Tabelle noch lädt.
        /// </summary>
        string Localized(string key, params object[] args)
        {
            string text = texts != null ? texts.GetLocalizedTextFor(key, null) : null;
            if (text == null) return "";
            return args.Length == 0 ? text : string.Format(text, args);
        }

        bool detachedHud;

        void SetSessionVisuals(bool on)
        {
            if (hud != null) hud.SetActive(on && showBuiltInHud);
            if (input != null) input.enabled = on;

            // Außerhalb einer Session läuft UpdateHud nicht - Leuchtrahmen und Falt-Hinweise
            // blieben sonst im letzten Zustand stehen.
            if (!on)
            {
                stackGlow?.SetVisible(false);
                foldGlowTop?.SetVisible(false);
                foldGlowBottom?.SetVisible(false);
                ballotGlow?.SetVisible(false);
                urnGlow?.SetVisible(false);
                if (foldHints != null) foldHints.SetActive(false);
            }
        }

        /// <summary>
        /// Die Taste zum Verlassen der Kabine: Leertaste oder Gamepad-B - nicht, solange der
        /// Timer angehalten ist (Intro beim ersten Besuch; das schließen linke Maustaste halten,
        /// Leertaste und A - die schließende Leertaste verlässt die Kabine nicht, siehe Update).
        /// Escape verlässt die Kabine nicht: Im Editor und im Browser gibt Escape den
        /// Mauszeiger frei, und danach fängt ihn das Spiel nicht wieder ein (#3491).
        /// </summary>
        public static bool LeavePressed(bool spacePressed, bool gamepadBackPressed, bool timerHeld)
        {
            return !timerHeld && (spacePressed || gamepadBackPressed);
        }

        bool CancelPressed()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            return LeavePressed(
                keyboard != null && keyboard.spaceKey.wasPressedThisFrame,
                gamepad != null && gamepad.buttonEast.wasPressedThisFrame,
                TimerHeld);
        }

        void ResetRound()
        {
            foreach (Ballot b in ballots)
            {
                if (b != null) Destroy(b.gameObject);
            }
            ballots.Clear();
            CurrentBallot = null;

            state = RoundState.Waiting;
            resetFrame = Time.frameCount;
            TimerHeld = false;
            timeLeft = roundDuration;
            stackEmptyAt = -1f;
            validVotes = invalidVotes = 0;
            preparedUsed = 0;
            Array.Clear(validPerOption, 0, validPerOption.Length);
            Streak.Window = streakWindow;
            Streak.Step = streakStep;
            Streak.MaxMultiplier = streakMaxMultiplier;
            Streak.Reset();
            // Die vorbereiteten Zettel gehören zum Stapel - sie kommen in BeginSession dazu.
            stack = new BallotStack(ballotStack, IsSessionActive ? preparedBallots : 0);
            sheetsLeft = stackSheets;
            resultText.gameObject.SetActive(false);
            // Der erste Zettel des Stapels steht fest, bevor irgendetwas davon zu sehen ist.
            shuffle.Reset();
            DrawNextPrint();
            UpdateStackVisual();
            // Zwischen zwei Besuchen bleibt der Tisch leer - solange die Abrechnung des
            // letzten Besuchs zu sehen ist, soll dort kein frischer Stapel liegen.
            if (!TableIdle)
            {
                SpawnBallot();
            }
        }

        void Update()
        {
            if (!IsSessionActive) return;

            // Der letzte Zettel des Stapels ist in der Urne: noch kurz zusehen, dann endet der
            // Besuch von selbst - genau wie ein rechtzeitiges Verlassen.
            if (stackEmptyAt > 0f)
            {
                if (Now >= stackEmptyAt)
                {
                    EndSession(BallotSessionResult.Left);
                    return;
                }

                UpdateHud();
                return;
            }

            // Erwischt ist erwischt - nach Ablauf zählt Escape nicht mehr als Verlassen.
            // Im Frame, in dem das Intro zugeht (resetFrame), gehört die Leertaste noch dem Intro.
            if (!autoStart && state != RoundState.Finished && Time.frameCount != resetFrame && CancelPressed())
            {
                EndSession(BallotSessionResult.Left);
                return;
            }

            if (state == RoundState.Running && !TimerHeld)
            {
                // Wahlkabine: Echtzeit. Test-Szene: wie bisher Spielzeit. Das Fenster der Serie läuft mit.
                float dt = autoStart ? Time.deltaTime : Delta;
                timeLeft -= dt;
                Streak.Tick(dt);
                if (timeLeft <= 0f)
                {
                    timeLeft = 0f;
                    FinishRound();
                }
            }
            else if (state == RoundState.Finished)
            {
                if (!autoStart)
                {
                    // Wahlkabine: "Erwischt" kurz zeigen, dann von selbst zurück zum Spieler.
                    if (Now - finishedAt >= CaughtMessageDuration)
                    {
                        EndSession(BallotSessionResult.Caught);
                        return;
                    }
                }
                else if (Now - finishedAt > 1f && RestartPressed())
                {
                    // Test-Szene: neue Runde.
                    ResetRound();
                }
            }

            UpdateHud();
        }

        static bool RestartPressed()
        {
            Pointer pointer = Pointer.current;
            Keyboard keyboard = Keyboard.current;
            return (pointer != null && pointer.press.wasPressedThisFrame)
                   || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame);
        }

        void FinishRound()
        {
            state = RoundState.Finished;
            finishedAt = Now;
            resultText.gameObject.SetActive(true);
        }

        void UpdateHud()
        {
            timerText.text = Mathf.CeilToInt(timeLeft).ToString();
            validText.text = Localized("valid_count", validVotes);
            invalidText.text = Localized("invalid_count", invalidVotes);

            // Jeden Frame statt einmal in FinishRound: so stimmt der Text auch, wenn die
            // Tabelle erst danach fertig lädt oder die Sprache wechselt.
            // Test-Szene: Ergebnis und "neue Runde". Wahlkabine: erwischt - die Session
            // endet nach CaughtMessageDuration von selbst, ein Klick wird nicht gebraucht.
            if (state == RoundState.Finished)
            {
                resultText.text = autoStart
                    ? Localized("result", validVotes, invalidVotes, Localized("result_new_round"))
                    : Localized("result_caught");
            }

            Ballot b = CurrentBallot;
            bool canFold = state != RoundState.Finished && b != null && b.State == BallotState.OnTable && b.HasInk;
            if (foldHints != null && foldHints.activeSelf != canFold) foldHints.SetActive(canFold);
            UpdateGlows(b, canFold);

            string hint = "";
            if (state != RoundState.Finished && b != null)
            {
                switch (b.State)
                {
                    case BallotState.OnStack: hint = Localized("hint_take_ballot"); break;
                    case BallotState.OnTable:
                        hint = b.HasInk
                            ? Localized(autoFold ? "hint_fold_click" : "hint_fold")
                            : Localized(stampMarks ? "hint_stamp" : "hint_mark");
                        break;
                    case BallotState.Folded: hint = Localized("hint_insert"); break;
                }
            }
            hintText.text = hint;
        }

        /// <summary>Leuchtrahmen zeigen, womit im aktuellen Schritt interagiert werden kann.</summary>
        void UpdateGlows(Ballot b, bool canFold)
        {
            bool playing = state != RoundState.Finished && b != null;
            const float lift = 0.003f;

            bool onStack = playing && b.State == BallotState.OnStack;
            if (onStack)
                stackGlow.SetRect(b.Origin + Vector3.up * lift, new Vector2(paper.width, paper.height));
            stackGlow.SetVisible(onStack);

            if (canFold)
            {
                b.FoldGripRect(true, out Vector3 topCenter, out Vector2 topSize);
                b.FoldGripRect(false, out Vector3 bottomCenter, out Vector2 bottomSize);
                foldGlowTop.SetRect(topCenter + Vector3.up * lift, topSize);
                foldGlowBottom.SetRect(bottomCenter + Vector3.up * lift, bottomSize);
            }
            foldGlowTop.SetVisible(canFold);
            foldGlowBottom.SetVisible(canFold);

            bool folded = playing && b.State == BallotState.Folded;
            if (folded)
                ballotGlow.SetRect(b.VisibleCenter + Vector3.up * (paper.layerGap + lift), b.VisibleSize);
            ballotGlow.SetVisible(folded);

            bool toUrn = playing && (b.State == BallotState.Folded || b.State == BallotState.DraggingFolded || PreparedWaiting);
            if (toUrn)
            {
                Bounds ub = UrnBounds;
                urnGlow.SetRect(new Vector3(ub.center.x, ub.max.y + 0.016f, ub.center.z),
                    new Vector2(ub.size.x + 0.04f, ub.size.z + 0.04f));
            }
            urnGlow.SetVisible(toUrn);
        }

        // ------------------------------------------------------------------ Ablauf

        /// <summary>Test-Szene: der Timer startet mit dem ersten Griff zum Stapel. In der Wahlkabine läuft er schon ab BeginSession.</summary>
        public void NotifyInteraction()
        {
            if (state == RoundState.Waiting) state = RoundState.Running;
        }

        /// <summary>Ein Zettel ist in der Tischmitte angekommen.</summary>
        public void OnBallotPlaced()
        {
            // Beim begrenzten Stapel zählt, was noch auf ihm liegt - nicht der Papierberg.
            if (!stack.IsLimited)
            {
                sheetsLeft = Mathf.Max(minStackSheets, sheetsLeft - 1);
            }

            UpdateStackVisual();
        }

        /// <summary>Wertet den Zettel aus, wirft ihn ein und legt den nächsten bereit.</summary>
        public void Submit(Ballot ballot)
        {
            BallotResult result = BallotValidator.Evaluate(ballot.Paint, validation);
            if (result.IsValid)
            {
                validVotes++;
                if (result.option >= 0 && result.option < validPerOption.Length) validPerOption[result.option]++;
            }
            else
            {
                invalidVotes++;
            }

            // Serie: eine eigene gültige Stimme trägt sie weiter, eine fremde reißt sie ab, ein
            // ungültiger Zettel ist neutral - das Fenster läuft einfach weiter (#3529).
            switch (BallotStreak.EffectOf(result.IsValid, result.option, ownOption))
            {
                case BallotStreak.Effect.Hit:
                    float multiplier = Streak.Hit();
                    OwnVoteCounted?.Invoke(Streak.Count, multiplier);
                    break;

                case BallotStreak.Effect.Break:
                    bool hadStreak = Streak.Count > 1;
                    Streak.Break();
                    WrongBallotCounted?.Invoke(hadStreak);
                    break;
            }

            // Ein Zettel aus der Tasche ist verbraucht - der Rest geht nach dem Besuch zurück.
            if (ballot.IsPrepared) preparedUsed++;

            Color flash = UrnFlash(result.IsValid, result.option, ownOption);
            ballot.InsertInto(Local(urnSlot), () => urnZone.Flash(flash));

            // Der Stapel: ein Zettel weniger. Nachgelegt wird nur, solange er welche hergibt.
            stack.Use();
            UpdateStackVisual();
            if (ballot == CurrentBallot)
            {
                CurrentBallot = null;
                SpawnBallot();
            }

            if (stack.IsEmpty && IsSessionActive && stackEmptyAt < 0f)
            {
                // Letzter Zettel drin: die Zeit steht, der Zettel fällt noch, dann ist der Besuch vorbei.
                HoldTimer(true);
                stackEmptyAt = Now + StackEmptyDelay;
            }
        }

        /// <summary>Die Urne leuchtet grün auf, wenn der Zettel eine Stimme für die eigene Partei ist.</summary>
        public static readonly Color UrnGood = new Color(0.25f, 0.9f, 0.35f);

        /// <summary>Die Urne leuchtet rot auf: ungültig oder eine Stimme für jemand anderen.</summary>
        public static readonly Color UrnBad = new Color(0.95f, 0.25f, 0.2f);

        /// <summary>
        /// Wie die Urne beim Einwurf aufleuchtet: grün nur für eine gültige Stimme für
        /// <paramref name="ownOption"/> (ohne eigene Partei, ownOption &lt; 0, für jede gültige),
        /// rot für einen ungültigen Zettel und für eine gültige Stimme für jemand anderen.
        /// </summary>
        public static Color UrnFlash(bool valid, int option, int ownOption)
        {
            return BallotStreak.EffectOf(valid, option, ownOption) == BallotStreak.Effect.Hit ? UrnGood : UrnBad;
        }

        /// <summary>Tempo der Übergänge für neue Zettel: mit Hilfen schneller.</summary>
        float TransitionSpeed => stampMarks || autoFold ? helperTransitionSpeed : 1f;

        /// <summary>
        /// Auto-Falten: faltet <paramref name="ballot"/>, wenn er auf dem Tisch liegt und fertig
        /// angekreuzt ist - mit Stempel reicht Tinte, gemalt muss das Kreuz gültig sein.
        /// </summary>
        public void TryAutoFold(Ballot ballot)
        {
            if (!autoFold || ballot == null || ballot.State != BallotState.OnTable || !ballot.HasInk) return;
            if (!stampMarks && !BallotValidator.Evaluate(ballot.Paint, validation).IsValid) return;
            ballot.AutoFold();
        }

        /// <summary>Ein weiterer (vorbereiteter) gefalteter Zettel liegt noch auf dem Tisch oder wird gezogen.</summary>
        bool PreparedWaiting
        {
            get
            {
                foreach (Ballot other in ballots)
                {
                    if (other != null && other != CurrentBallot
                        && (other.State == BallotState.Folded || other.State == BallotState.DraggingFolded)) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Vorbereitete Zettel: fertig angekreuzt und gefaltet, sie fliegen nacheinander von
        /// vorne (aus der Tasche des Spielers) auf den hinteren Tischrand.
        /// </summary>
        void SpawnPreparedBallots()
        {
            int option = Mathf.Clamp(preparedOption, 0, BallotLayout.OptionCount - 1);
            int perRow = Mathf.Max(1, preparedPerRow);
            // Höchstens so viele, wie der Stapel hergibt - sie gehören dazu, nicht obendrauf.
            int prepared = stack.Prepared;
            Vector3 center = CenterOrigin;
            for (int i = 0; i < prepared; i++)
            {
                int column = i % perRow;
                int layer = i / perRow;
                int inRow = Mathf.Min(perRow, prepared - layer * perRow);
                float x = (column - (inRow - 1) * 0.5f) * preparedSpacing + layer * 0.03f;
                var destination = new Vector3(center.x + x, center.y + layer * 0.006f, center.z + preparedRowZ - layer * 0.025f);
                var from = new Vector3(center.x + x * 0.3f, tableHeight + 0.9f, center.z - 0.9f);

                var go = new GameObject("PreparedBallot");
                go.transform.SetParent(transform, false);
                var ballot = go.AddComponent<Ballot>();
                // Sie kommen gefaltet an: ihr Druck ist nie zu sehen und gehört nicht in die
                // Reihenfolge des Stapels (shuffle).
                ballot.Init(paper, feel, paperFront, paperBack, SurfaceHeight, destination, BallotPrint.For(difficulty, misprint));
                ballot.TransitionSpeed = TransitionSpeed;
                ballot.PrepareFolded(option, destination, from, 0.15f + i * 0.12f);
                ballots.Add(ballot);
            }
        }

        /// <summary>Nimmt den nächsten Zettel vom Stapel - gibt er keinen mehr her, passiert nichts.</summary>
        void SpawnBallot()
        {
            if (!stack.HandOut())
            {
                return;
            }

            var go = new GameObject("Ballot");
            go.transform.SetParent(transform, false);
            var ballot = go.AddComponent<Ballot>();
            // Genau der Druck, der schon auf dem Stapel zu sehen war - der Zettel liegt von der
            // ersten Bildwiederholung an richtig da.
            ballot.Init(paper, feel, paperFront, paperBack, SurfaceHeight, StackTopOrigin(true), nextPrint);
            ballot.TransitionSpeed = TransitionSpeed;
            ballots.RemoveAll(b => b == null);
            ballots.Add(ballot);
            CurrentBallot = ballot;
            // Der herausgegebene Zettel fehlt jetzt auf dem Stapel; darunter liegt der nächste.
            DrawNextPrint();
            UpdateStackVisual();
        }

        // ------------------------------------------------------------------ Stapel und Oberflächen

        /// <summary>
        /// Wie hoch der Stapel liegt: Bei einem begrenzten Besuch genau die Zettel, die noch
        /// auf ihm liegen (dann ist er sichtbar leer, sobald alle heraus sind), sonst der
        /// Papierberg, der mit jedem Zettel ein wenig schrumpft.
        /// </summary>
        float StackHeight
        {
            get
            {
                if (TableIdle)
                {
                    return 0f;
                }

                return stack.IsLimited ? stack.OnStack * limitedSheetThickness : sheetsLeft * sheetThickness;
            }
        }

        /// <summary>Zwischen zwei Besuchen der Wahlkabine liegt nichts auf dem Tisch (Test-Szene: immer belegt).</summary>
        bool TableIdle => !IsSessionActive && !autoStart;

        /// <param name="withHandedOut">Die Höhe, auf der der gerade herausgegebene Zettel noch lag.</param>
        Vector3 StackTopOrigin(bool withHandedOut = false)
        {
            Vector3 p = Local(stackBody);
            float h = StackHeight + (withHandedOut && stack.IsLimited ? limitedSheetThickness : 0f);
            return new Vector3(p.x, tableHeight + h + paper.restOffset, p.z);
        }

        void UpdateStackVisual()
        {
            float h = StackHeight;
            bool empty = h <= 0.0001f;
            Vector3 p = Local(stackBody);
            stackBody.position = transform.TransformPoint(new Vector3(p.x, tableHeight + h * 0.5f, p.z));
            stackBody.localScale = new Vector3(paper.width, Mathf.Max(0.0001f, h), paper.height);
            Transform top = stackTop.transform;
            top.position = transform.TransformPoint(new Vector3(p.x, tableHeight + h + 0.0005f, p.z));
            top.localScale = new Vector3(paper.width, paper.height, 1f);

            // Leerer Stapel heißt leerer Tisch - kein Papier mehr, das es nicht mehr gibt.
            stackTop.enabled = !empty;
            foreach (Renderer body in stackBody.GetComponentsInChildren<Renderer>(true))
            {
                body.enabled = !empty;
            }
        }

        // ------------------------------------------------------------------ Lokaler Raum

        /// <summary>Position eines Objekts im lokalen Raum des Minigames.</summary>
        Vector3 Local(Transform t) => transform.InverseTransformPoint(t.position);

        /// <summary>Wandelt einen Welt-Strahl (Kamera) in den lokalen Raum des Minigames.</summary>
        public Ray ToLocalRay(Ray worldRay)
        {
            return new Ray(transform.InverseTransformPoint(worldRay.origin), transform.InverseTransformVector(worldRay.direction));
        }

        /// <summary>Quader der Urne im lokalen Raum (Renderer.bounds wäre in Welt-Achsen und bei Drehung falsch).</summary>
        Bounds UrnBounds
        {
            get
            {
                Bounds lb = urnBody.localBounds;
                Matrix4x4 m = transform.worldToLocalMatrix * urnBody.transform.localToWorldMatrix;
                var b = new Bounds(m.MultiplyPoint3x4(lb.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    b.Encapsulate(m.MultiplyPoint3x4(corner));
                }
                return b;
            }
        }

        /// <summary>Höhe der Unterlage, auf der das Papier aufliegt (Tisch, Stapel, Urne).</summary>
        public float SurfaceHeight(float x, float z)
        {
            return tableHeight + BoxHeights(x, z, 0.03f, 0.03f);
        }

        /// <summary>Höhe, in der ein gezogener Zettel gehalten wird. Steigt vor Hindernissen sanft an.</summary>
        public float DragHeight(float x, float z)
        {
            return tableHeight + feel.liftHeight + BoxHeights(x, z, 0.3f, 0.45f);
        }

        float BoxHeights(float x, float z, float stackMargin, float urnMargin)
        {
            Vector3 sp = Local(stackBody);
            float stack = BoxHeight(x, z, sp.x, sp.z, paper.width * 0.5f, paper.height * 0.5f, StackHeight, stackMargin);
            Bounds ub = UrnBounds;
            float urn = BoxHeight(x, z, ub.center.x, ub.center.z, ub.extents.x, ub.extents.z, ub.max.y - tableHeight, urnMargin);
            return Mathf.Max(stack, urn);
        }

        static float BoxHeight(float x, float z, float cx, float cz, float halfX, float halfZ, float top, float margin)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x - cx) - halfX);
            float dz = Mathf.Max(0f, Mathf.Abs(z - cz) - halfZ);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d >= margin) return 0f;
            float t = 1f - d / margin;
            return top * t * t * (3f - 2f * t);
        }

        /// <summary>Punkt unter dem Mauszeiger (Strahl im lokalen Raum) in der Höhe, in der ein gezogener Zettel gehalten wird.</summary>
        public Vector3 DragPoint(Ray ray)
        {
            float h = tableHeight + feel.liftHeight;
            Vector3 p = ray.origin;
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return new Vector3(p.x, h, p.z);
            for (int n = 0; n < 3; n++)
            {
                p = ray.GetPoint((h - ray.origin.y) / ray.direction.y);
                h = DragHeight(p.x, p.z);
            }
            p.y = h;
            return p;
        }
    }
}
