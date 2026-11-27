using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    [Serializable]
    public class PaperSettings
    {
        [Header("Format")]
        public float width = 0.42f;
        public float height = 0.56f;
        [Min(3)] public int columns = 13;
        [Tooltip("Wird auf eine ungerade Zahl gebracht, damit die Faltlinie auf einer Punktreihe liegt.")]
        [Min(5)] public int rows = 17;
        [Tooltip("Abstand des ruhenden Blatts zur Unterlage (gegen Z-Fighting).")]
        public float restOffset = 0.002f;
        [Tooltip("Abstand der beiden Lagen nach dem Falten.")]
        public float layerGap = 0.004f;

        [Header("Physik")]
        public float gravity = -14f;
        [Tooltip("Luftwiderstand: Anteil der Geschwindigkeit, der pro Teilschritt erhalten bleibt.")]
        [Range(0.9f, 1f)] public float damping = 0.985f;
        [Range(30, 240)] public int substepsPerSecond = 120;
        [Range(1, 30)] public int iterations = 14;
        [Tooltip("Zusätzliche Durchgänge nur gegen Dehnung. Mehr = weniger gummiartig.")]
        [Range(0, 20)] public int stretchPasses = 6;
        [Range(0f, 1f)] public float stretchStiffness = 1f;
        [Range(0f, 1f)] public float shearStiffness = 0.8f;
        [Tooltip("Biegesteifigkeit: hoch = Karton, niedrig = Stoff.")]
        [Range(0f, 1f)] public float bendStiffness = 0.6f;
        [Tooltip("Zug zurück zur unverformten Form pro Teilschritt. Hoch = steifer Karton, 0 = Stoff.")]
        [Range(0f, 0.5f)] public float shapeStiffness = 0.08f;
        [Tooltip("Anteil der Formkorrektur, der keinen Schwung erzeugt. Hoch = kein Nachwippen.")]
        [Range(0f, 1f)] public float shapeDamping = 0.6f;
        [Tooltip("Gewicht festgehaltener Punkte bei der Lagebestimmung. Hoch = das Blatt behält die Neigung der Hand, statt vom Griff herunterzuklappen.")]
        [Min(1f)] public float gripWeight = 12f;
        [Tooltip("Reibung auf der Unterlage pro Teilschritt.")]
        [Range(0f, 1f)] public float friction = 0.35f;
        public float maxSpeed = 25f;

        [Header("Gehalten und gefaltet (geführt, ohne Simulation)")]
        [Tooltip("So weit hängen die Enden eines gehaltenen Blatts durch (Anteil der Blatthöhe). Papier biegt sich nur in eine Richtung - entlang der Höhe.")]
        [Range(0f, 0.3f)] public float holdSag = 0.11f;
        [Tooltip("So weit wölbt sich die umklappende Hälfte beim Falten (Anteil der Blatthöhe).")]
        [Range(0f, 0.2f)] public float foldBow = 0.08f;
    }

    /// <summary>
    /// Verlet-/PBD-Simulation eines Blatts Papier als Punktgitter.
    /// Das Blatt ist nie gedreht: lokale x-Achse = Welt-x (Breite), lokale z-Achse = Welt-z (Höhe).
    ///
    /// Gehalten (SetHeldPose) und beim Falten (SetFoldAngle) wird das Blatt geführt statt
    /// simuliert: Es folgt der Hand sofort, schwingt nicht nach und biegt sich wie Papier nur
    /// in eine Richtung - ein frei hängendes Punktgitter sähe aus wie ein Tuch.
    /// </summary>
    public class PaperSimulation
    {
        enum Kind : byte { Stretch, Shear, Bend }

        struct Constraint
        {
            public int a, b;
            public float rest;
            public Kind kind;
            public bool crossesCrease;
        }

        public readonly int Cols, Rows, Count, CreaseRow;
        public readonly Vector3[] Positions;
        public readonly Vector3[] Normals;

        public bool Asleep = true;
        /// <summary>Faltlinie ist gelenkig (während des Faltens und danach).</summary>
        public bool CreaseActive { get; private set; }
        public bool Folded { get; private set; }
        /// <summary>true: obere Hälfte (+z) wurde bzw. wird umgeklappt.</summary>
        public bool MovingTop { get; private set; }
        /// <summary>Form-Offset des Greifpunkts relativ zum Blattursprung.</summary>
        public Vector3 GrabShapeOffset { get; private set; }

        readonly PaperSettings s;
        readonly Func<float, float, float> surface;
        readonly float cellZ;
        readonly Vector3[] prev;
        readonly Vector3[] flat;   // flache Ruheform
        readonly Vector3[] shape;  // aktuelle Ruheform (flach oder gefaltet)
        readonly bool[] pinned;
        readonly Vector3[] pinTarget;
        readonly bool[] follower;
        readonly bool[] contact;
        readonly float[] floorOffset;
        readonly Constraint[] constraints;
        readonly int stretchStart;
        readonly List<int> grabbed = new List<int>();
        readonly List<int> foldPatch = new List<int>();
        // Rotation Ruheform -> aktuelle Form je Bereich (ganzes Blatt bzw. untere/obere Hälfte), warm gestartet.
        readonly Quaternion[] shapeRotation = { Quaternion.identity, Quaternion.identity };
        Vector3 foldOrigin;
        float accumulator;

        public PaperSimulation(PaperSettings settings, Func<float, float, float> surfaceHeight)
        {
            s = settings;
            surface = surfaceHeight;
            Cols = Mathf.Max(3, s.columns);
            Rows = Mathf.Max(5, s.rows | 1);
            Count = Cols * Rows;
            CreaseRow = Rows / 2;
            cellZ = s.height / (Rows - 1);

            Positions = new Vector3[Count];
            Normals = new Vector3[Count];
            prev = new Vector3[Count];
            flat = new Vector3[Count];
            shape = new Vector3[Count];
            pinned = new bool[Count];
            pinTarget = new Vector3[Count];
            follower = new bool[Count];
            contact = new bool[Count];
            floorOffset = new float[Count];

            for (int j = 0; j < Rows; j++)
            {
                for (int i = 0; i < Cols; i++)
                {
                    int idx = i + j * Cols;
                    flat[idx] = new Vector3(
                        (i / (float)(Cols - 1) - 0.5f) * s.width,
                        0f,
                        (j / (float)(Rows - 1) - 0.5f) * s.height);
                    shape[idx] = flat[idx];
                    Normals[idx] = Vector3.up;
                }
            }

            var list = new List<Constraint>(Count * 8);
            for (int j = 0; j < Rows; j++)
            {
                for (int i = 0; i < Cols; i++)
                {
                    Add(list, i, j, i + 1, j, Kind.Stretch);
                    Add(list, i, j, i, j + 1, Kind.Stretch);
                    Add(list, i, j, i + 1, j + 1, Kind.Shear);
                    Add(list, i + 1, j, i, j + 1, Kind.Shear);
                    Add(list, i, j, i + 2, j, Kind.Bend);
                    Add(list, i, j, i, j + 2, Kind.Bend);
                    Add(list, i, j, i + 4, j, Kind.Bend);
                    Add(list, i, j, i, j + 4, Kind.Bend);
                }
            }
            // Dehnung zuletzt lösen: Papier darf sich biegen, aber nicht in die Länge ziehen.
            list.Sort((x, y) => ((int)y.kind).CompareTo((int)x.kind));
            constraints = list.ToArray();
            stretchStart = Array.FindIndex(constraints, c => c.kind == Kind.Stretch);
        }

        void Add(List<Constraint> list, int i0, int j0, int i1, int j1, Kind kind)
        {
            if (i0 < 0 || i1 < 0 || i0 >= Cols || i1 >= Cols || j0 >= Rows || j1 >= Rows) return;
            int a = i0 + j0 * Cols;
            int b = i1 + j1 * Cols;
            list.Add(new Constraint
            {
                a = a,
                b = b,
                rest = (flat[a] - flat[b]).magnitude,
                kind = kind,
                crossesCrease = kind == Kind.Bend && Mathf.Min(j0, j1) < CreaseRow && Mathf.Max(j0, j1) > CreaseRow
            });
        }

        // ------------------------------------------------------------------ Simulation

        public void Wake()
        {
            if (!Asleep) return;
            Asleep = false;
            accumulator = 0f;
            Array.Copy(Positions, prev, Count);
            ResetShapeRotations();
        }

        void ResetShapeRotations()
        {
            shapeRotation[0] = Quaternion.identity;
            shapeRotation[1] = Quaternion.identity;
        }

        public void Step(float dt)
        {
            if (Asleep) return;
            float h = 1f / Mathf.Max(30, s.substepsPerSecond);
            accumulator += Mathf.Min(dt, 0.05f);
            while (accumulator >= h)
            {
                Substep(h);
                accumulator -= h;
            }
        }

        void Substep(float h)
        {
            float g = s.gravity * h * h;
            float maxMove = s.maxSpeed * h;
            float maxMoveSqr = maxMove * maxMove;

            for (int i = 0; i < Count; i++)
            {
                contact[i] = false;
                if (follower[i]) continue;
                if (pinned[i])
                {
                    Positions[i] = pinTarget[i];
                    prev[i] = pinTarget[i];
                    continue;
                }
                Vector3 v = (Positions[i] - prev[i]) * s.damping;
                float sqr = v.sqrMagnitude;
                if (sqr > maxMoveSqr) v *= maxMove / Mathf.Sqrt(sqr);
                prev[i] = Positions[i];
                v.y += g;
                Positions[i] += v;
            }

            ShapeMatch();

            int iterations = Mathf.Max(1, s.iterations);
            int total = iterations + Mathf.Max(0, s.stretchPasses);
            for (int it = 0; it < total; it++)
            {
                // Die letzten Durchgänge lösen nur noch die Dehnung.
                for (int c = it < iterations ? 0 : stretchStart; c < constraints.Length; c++)
                {
                    Constraint con = constraints[c];
                    if (con.crossesCrease && CreaseActive) continue;
                    int a = con.a, b = con.b;
                    if (follower[a] || follower[b]) continue;
                    float wa = pinned[a] ? 0f : 1f;
                    float wb = pinned[b] ? 0f : 1f;
                    float w = wa + wb;
                    if (w == 0f) continue;

                    Vector3 d = Positions[b] - Positions[a];
                    float len = d.magnitude;
                    if (len < 1e-7f) continue;
                    float stiffness = con.kind == Kind.Stretch ? s.stretchStiffness
                        : con.kind == Kind.Shear ? s.shearStiffness
                        : s.bendStiffness;
                    Vector3 corr = d * ((len - con.rest) / len * stiffness / w);
                    Positions[a] += corr * wa;
                    Positions[b] -= corr * wb;
                }

                for (int i = 0; i < Count; i++)
                {
                    if (pinned[i] || follower[i]) continue;
                    Vector3 p = Positions[i];
                    float floor = surface(p.x, p.z) + s.restOffset + floorOffset[i];
                    if (p.y < floor)
                    {
                        p.y = floor;
                        Positions[i] = p;
                        contact[i] = true;
                    }
                }
            }

            // Reibung und kein Zurückfedern von der Unterlage.
            for (int i = 0; i < Count; i++)
            {
                if (!contact[i]) continue;
                Vector3 p = Positions[i];
                Vector3 q = prev[i];
                q.x = Mathf.Lerp(q.x, p.x, s.friction);
                q.z = Mathf.Lerp(q.z, p.z, s.friction);
                q.y = p.y;
                prev[i] = q;
            }
        }

        /// <summary>
        /// Shape Matching: Zieht das Blatt anteilig in die starr bewegte Ruheform. Gibt dem Papier
        /// seine Steifigkeit, die die reinen Abstands-Constraints nicht liefern. Ist die Faltlinie
        /// gelenkig, wird jede Hälfte für sich behandelt.
        /// </summary>
        void ShapeMatch()
        {
            if (s.shapeStiffness <= 0f) return;
            if (!CreaseActive)
            {
                MatchRegion(0, 0, Rows - 1);
            }
            else
            {
                MatchRegion(0, 0, CreaseRow);
                MatchRegion(1, CreaseRow, Rows - 1);
            }
        }

        void MatchRegion(int region, int rowLo, int rowHi)
        {
            int start = rowLo * Cols, end = (rowHi + 1) * Cols;
            float wSum = 0f;
            int n = 0, free = 0;
            Vector3 c = Vector3.zero, c0 = Vector3.zero;
            for (int i = start; i < end; i++)
            {
                if (follower[i]) continue;
                float w = pinned[i] ? s.gripWeight : 1f;
                wSum += w;
                c += Positions[i] * w;
                c0 += shape[i] * w;
                n++;
                if (!pinned[i]) free++;
            }
            // Nichts zu bewegen, oder nur noch die Faltlinie übrig (Lage nicht bestimmbar).
            if (free == 0 || n <= Cols) return;
            c /= wSum;
            c0 /= wSum;

            // Spalten der Kovarianzmatrix A = Σ w (p - c)(r - c0)^T
            Vector3 a0 = Vector3.zero, a1 = Vector3.zero, a2 = Vector3.zero;
            for (int i = start; i < end; i++)
            {
                if (follower[i]) continue;
                float w = pinned[i] ? s.gripWeight : 1f;
                Vector3 p = (Positions[i] - c) * w;
                Vector3 r = shape[i] - c0;
                a0 += p * r.x;
                a1 += p * r.y;
                a2 += p * r.z;
            }

            // Rotationsanteil von A (Müller et al. 2016, "A Robust Method to Extract the Rotational Part of Deformations").
            Quaternion q = shapeRotation[region];
            for (int k = 0; k < 8; k++)
            {
                Vector3 r0 = q * Vector3.right, r1 = q * Vector3.up, r2 = q * Vector3.forward;
                Vector3 omega = Vector3.Cross(r0, a0) + Vector3.Cross(r1, a1) + Vector3.Cross(r2, a2);
                omega /= Mathf.Abs(Vector3.Dot(r0, a0) + Vector3.Dot(r1, a1) + Vector3.Dot(r2, a2)) + 1e-9f;
                float angle = omega.magnitude;
                if (angle < 1e-7f) break;
                q = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, omega / angle) * q;
                q.Normalize();
            }
            shapeRotation[region] = q;

            float stiffness = s.shapeStiffness;
            float keep = s.shapeDamping;
            for (int i = start; i < end; i++)
            {
                if (follower[i] || pinned[i]) continue;
                Vector3 goal = c + q * (shape[i] - c0);
                Vector3 corr = (goal - Positions[i]) * stiffness;
                Positions[i] += corr;
                prev[i] += corr * keep;
            }
        }

        /// <summary>Berechnet Normalen und zieht die umgeklappte Lage nach. Einmal pro Frame aufrufen.</summary>
        public void UpdateDerived()
        {
            for (int j = 0; j < Rows; j++)
            {
                int lo = 0, hi = Rows - 1;
                if (CreaseActive)
                {
                    bool lower = j < CreaseRow || (j == CreaseRow && MovingTop);
                    if (lower) hi = CreaseRow; else lo = CreaseRow;
                }
                int jm = Mathf.Max(j - 1, lo), jp = Mathf.Min(j + 1, hi);
                for (int i = 0; i < Cols; i++)
                {
                    int idx = i + j * Cols;
                    if (follower[idx]) continue;
                    int im = Mathf.Max(i - 1, 0), ip = Mathf.Min(i + 1, Cols - 1);
                    Vector3 dx = Positions[ip + j * Cols] - Positions[im + j * Cols];
                    Vector3 dz = Positions[i + jp * Cols] - Positions[i + jm * Cols];
                    Vector3 n = Vector3.Cross(dz, dx);
                    float sqr = n.sqrMagnitude;
                    Normals[idx] = sqr > 1e-14f ? n / Mathf.Sqrt(sqr) : Vector3.up;
                }
            }

            if (!Folded) return;
            for (int j = 0; j < Rows; j++)
            {
                for (int i = 0; i < Cols; i++)
                {
                    int idx = i + j * Cols;
                    if (!follower[idx]) continue;
                    int mirror = i + (2 * CreaseRow - j) * Cols;
                    Positions[idx] = Positions[mirror] + Normals[mirror] * GapFor(idx);
                    prev[idx] = Positions[idx];
                    Normals[idx] = -Normals[mirror];
                }
            }
        }

        // ------------------------------------------------------------------ Posen

        /// <summary>Setzt das Blatt exakt in seine Ruheform an den Ursprung.</summary>
        public void SnapTo(Vector3 origin)
        {
            for (int i = 0; i < Count; i++)
            {
                Positions[i] = origin + shape[i];
                prev[i] = Positions[i];
            }
        }

        /// <summary>Zieht alle freien Punkte anteilig in die Ruheform am Ursprung.</summary>
        public void BlendTo(Vector3 origin, float k)
        {
            for (int i = 0; i < Count; i++)
            {
                if (pinned[i] || follower[i]) continue;
                Vector3 target = origin + shape[i];
                Positions[i] = Vector3.Lerp(Positions[i], target, k);
                prev[i] = Vector3.Lerp(prev[i], target, k);
            }
        }

        /// <summary>Kinematische Pose: Ruheform um den Pivot gedreht und verschoben.</summary>
        public void SetPose(Vector3 position, Quaternion rotation, Vector3 pivot)
        {
            for (int i = 0; i < Count; i++)
            {
                Positions[i] = position + rotation * (shape[i] - pivot);
                prev[i] = Positions[i];
            }
        }

        /// <summary>Lokaler Mittelpunkt der sichtbaren Hälfte nach dem Falten.</summary>
        public Vector3 BaseCenterLocal =>
            Folded ? new Vector3(0f, 0f, MovingTop ? -s.height * 0.25f : s.height * 0.25f) : Vector3.zero;

        // ------------------------------------------------------------------ Halten (geführt)

        /// <summary>
        /// Der Punkt der Ruheform, an dem das Blatt bei <paramref name="worldPoint"/> gegriffen wird
        /// (der nächste sichtbare Gitterpunkt), und wo er gerade liegt.
        /// </summary>
        public Vector3 GripPoint(Vector3 worldPoint, out Vector3 gripWorld)
        {
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                if (follower[i]) continue;
                float dx = Positions[i].x - worldPoint.x;
                float dz = Positions[i].z - worldPoint.z;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; nearest = i; }
            }

            GrabShapeOffset = shape[nearest];
            gripWorld = Positions[nearest];
            return shape[nearest];
        }

        /// <summary>
        /// Gehaltenes Blatt: die Ruheform um den Griff (<paramref name="pivot"/>, Ruheform) gedreht
        /// und an <paramref name="position"/> gesetzt. Wie echtes Papier biegt es sich dabei nur
        /// entlang der Blatthöhe: die Enden hängen quadratisch zum Abstand vom Griff durch, das am
        /// weitesten entfernte um <paramref name="sag"/>.
        /// </summary>
        public void SetHeldPose(Vector3 position, Quaternion rotation, Vector3 pivot, float sag)
        {
            float reach = 0f;
            for (int i = 0; i < Count; i++)
            {
                if (!follower[i]) reach = Mathf.Max(reach, Mathf.Abs(shape[i].z - pivot.z));
            }

            float k = reach > 1e-5f ? sag / (reach * reach) : 0f;
            for (int i = 0; i < Count; i++)
            {
                Vector3 local = shape[i] - pivot;
                local.y -= k * local.z * local.z;
                Positions[i] = position + rotation * local;
                prev[i] = Positions[i];
            }
        }

        // ------------------------------------------------------------------ Greifen (simuliert)

        /// <summary>Hält die Punkte um den Greifpunkt fest. Gibt die Weltposition des Ankers zurück.</summary>
        public Vector3 BeginGrab(Vector3 worldPoint, float radius)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                if (follower[i]) continue;
                float dx = Positions[i].x - worldPoint.x;
                float dz = Positions[i].z - worldPoint.z;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; nearest = i; }
            }

            GrabShapeOffset = shape[nearest];
            grabbed.Clear();
            float r2 = radius * radius;
            for (int i = 0; i < Count; i++)
            {
                if (follower[i]) continue;
                float dx = shape[i].x - GrabShapeOffset.x;
                float dz = shape[i].z - GrabShapeOffset.z;
                if (dx * dx + dz * dz <= r2) grabbed.Add(i);
            }
            if (grabbed.Count == 0) grabbed.Add(nearest);

            Vector3 anchor = Positions[nearest];
            MoveGrab(anchor);
            return anchor;
        }

        public void MoveGrab(Vector3 anchor)
        {
            for (int n = 0; n < grabbed.Count; n++)
            {
                int i = grabbed[n];
                pinned[i] = true;
                pinTarget[i] = anchor + (shape[i] - GrabShapeOffset);
            }
        }

        public void EndGrab()
        {
            for (int n = 0; n < grabbed.Count; n++) pinned[grabbed[n]] = false;
            grabbed.Clear();
        }

        // ------------------------------------------------------------------ Falten

        bool IsMover(int index)
        {
            int j = index / Cols;
            return MovingTop ? j > CreaseRow : j < CreaseRow;
        }

        float GapFor(int index)
        {
            return s.layerGap * Mathf.Min(1f, Mathf.Abs(flat[index].z) / (2f * cellZ));
        }

        /// <summary>
        /// Startet das Falten: Die liegende Hälfte wird fixiert, an der gegriffenen Kante
        /// wird ein Stück festgehalten, der Rest der bewegten Hälfte bleibt simuliert.
        /// </summary>
        public void BeginFold(bool topMoves, float localGrabX, float radius, Vector3 origin)
        {
            CreaseActive = true;
            MovingTop = topMoves;
            foldOrigin = origin;
            ResetShapeRotations();
            foldPatch.Clear();

            float edgeDepth = cellZ * 2.5f;
            float half = s.height * 0.5f;
            for (int i = 0; i < Count; i++)
            {
                if (!IsMover(i))
                {
                    pinned[i] = true;
                    pinTarget[i] = origin + flat[i];
                    continue;
                }
                pinned[i] = false;
                bool nearEdge = Mathf.Abs(flat[i].z) >= half - edgeDepth;
                if (nearEdge && Mathf.Abs(flat[i].x - localGrabX) <= radius) foldPatch.Add(i);
            }
            SetFoldAngle(0f);
        }

        /// <summary>
        /// Winkel in Radiant: 0 = flach, PI = komplett umgeklappt. Geführt: Die bewegte Hälfte dreht
        /// sich um die Faltlinie, unterwegs leicht gewölbt (die Mitte bleibt hinter der gegriffenen
        /// Kante zurück), und liegt bei PI genau auf der anderen.
        /// </summary>
        public void SetFoldAngle(float theta)
        {
            float t = Mathf.Clamp01(theta / Mathf.PI);
            float side = MovingTop ? 1f : -1f;
            float sin = Mathf.Sin(theta), cos = Mathf.Cos(theta);
            float half = s.height * 0.5f;
            float bow = s.foldBow * s.height * sin;
            // Normale der bewegten Hälfte (bei 0 nach oben); die Wölbung geht ihr entgegen.
            var normal = new Vector3(0f, cos, -side * sin);

            for (int i = 0; i < Count; i++)
            {
                if (!IsMover(i)) continue;
                floorOffset[i] = GapFor(i) * t;
                float dist = Mathf.Abs(flat[i].z);
                Vector3 p = foldOrigin + new Vector3(flat[i].x, sin * dist + GapFor(i) * t, side * cos * dist);
                p -= normal * (bow * Mathf.Sin(Mathf.PI * Mathf.Clamp01(dist / half)));
                float floor = surface(p.x, p.z) + s.restOffset + floorOffset[i];
                if (p.y < floor) p.y = floor;
                Positions[i] = p;
                prev[i] = p;
                pinned[i] = true;
                pinTarget[i] = p;
            }
        }

        /// <summary>Lässt die gegriffene Kante los und legt fest, in welche Form das Blatt ausläuft.</summary>
        public void PrepareFoldSettle(bool toFolded)
        {
            for (int n = 0; n < foldPatch.Count; n++) pinned[foldPatch[n]] = false;
            foldPatch.Clear();
            for (int i = 0; i < Count; i++)
            {
                if (!IsMover(i)) continue;
                shape[i] = toFolded ? new Vector3(flat[i].x, GapFor(i), -flat[i].z) : flat[i];
            }
            // Neue Ruheform: Die (fast) umgeklappte Hälfte entspricht ihr ungedreht.
            ResetShapeRotations();
        }

        public void FinishFold(bool completed)
        {
            for (int i = 0; i < Count; i++)
            {
                pinned[i] = false;
                floorOffset[i] = 0f;
                if (completed && IsMover(i)) follower[i] = true;
            }
            Folded = completed;
            CreaseActive = completed;
            ResetShapeRotations();
        }
    }
}
