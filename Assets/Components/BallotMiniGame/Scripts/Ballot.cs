using System;
using System.Collections;
using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    public enum BallotState
    {
        OnStack,
        Dragging,
        Moving,
        OnTable,
        Folding,
        Folded,
        DraggingFolded,
        Inserting,
        Done
    }

    [Serializable]
    public class BallotFeelSettings
    {
        [Header("Ziehen")]
        [Tooltip("Höhe über der Unterlage, in der ein gegriffener Zettel gehalten wird.")]
        public float liftHeight = 0.14f;
        [Tooltip("Dämpfung, mit der der Greifpunkt der Maus folgt. Kleiner = direkter.")]
        public float followSmoothTime = 0.035f;
        [Tooltip("So stark neigt sich das gehaltene Blatt in die Zugrichtung (Grad je Einheit pro Sekunde).")]
        public float tiltPerSpeed = 5f;
        [Tooltip("Höchstens so weit (Grad) neigt es sich.")]
        public float maxTilt = 14f;
        [Tooltip("Feder der Neigung: Eigenfrequenz (Hz) und Dämpfung (1 = kein Nachschwingen, kleiner = federt einmal nach).")]
        public float tiltFrequency = 3f;
        [Range(0.2f, 1f)] public float tiltDamping = 0.5f;
        [Tooltip("Feder des Durchhangs: Eigenfrequenz (Hz) und Dämpfung - beim Anheben und Abbremsen federn die Enden kurz nach.")]
        public float sagFrequency = 3.5f;
        [Range(0.2f, 1f)] public float sagDamping = 0.4f;
        [Tooltip("Zusätzlicher Durchhang beim Ziehen, je Einheit pro Sekunde (Anteil des Ruhedurchhangs), höchstens maxExtraSag.")]
        public float sagPerSpeed = 0.3f;
        public float maxExtraSag = 0.8f;
        [Tooltip("Geschwindigkeit beim Ablegen und Zurückspringen.")]
        public float returnSpeed = 6f;
        [Tooltip("Kürzeste und längste Dauer des Ablegens (Sekunden).")]
        public Vector2 dropTime = new Vector2(0.07f, 0.16f);

        [Header("Falten")]
        [Tooltip("Anteil der Zettelhöhe an Ober- und Unterkante, der als Greifzone zum Falten dient.")]
        [Range(0.05f, 0.3f)] public float edgeZone = 0.16f;
        [Tooltip("Halbe Breite des Stücks Kante, das beim Falten festgehalten wird.")]
        public float foldGrabRadius = 0.14f;
        [Tooltip("So weit außerhalb der Kante (über bzw. unter dem Zettel) kann man zum Falten noch ansetzen.")]
        public float foldGripOutside = 0.09f;
        [Tooltip("Ab diesem Anteil der Faltbewegung klappt der Zettel beim Loslassen fertig zu.")]
        [Range(0.3f, 0.9f)] public float foldCompleteThreshold = 0.6f;
        public float foldSmoothTime = 0.035f;

        [Header("Malen")]
        public float brushRadiusPx = 2.6f;
        [Tooltip("Ab so vielen Tintenpixeln darf gefaltet werden.")]
        public int minInkPixels = 30;
    }

    /// <summary>
    /// Ein Wahlzettel: Zustandsautomat, Papiersimulation, Mesh und Zeichenfläche.
    ///
    /// Gezogen wird der Zettel geführt, nicht simuliert: Er folgt der Maus, neigt sich in die
    /// Zugrichtung und hängt wie Papier nur entlang der Höhe durch - beim schnellen Ziehen etwas
    /// mehr. Neigung und Durchhang hängen an leicht unterdämpften Federn (PaperSpring): Beim
    /// Anheben, Losziehen und Abbremsen federt das Blatt einmal nach und steht dann still -
    /// lebendig wie Papier, ohne zu flattern wie ein Tuch.
    /// Losgelassen landet er in einem kurzen Flug (dropTime) und ist sofort bereit; ein Klick
    /// während der Landung zählt schon (IsLandingOnTable).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Ballot : MonoBehaviour
    {
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        public BallotState State { get; private set; } = BallotState.OnStack;

        /// <summary>Kam fertig angekreuzt und gefaltet aus der Tasche (PrepareFolded), nicht vom Stapel.</summary>
        public bool IsPrepared { get; private set; }
        /// <summary>Ruheposition (Blattmitte), an die der Zettel zurückspringt.</summary>
        public Vector3 Origin { get; private set; }
        public BallotPaintSurface Paint { get; private set; }
        public bool HasInk => Paint.InkPixels >= feel.minInkPixels;

        /// <summary>
        /// Faktor auf die Dauer der Übergänge (Einrasten, Falten, Einwerfen): 1 = normal,
        /// größer = schneller. Das Minigame setzt ihn mit seinen Hilfen hoch.
        /// </summary>
        public float TransitionSpeed { get; set; } = 1f;

        float Speed => Mathf.Max(0.01f, TransitionSpeed);

        PaperSettings paper;
        BallotFeelSettings feel;
        PaperSimulation sim;
        PaperMesh paperMesh;
        bool meshDirty;

        Vector3 anchor, anchorTarget, anchorVelocity;
        Vector3 grabOffset;
        Vector3 gripShape;
        Vector2 tilt, tiltVelocity;
        float heldSag, sagVelocity;
        BallotState movingTo;

        float foldSide, foldStartDistance, foldAngle, foldTarget, foldVelocity;
        bool foldReleased;

        public void Init(PaperSettings paperSettings, BallotFeelSettings feelSettings, Material front, Material back,
            Func<float, float, float> surfaceHeight, Vector3 origin, BallotPrint print = default)
        {
            paper = paperSettings;
            feel = feelSettings;
            Origin = origin;
            // Die Simulation rechnet im lokalen Raum des Minigames (Elternobjekt).
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            sim = new PaperSimulation(paper, surfaceHeight);
            sim.SnapTo(origin);
            paperMesh = new PaperMesh(sim);
            Paint = new BallotPaintSurface(print);

            GetComponent<MeshFilter>().sharedMesh = paperMesh.Mesh;
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = new[] { front, back };
            var block = new MaterialPropertyBlock();
            block.SetTexture(BaseMapId, Paint.Texture);
            meshRenderer.SetPropertyBlock(block, 0);
        }

        void Update()
        {
            if (State == BallotState.Dragging || State == BallotState.DraggingFolded)
            {
                anchor = Vector3.SmoothDamp(anchor, anchorTarget, ref anchorVelocity, feel.followSmoothTime);
                UpdateHeldPose();
            }
            else if (State == BallotState.Folding && !foldReleased)
            {
                foldAngle = Mathf.SmoothDamp(foldAngle, foldTarget, ref foldVelocity, feel.foldSmoothTime);
                sim.SetFoldAngle(foldAngle);
                meshDirty = true;
            }

            if (!sim.Asleep)
            {
                sim.Step(Time.deltaTime);
                meshDirty = true;
            }
            if (meshDirty)
            {
                meshDirty = false;
                sim.UpdateDerived();
                paperMesh.Apply(sim);
            }
            Paint.ApplyIfDirty();
        }

        void OnDestroy()
        {
            Paint?.Dispose();
            if (paperMesh != null) Destroy(paperMesh.Mesh);
        }

        // ------------------------------------------------------------------ Treffer

        /// <summary>Schnittpunkt des Strahls mit der Ebene, in der der Zettel ruht.</summary>
        public bool PlanePoint(Ray ray, out Vector3 world, out Vector2 uv)
        {
            world = default;
            uv = default;
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return false;
            float t = (Origin.y - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return false;
            world = ray.GetPoint(t);
            uv = new Vector2(
                (world.x - Origin.x) / paper.width + 0.5f,
                (world.z - Origin.z) / paper.height + 0.5f);
            return true;
        }

        /// <summary>Trifft der Strahl den ruhenden Zettel? Bei gefaltetem Zettel zählt nur die sichtbare Hälfte.</summary>
        public bool HitTest(Ray ray, out Vector3 world, out Vector2 uv)
        {
            if (!PlanePoint(ray, out world, out uv)) return false;
            if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) return false;
            if (sim.Folded && (sim.MovingTop ? uv.y > 0.5f : uv.y < 0.5f)) return false;
            return true;
        }

        /// <summary>Liegt der Punkt in einer Greifzone zum Falten? Die Zonen reichen über die Kante hinaus.</summary>
        public bool IsFoldGrip(Vector2 uv)
        {
            float marginU = FoldGripSideMargin / paper.width;
            float marginV = feel.foldGripOutside / paper.height;
            if (uv.x < -marginU || uv.x > 1f + marginU) return false;
            return (uv.y >= -marginV && uv.y < feel.edgeZone) || (uv.y > 1f - feel.edgeZone && uv.y <= 1f + marginV);
        }

        const float FoldGripSideMargin = 0.02f;

        /// <summary>Rechteck einer Falt-Greifzone in Weltkoordinaten (Mitte, Größe in x und z).</summary>
        public void FoldGripRect(bool top, out Vector3 center, out Vector2 size)
        {
            float inside = feel.edgeZone * paper.height;
            float depth = inside + feel.foldGripOutside;
            float edgeZ = paper.height * 0.5f;
            float midZ = edgeZ - inside + depth * 0.5f;
            center = new Vector3(Origin.x, Origin.y, Origin.z + (top ? midZ : -midZ));
            size = new Vector2(paper.width + 2f * FoldGripSideMargin, depth);
        }

        /// <summary>Mitte des sichtbaren Teils: nach dem Falten die liegende Hälfte.</summary>
        public Vector3 VisibleCenter => Origin + sim.BaseCenterLocal;
        public Vector2 VisibleSize => new Vector2(paper.width, sim.Folded ? paper.height * 0.5f : paper.height);

        // ------------------------------------------------------------------ Ziehen

        /// <summary>Der Zettel fliegt gerade auf den Tisch und ist gleich bereit (ein Klick darf schon kommen).</summary>
        public bool IsLandingOnTable => State == BallotState.Moving && movingTo == BallotState.OnTable;

        /// <summary>A ballot is taken in hand - off the stack, or folded off the table (#3592): the paper.</summary>
        public static event Action<Ballot> Taken;

        /// <summary>
        /// A ballot comes down at the end of a flight (#3592): on the table, back on the stack or
        /// folded - also one coming out of the box at the counting table (ArriveOnTable) and a
        /// prepared one flying in (FlyIn). Not one sent away (Done): at the counting table that
        /// is a pile with a sound of its own.
        /// </summary>
        public static event Action<Ballot, BallotState> Landed;

        public void BeginDrag(Vector3 worldPoint)
        {
            // Offen auf dem Tisch lässt sich ein Zettel auch ziehen (Zähltisch: auf einen Stapel).
            if (State != BallotState.OnStack && State != BallotState.Folded && State != BallotState.OnTable) return;
            if (State != BallotState.OnTable) Taken?.Invoke(this);
            gripShape = sim.GripPoint(worldPoint, out anchor);
            grabOffset = anchor - worldPoint;
            grabOffset.y = 0f;
            anchorTarget = anchor;
            anchorVelocity = Vector3.zero;
            tilt = tiltVelocity = Vector2.zero;
            heldSag = sagVelocity = 0f;
            State = State == BallotState.Folded ? BallotState.DraggingFolded : BallotState.Dragging;
        }

        /// <summary>Durchhang eines gehaltenen Blatts; gefaltet liegen zwei Lagen aufeinander und es ist steifer.</summary>
        float SagTarget => paper.holdSag * paper.height * (sim.Folded ? 0.35f : 1f);

        /// <summary>
        /// Gehalten: neigt sich in die Zugrichtung und hängt durch, beim Ziehen mehr - beides an
        /// Federn, die einmal nachfedern und dann ruhen.
        /// </summary>
        void UpdateHeldPose()
        {
            float dt = Time.deltaTime;
            Vector3 v = anchorVelocity;
            // Positive Drehung um x senkt die Vorderkante (+z), negative um z die rechte Kante (+x).
            Vector2 targetTilt = Vector2.ClampMagnitude(new Vector2(v.z, -v.x) * feel.tiltPerSpeed, feel.maxTilt);
            PaperSpring.Step(ref tilt.x, ref tiltVelocity.x, targetTilt.x, feel.tiltFrequency, feel.tiltDamping, dt);
            PaperSpring.Step(ref tilt.y, ref tiltVelocity.y, targetTilt.y, feel.tiltFrequency, feel.tiltDamping, dt);

            float speed = new Vector2(v.x, v.z).magnitude;
            float targetSag = SagTarget * (1f + Mathf.Min(feel.sagPerSpeed * speed, feel.maxExtraSag));
            PaperSpring.Step(ref heldSag, ref sagVelocity, targetSag, feel.sagFrequency, feel.sagDamping, dt);

            sim.SetHeldPose(anchor, Quaternion.Euler(tilt.x, 0f, tilt.y), gripShape, heldSag);
            meshDirty = true;
        }

        public void DragTo(Vector3 point)
        {
            anchorTarget = point + grabOffset;
        }

        /// <summary>Lässt den Zettel los. Er fliegt zur Ruheposition und kommt dort im Zielzustand zur Ruhe.</summary>
        public void EndDrag(Vector3 destinationOrigin, BallotState endState, Action onArrive = null)
        {
            if (State != BallotState.Dragging && State != BallotState.DraggingFolded) return;
            StartCoroutine(MoveRoutine(destinationOrigin, endState, onArrive));
        }

        /// <summary>
        /// Kurzer Flug ans Ziel: Neigung und Durchhang laufen aus, der Zettel setzt flach auf - kein
        /// Einschwingen, danach ist er sofort bereit.
        /// </summary>
        IEnumerator MoveRoutine(Vector3 destinationOrigin, BallotState endState, Action onArrive)
        {
            State = BallotState.Moving;
            movingTo = endState;
            Vector3 start = anchor;
            Vector3 end = destinationOrigin + gripShape;
            Vector2 startTilt = tilt;
            float startSag = heldSag;
            float duration = Mathf.Clamp(Vector3.Distance(start, end) / Mathf.Max(0.01f, feel.returnSpeed), feel.dropTime.x, feel.dropTime.y) / Speed;

            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float inv = 1f - t;
                float ease = 1f - inv * inv * inv;
                Vector3 p = Vector3.Lerp(start, end, ease);
                p.y = Mathf.Lerp(start.y, end.y, ease * ease); // bleibt kurz angehoben und setzt dann auf
                anchor = p;
                float rest = 1f - ease;
                sim.SetHeldPose(p, Quaternion.Euler(startTilt.x * rest, 0f, startTilt.y * rest), gripShape, startSag * rest);
                meshDirty = true;
                yield return null;
            }

            tilt = Vector2.zero;
            heldSag = 0f;
            sim.SnapTo(destinationOrigin);
            sim.Asleep = true;
            meshDirty = true;
            Origin = destinationOrigin;
            State = endState;
            if (endState == BallotState.OnTable || endState == BallotState.OnStack || endState == BallotState.Folded)
                Landed?.Invoke(this, endState);
            onArrive?.Invoke();
        }

        // ------------------------------------------------------------------ Malen

        /// <summary>A stroke of the pen begins - a line started or a cross stamped (#3592): the scratch of the pen.</summary>
        public static event Action<Ballot> PenStroke;

        /// <summary>The ballot starts to slide down into the urn's slot (#3592).</summary>
        public static event Action<Ballot> SlidingIntoUrn;

        /// <summary>Starts a stroke of the pen at <paramref name="uv"/> (a dot, PaintStroke continues it) and reports it (PenStroke).</summary>
        public void BeginStroke(Vector2 uv)
        {
            if (State != BallotState.OnTable) return;
            PaintStroke(uv, uv);
            PenStroke?.Invoke(this);
        }

        public void PaintStroke(Vector2 uvFrom, Vector2 uvTo)
        {
            if (State != BallotState.OnTable) return;
            Paint.PaintLine(uvFrom, uvTo, feel.brushRadiusPx);
        }

        // ------------------------------------------------------------------ Eigene Tinte (Zähltisch)

        BallotPaintSurface.State original;
        readonly System.Collections.Generic.List<BallotPaintSurface.State> undo = new System.Collections.Generic.List<BallotPaintSurface.State>();

        /// <summary>Merkt sich den jetzigen Stand als „vom Wähler“: radieren und rückgängig machen geht nur bis hierher.</summary>
        public void MarkOriginal()
        {
            original = Paint.Save();
            undo.Clear();
        }

        /// <summary>Vor einem neuen eigenen Strich: Stand für Rückgängig merken.</summary>
        public void BeginOwnStroke()
        {
            undo.Add(Paint.Save());
            if (undo.Count > 20) undo.RemoveAt(0);
        }

        /// <summary>Nimmt den letzten eigenen Strich zurück. False, wenn es keinen gab.</summary>
        public bool UndoOwnStroke()
        {
            if (undo.Count == 0) return false;
            Paint.Restore(undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            return true;
        }

        /// <summary>Radiert eigene Tinte um <paramref name="uv"/>; das Kreuz des Wählers bleibt. True, wenn etwas weg ist.</summary>
        public bool EraseOwnInk(Vector2 uv, float radiusPx)
        {
            if (original == null) return false;
            BallotPaintSurface.State before = Paint.Save();
            if (!Paint.EraseTo(original, uv, radiusPx)) return false;
            undo.Add(before);
            return true;
        }

        /// <summary>
        /// Radiert sanft jede Tinte um <paramref name="uv"/> - auch das Kreuz des Wählers. Radieren
        /// lässt sich nicht rückgängig machen (sonst wäre Verschmieren folgenlos): die gemerkten
        /// Stände für Rückgängig verfallen.
        /// </summary>
        public bool EraseInk(Vector2 uv, float radiusPx, float amount)
        {
            if (!Paint.EraseSoft(uv, radiusPx, amount)) return false;
            undo.Clear();
            return true;
        }

        /// <summary>Ein Radiergang beginnt: nur wo jetzt Tinte ist (plus Rand), kann er verschmieren.</summary>
        public void BeginSmearZone(float marginPx)
        {
            Paint.BeginSmearZone(marginPx);
        }

        /// <summary>Zu schnell gerieben: zieht die Tinte unter dem Radierer ein Stück in Reibrichtung mit (bleibt als Fleck).</summary>
        public bool SmearAt(Vector2 uv, Vector2 dirPx, float shiftPx, float radiusPx, float strength, float coverage = 1f)
        {
            if (!Paint.SmearAt(uv, dirPx, shiftPx, radiusPx, strength, coverage)) return false;
            undo.Clear();
            return true;
        }

        /// <summary>Verschmierte Pixel auf dem Zettel (zu schnell radiert).</summary>
        public int SmearedPixels => Paint.StainPixels;

        /// <summary>Gilt der Kreis von <paramref name="option"/> gerade als markiert (genug Tinte darin)?</summary>
        public bool IsCircleMarked(int option, int minPixels)
        {
            return Paint.InkAround(Paint.CircleCenterPx(option), BallotLayout.CircleRadiusPx * 1.35f) >= minPixels;
        }

        /// <summary>Tinte (ab halber Deckkraft) im Umkreis eines Punkts in Pixeln der Zeichenfläche.</summary>
        public int InkAroundUV(Vector2 uv, float radiusPx)
        {
            return Paint.InkAround(new Vector2(uv.x * BallotLayout.TexWidth, uv.y * BallotLayout.TexHeight), radiusPx);
        }

        /// <summary>Hat der Spieler in den Kreis von <paramref name="option"/> selbst etwas gemalt?</summary>
        public bool HasOwnInk(int option)
        {
            return Paint.AddedInkAround(original, Paint.CircleCenterPx(option), BallotLayout.CircleRadiusPx * 1.6f) > 0;
        }

        /// <summary>Irgendeine eigene Tinte auf dem Zettel.</summary>
        public bool HasAnyOwnInk
        {
            get
            {
                // Auch der Kreis des fehlgedruckten Kandidaten zählt: dort malt man nur, um den
                // Zettel ungültig zu machen.
                for (int o = 0; o < Paint.Print.RowCount; o++)
                {
                    if (HasOwnInk(o)) return true;
                }

                return false;
            }
        }

        /// <summary>Stempel: setzt ein fertiges Kreuz in den Kreis von <paramref name="option"/>.</summary>
        public void StampCross(int option)
        {
            if (State != BallotState.OnTable) return;
            BallotMarks.PaintCross(Paint, option, feel.brushRadiusPx);
            PenStroke?.Invoke(this);
        }

        // ------------------------------------------------------------------ Falten

        /// <summary>Faltet den Zettel ohne Ziehen: die obere Hälfte klappt von selbst ganz um (Tempo: TransitionSpeed).</summary>
        public void AutoFold()
        {
            if (State != BallotState.OnTable) return;
            BeginFold(true, Origin + new Vector3(0f, 0f, paper.height * 0.5f));
            foldTarget = Mathf.PI;
            EndFold();
        }

        // ------------------------------------------------------------------ Vorbereitete Zettel

        /// <summary>
        /// Macht aus dem frisch erzeugten Zettel einen fertigen: Kreuz bei <paramref name="option"/>,
        /// gefaltet, Ruheposition <paramref name="destination"/>. Nach <paramref name="delay"/> Sekunden
        /// fliegt er von <paramref name="from"/> (lokaler Raum) auf den Tisch und ist dann Folded.
        /// </summary>
        public void PrepareFolded(int option, Vector3 destination, Vector3 from, float delay)
        {
            IsPrepared = true;
            BallotMarks.PaintCross(Paint, option, feel.brushRadiusPx);

            sim.SnapTo(destination);
            sim.BeginFold(true, 0f, feel.foldGrabRadius, destination);
            sim.SetFoldAngle(Mathf.PI);
            sim.PrepareFoldSettle(true);
            sim.FinishFold(true);
            paperMesh.SetFrontVisible(false);
            sim.SnapTo(destination);
            sim.Asleep = true;
            meshDirty = true;
            Origin = destination;
            State = BallotState.Moving;
            StartCoroutine(FlyInRoutine(from, delay));
        }

        /// <summary>
        /// Lässt den Zettel offen von <paramref name="from"/> (lokaler Raum) an seine Ruheposition
        /// fliegen; dort liegt er auf dem Tisch (OnTable) und lässt sich bemalen und ziehen.
        /// </summary>
        public void ArriveOnTable(Vector3 from)
        {
            State = BallotState.Moving;
            StartCoroutine(ArriveRoutine(from));
        }

        IEnumerator ArriveRoutine(Vector3 from)
        {
            float duration = 0.22f / Speed;
            Quaternion tilt = Quaternion.Euler(-25f, 0f, UnityEngine.Random.Range(-15f, 15f));
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float ease = 1f - (1f - t) * (1f - t);
                Vector3 p = Vector3.Lerp(from, Origin, ease);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.08f;
                sim.SetPose(p, Quaternion.Slerp(tilt, Quaternion.identity, ease), Vector3.zero);
                meshDirty = true;
                yield return null;
            }

            sim.SnapTo(Origin);
            sim.Asleep = true;
            meshDirty = true;
            State = BallotState.OnTable;
            Landed?.Invoke(this, State);
        }

        IEnumerator FlyInRoutine(Vector3 from, float delay)
        {
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = false;
            for (float t = 0f; t < delay; t += Time.deltaTime) yield return null;
            meshRenderer.enabled = true;

            const float duration = 0.45f;
            Quaternion spin = Quaternion.Euler(-70f, 0f, UnityEngine.Random.Range(-35f, 35f));
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float ease = 1f - (1f - t) * (1f - t);
                Vector3 p = Vector3.Lerp(from, Origin, ease);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.15f;
                sim.SetPose(p, Quaternion.Slerp(spin, Quaternion.identity, ease), Vector3.zero);
                meshDirty = true;
                yield return null;
            }

            sim.SnapTo(Origin);
            sim.Asleep = true;
            meshDirty = true;
            State = BallotState.Folded;
            Landed?.Invoke(this, State);
        }

        public void BeginFold(bool topHalf, Vector3 worldPoint)
        {
            if (State != BallotState.OnTable) return;
            // Geführt (SetFoldAngle), nicht simuliert: kein Wake.
            sim.BeginFold(topHalf, worldPoint.x - Origin.x, feel.foldGrabRadius, Origin);
            foldSide = topHalf ? 1f : -1f;
            // Außerhalb der Kante angesetzt: Die Kante geht erst mit, sobald der Zeiger sie erreicht.
            foldStartDistance = Mathf.Clamp((worldPoint.z - Origin.z) * foldSide, paper.height * 0.1f, paper.height * 0.5f);
            foldAngle = foldTarget = foldVelocity = 0f;
            foldReleased = false;
            State = BallotState.Folding;
        }

        /// <summary>Die gegriffene Kante folgt dem Punkt: an der Faltlinie steht sie senkrecht, an der Gegenkante liegt sie auf.</summary>
        public void FoldToPoint(Vector3 worldPoint)
        {
            float d = (worldPoint.z - Origin.z) * foldSide;
            foldTarget = Mathf.Acos(Mathf.Clamp(d / foldStartDistance, -1f, 1f));
        }

        /// <summary>Lässt die Kante los. Über der Schwelle klappt der Zettel zu, sonst wieder auf.</summary>
        public void EndFold(bool forceCancel = false)
        {
            if (State != BallotState.Folding || foldReleased) return;
            foldReleased = true;
            bool complete = !forceCancel && foldTarget >= feel.foldCompleteThreshold * Mathf.PI;
            StartCoroutine(FoldFinishRoutine(complete));
        }

        IEnumerator FoldFinishRoutine(bool complete)
        {
            float from = foldAngle;
            float to = complete ? Mathf.PI : 0f;
            float duration = Mathf.Lerp(0.06f, 0.22f, Mathf.Abs(to - from) / Mathf.PI) / Speed;

            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                foldAngle = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                sim.SetFoldAngle(foldAngle);
                meshDirty = true;
                yield return null;
            }

            // Geführt liegt die Hälfte jetzt genau in der Zielform - kein Einschwingen.
            sim.SetFoldAngle(to);
            sim.PrepareFoldSettle(complete);
            sim.FinishFold(complete);
            if (complete) paperMesh.SetFrontVisible(false);
            sim.SnapTo(Origin);
            sim.Asleep = true;
            meshDirty = true;
            State = complete ? BallotState.Folded : BallotState.OnTable;
        }

        // ------------------------------------------------------------------ Einwerfen

        /// <summary>Stellt den gefalteten Zettel hochkant über den Schlitz und lässt ihn hineinrutschen.</summary>
        public void InsertInto(Vector3 slotTop, Action onDone = null)
        {
            if (State != BallotState.DraggingFolded) return;
            StartCoroutine(InsertRoutine(slotTop, onDone));
        }

        IEnumerator InsertRoutine(Vector3 slotTop, Action onDone)
        {
            State = BallotState.Inserting;
            sim.EndGrab();
            sim.Asleep = true;

            var from = (Vector3[])sim.Positions.Clone();
            // Blattbreite entlang des Schlitzes (Welt-z), Blatthöhe senkrecht.
            Quaternion rotation = Quaternion.LookRotation(Vector3.up, Vector3.left);
            Vector3 pivot = sim.BaseCenterLocal;
            float halfHeight = paper.height * 0.25f;
            Vector3 hover = slotTop + Vector3.up * (halfHeight + 0.06f);
            Vector3 inside = slotTop - Vector3.up * (halfHeight + 0.05f);

            for (float t = 0f; t < 1f; t += Time.deltaTime * Speed / 0.16f)
            {
                float ease = Mathf.SmoothStep(0f, 1f, t);
                sim.SetPose(hover, rotation, pivot);
                for (int i = 0; i < from.Length; i++)
                    sim.Positions[i] = Vector3.Lerp(from[i], sim.Positions[i], ease);
                meshDirty = true;
                yield return null;
            }

            SlidingIntoUrn?.Invoke(this);
            for (float t = 0f; t < 1f; t += Time.deltaTime * Speed / 0.2f)
            {
                sim.SetPose(Vector3.Lerp(hover, inside, t * t), rotation, pivot);
                meshDirty = true;
                yield return null;
            }

            State = BallotState.Done;
            onDone?.Invoke();
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Eine gedämpfte Feder für die Haltung des Papiers (Neigung, Durchhang): mit Dämpfung unter 1
    /// federt sie einmal sichtbar über das Ziel hinaus und kommt dann zur Ruhe. In kleinen
    /// Teilschritten gerechnet, damit auch ein langer Frame sie nicht aufschaukelt.
    /// </summary>
    public static class PaperSpring
    {
        const float MaxStep = 1f / 240f;

        public static void Step(ref float value, ref float velocity, float target, float frequency, float damping, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            float omega = 2f * Mathf.PI * Mathf.Max(0.01f, frequency);
            int steps = Mathf.Min(64, Mathf.CeilToInt(deltaTime / MaxStep));
            float h = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity += (omega * omega * (target - value) - 2f * damping * omega * velocity) * h;
                value += velocity * h;
            }
        }
    }
}
