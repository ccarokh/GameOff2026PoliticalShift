using UnityEngine;
using UnityEngine.InputSystem;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Übersetzt Maus bzw. Touch je nach Zustand des Zettels in Ziehen, Malen oder Falten.
    ///
    /// Damit der Zettel nach dem Hinziehen sofort bereit ist: Losgelassen wird er auf den Tisch
    /// gelegt, sobald er näher an der Tischmitte als am Stapel ist (nicht erst genau in der Zone),
    /// und ein Klick auf den Zettel, während er noch landet, wird zum Strich bzw. Stempel, sobald
    /// er liegt (PaintPending).
    /// </summary>
    public class BallotInput : MonoBehaviour
    {
        enum Mode { None, DragFromStack, Paint, Fold, DragFolded, PaintPending }

        public BallotMiniGameController controller;
        public Camera viewCamera;

        Mode mode;
        Ballot active;
        Vector2 lastUV;

        void Update()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null || controller == null || viewCamera == null) return;

            if (!controller.InputAllowed)
            {
                Cancel();
                return;
            }

            // Das Minigame rechnet im eigenen lokalen Raum.
            Ray ray = controller.ToLocalRay(viewCamera.ScreenPointToRay(pointer.position.ReadValue()));
            if (mode == Mode.None)
            {
                if (pointer.press.wasPressedThisFrame) Begin(ray);
            }
            else if (active == null)
            {
                ClearMode();
            }
            else if (pointer.press.isPressed || mode == Mode.PaintPending)
            {
                Continue(ray);
            }
            else
            {
                End(ray);
            }
        }

        void Begin(Ray ray)
        {
            // Weitere gefaltete Zettel auf dem Tisch (vorbereitete Zettel) lassen sich jederzeit greifen.
            foreach (Ballot other in controller.Ballots)
            {
                if (other == null || other == controller.CurrentBallot || other.State != BallotState.Folded) continue;
                if (!other.HitTest(ray, out Vector3 otherWorld, out _)) continue;
                other.BeginDrag(otherWorld);
                mode = Mode.DragFolded;
                active = other;
                return;
            }

            Ballot b = controller.CurrentBallot;
            if (b == null) return;

            bool onTableWithInk = b.State == BallotState.OnTable && b.HasInk;
            bool onGrip = b.PlanePoint(ray, out Vector3 gripWorld, out Vector2 gripUV) && b.IsFoldGrip(gripUV);

            // Auto-Falten: ein Klick auf eine Faltkante faltet einen angekreuzten, noch offenen
            // Zettel ganz (z. B. ein gemaltes Kreuz, das nicht als gültig erkannt wurde). Auf dem
            // Zettel selbst wird weiter gemalt - ein Kreuz braucht zwei Striche.
            if (controller.autoFold && onTableWithInk && onGrip)
            {
                b.AutoFold();
                return;
            }

            // Falten darf auch knapp über bzw. unter dem Zettel angesetzt werden.
            if (onTableWithInk && onGrip)
            {
                b.BeginFold(gripUV.y > 0.5f, gripWorld);
                mode = Mode.Fold;
                active = b;
                return;
            }

            // Er landet gerade: der Klick zählt, sobald er liegt.
            if (b.IsLandingOnTable)
            {
                mode = Mode.PaintPending;
                active = b;
                return;
            }

            if (!b.HitTest(ray, out Vector3 world, out Vector2 uv)) return;

            switch (b.State)
            {
                case BallotState.OnStack:
                    controller.NotifyInteraction();
                    b.BeginDrag(world);
                    mode = Mode.DragFromStack;
                    break;

                case BallotState.OnTable:
                    if (controller.stampMarks)
                    {
                        // Stempel: ein Klick setzt das Kreuz in der angeklickten Zeile, danach nichts mehr.
                        if (!b.HasInk)
                        {
                            b.StampCross(b.Paint.OptionNearest(uv.y));
                            controller.TryAutoFold(b);
                        }
                        return;
                    }
                    b.BeginStroke(uv);
                    lastUV = uv;
                    mode = Mode.Paint;
                    break;

                case BallotState.Folded:
                    b.BeginDrag(world);
                    mode = Mode.DragFolded;
                    break;

                default:
                    return;
            }
            active = b;
        }

        void Continue(Ray ray)
        {
            switch (mode)
            {
                case Mode.DragFromStack:
                {
                    Vector3 p = controller.DragPoint(ray);
                    active.DragTo(p);
                    controller.centerZone.SetHighlight(LandsOnTable(p));
                    break;
                }
                case Mode.PaintPending:
                    if (active.State == BallotState.OnTable)
                    {
                        // Gelandet: Ist die Taste noch unten, geht es jetzt los wie ein frischer
                        // Klick; ein schon losgelassener Tipp setzt nur noch den Stempel.
                        bool held = Pointer.current != null && Pointer.current.press.isPressed;
                        ClearMode();
                        if (held || controller.stampMarks) Begin(ray);
                    }
                    else if (!active.IsLandingOnTable)
                    {
                        ClearMode();
                    }
                    break;
                case Mode.DragFolded:
                {
                    Vector3 p = controller.DragPoint(ray);
                    active.DragTo(p);
                    controller.urnZone.SetHighlight(controller.urnZone.Contains(p));
                    break;
                }
                case Mode.Paint:
                    if (active.PlanePoint(ray, out _, out Vector2 uv))
                    {
                        active.PaintStroke(lastUV, uv);
                        lastUV = uv;
                    }
                    break;

                case Mode.Fold:
                    if (active.PlanePoint(ray, out Vector3 world, out _)) active.FoldToPoint(world);
                    break;
            }
        }

        void End(Ray ray)
        {
            switch (mode)
            {
                case Mode.DragFromStack:
                    if (LandsOnTable(controller.DragPoint(ray)))
                        active.EndDrag(controller.CenterOrigin, BallotState.OnTable, controller.OnBallotPlaced);
                    else
                        active.EndDrag(active.Origin, BallotState.OnStack);
                    break;

                case Mode.DragFolded:
                    if (controller.urnZone.Contains(controller.DragPoint(ray)))
                        controller.Submit(active);
                    else
                        active.EndDrag(active.Origin, BallotState.Folded);
                    break;

                case Mode.Fold:
                    active.EndFold();
                    break;

                case Mode.Paint:
                    // Auto-Falten nach dem Strich, sobald das Kreuz gültig ist.
                    controller.TryAutoFold(active);
                    break;
            }
            ClearMode();
        }

        /// <summary>
        /// Losgelassen bei <paramref name="p"/> landet der Zettel auf dem Tisch: in der Ablage oder
        /// schon näher an der Tischmitte als an seinem Platz auf dem Stapel.
        /// </summary>
        bool LandsOnTable(Vector3 p)
        {
            if (controller.centerZone.Contains(p)) return true;
            Vector3 center = controller.CenterOrigin;
            Vector3 from = active.Origin;
            float toCenter = new Vector2(p.x - center.x, p.z - center.z).sqrMagnitude;
            float toStack = new Vector2(p.x - from.x, p.z - from.z).sqrMagnitude;
            return toCenter < toStack;
        }

        /// <summary>Bricht die laufende Aktion ab, der Zettel springt zurück (z. B. bei Rundenende).</summary>
        void Cancel()
        {
            if (mode == Mode.None) return;
            if (active != null)
            {
                switch (mode)
                {
                    case Mode.DragFromStack: active.EndDrag(active.Origin, BallotState.OnStack); break;
                    case Mode.DragFolded: active.EndDrag(active.Origin, BallotState.Folded); break;
                    case Mode.Fold: active.EndFold(true); break;
                }
            }
            ClearMode();
        }

        void OnDisable()
        {
            if (controller != null) Cancel();
        }

        void ClearMode()
        {
            mode = Mode.None;
            active = null;
            controller.centerZone.SetHighlight(false);
            controller.urnZone.SetHighlight(false);
        }
    }
}
