using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Zeichenfläche eines Wahlzettels: malt Striche in eine Textur und führt eine Tintenmaske
    /// für die Auswertung mit. Darunter liegt der Druck des Zettels (BallotLayout, Print: wer in
    /// welcher Zeile steht, ob als Kopie); ändert der sich (z. B. die Sprache), druckt sich der
    /// Zettel neu und behält seine Tinte. Wo der Kreis eines Kandidaten liegt, sagt
    /// CircleCenterPx - Auswertung, Stempel und Kreuze gehen alle darüber.
    /// </summary>
    public class BallotPaintSurface
    {
        static readonly Color32 InkColor = new Color32(22, 32, 105, 255);

        public readonly Texture2D Texture;
        /// <summary>Tintenmaske, 0–255 pro Pixel.</summary>
        public readonly byte[] Ink;
        /// <summary>Anzahl der Pixel, die als bemalt gelten.</summary>
        public int InkPixels { get; private set; }

        /// <summary>Der Druck dieses Zettels: wer in welcher Zeile steht, ob als Schwarz-Weiß-Kopie.</summary>
        public BallotPrint Print { get; }

        /// <summary>Mitte des Kreises von <paramref name="option"/> auf diesem Zettel (Pixel).</summary>
        public Vector2 CircleCenterPx(int option) => BallotLayout.CircleCenterPx(Print.RowOf(option));

        /// <summary>Mitte des Kreises des fehlgedruckten Kandidaten; nur sinnvoll, wenn Print.Misprint gilt.</summary>
        public Vector2 MisprintCenterPx => CircleCenterPx(BallotLayout.MisprintOption);

        /// <summary>
        /// Die Option, deren Zeile der Höhe <paramref name="v"/> (UV, 0 = Unterkante) am nächsten
        /// liegt - auf einem Zettel mit Fehldruck kann das auch BallotLayout.MisprintOption sein.
        /// </summary>
        public int OptionNearest(float v) => Print.OptionInRow(BallotMarks.NearestOption(v, Print.RowCount));

        Color32[] basePixels;
        readonly Color32[] pixels;
        bool dirty;

        public BallotPaintSurface() : this(default)
        {
        }

        public BallotPaintSurface(BallotPrint print)
        {
            Print = print;
            BallotLayout.Changed += OnPrintChanged;
            basePixels = BallotLayout.GetPixels(print);
            pixels = (Color32[])basePixels.Clone();
            Ink = new byte[pixels.Length];
            Texture = new Texture2D(BallotLayout.TexWidth, BallotLayout.TexHeight, TextureFormat.RGBA32, false)
            {
                name = "BallotPaint",
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 4
            };
            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }

        public void PaintLine(Vector2 uvA, Vector2 uvB, float radiusPx)
        {
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            Vector2 a = new Vector2(uvA.x * w, uvA.y * h);
            Vector2 b = new Vector2(uvB.x * w, uvB.y * h);
            float pad = radiusPx + 1.5f;

            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - pad));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + pad));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - pad));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + pad));
            if (x0 > x1 || y0 > y1) return;

            Vector2 ab = b - a;
            float abSqr = ab.sqrMagnitude;

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = abSqr > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / abSqr) : 0f;
                    float d = (p - (a + ab * t)).magnitude;
                    float alpha = Mathf.Clamp01(radiusPx + 0.5f - d);
                    if (alpha <= 0f) continue;

                    int idx = x + y * w;
                    byte value = (byte)(alpha * 255f);
                    byte old = Ink[idx];
                    if (value <= old) continue;

                    Ink[idx] = value;
                    if (old < 128 && value >= 128) InkPixels++;
                    pixels[idx] = Color32.Lerp(basePixels[idx], InkColor, value / 255f);
                    dirty = true;
                }
            }
        }

        /// <summary>Ein gespeicherter Stand der Zeichenfläche (für Rückgängig und Radieren).</summary>
        public sealed class State
        {
            internal byte[] ink;
            internal int inkPixels;
        }

        public State Save()
        {
            return new State { ink = (byte[])Ink.Clone(), inkPixels = InkPixels };
        }

        public void Restore(State state)
        {
            if (state == null) return;
            System.Array.Copy(state.ink, Ink, Ink.Length);
            InkPixels = state.inkPixels;
            if (stain != null) System.Array.Clear(stain, 0, stain.Length);
            StainPixels = 0;
            // Aus Druck und Tinte neu zusammensetzen - der Druck kann seit dem Merken neu sein.
            Recompose();
        }

        /// <summary>Der Druck des Zettels hat sich geändert: neu drucken, die Tinte bleibt.</summary>
        void OnPrintChanged()
        {
            basePixels = BallotLayout.GetPixels(Print);
            Recompose();
        }

        /// <summary>Setzt das Bild aus Druck, Tinte und Flecken neu zusammen.</summary>
        void Recompose()
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = Ink[i];
                pixels[i] = value == 0
                    ? basePixels[i]
                    : Color32.Lerp(basePixels[i], stain != null && stain[i] ? SmudgeColor : InkColor, value / 255f);
            }

            dirty = true;
        }

        /// <summary>
        /// Radiert im Kreis um <paramref name="uv"/> alles weg, was seit <paramref name="original"/>
        /// dazugekommen ist - was damals schon da war, bleibt. True, wenn etwas verschwunden ist.
        /// </summary>
        public bool EraseTo(State original, Vector2 uv, float radiusPx)
        {
            if (original == null) return false;
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            Vector2 c = new Vector2(uv.x * w, uv.y * h);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - radiusPx)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + radiusPx));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - radiusPx)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + radiusPx));
            bool changed = false;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if ((new Vector2(x + 0.5f, y + 0.5f) - c).sqrMagnitude > radiusPx * radiusPx) continue;
                    int idx = x + y * w;
                    if (Ink[idx] == original.ink[idx]) continue;
                    if (Ink[idx] >= 128 && original.ink[idx] < 128) InkPixels--;
                    Ink[idx] = original.ink[idx];
                    pixels[idx] = Color32.Lerp(basePixels[idx], InkColor, original.ink[idx] / 255f);
                    changed = true;
                }
            }

            dirty |= changed;
            return changed;
        }

        static readonly Color32 SmudgeColor = new Color32(78, 88, 140, 255);

        /// <summary>So weit lässt sich verschmierte Tinte höchstens wegradieren - sie zählt immer als Tinte.</summary>
        const byte StainFloor = 140;

        bool[] stain;
        bool[] smearZone;

        /// <summary>Verschmierte Pixel (Flecken vom zu schnellen Radieren).</summary>
        public int StainPixels { get; private set; }

        /// <summary>
        /// Radiert sanft: nimmt im Kreis um <paramref name="uv"/> bis zu <paramref name="amount"/>
        /// (0-1) der Tinte weg, zum Rand hin weniger. Jede Tinte - auch die des Wählers; nur
        /// verschmierte Tinte geht nicht ganz weg. True, wenn sich etwas geändert hat.
        /// </summary>
        public bool EraseSoft(Vector2 uv, float radiusPx, float amount)
        {
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            Vector2 c = new Vector2(uv.x * w, uv.y * h);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - radiusPx)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + radiusPx));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - radiusPx)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + radiusPx));
            bool changed = false;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = (new Vector2(x + 0.5f, y + 0.5f) - c).magnitude;
                    if (d > radiusPx) continue;
                    int idx = x + y * w;
                    byte old = Ink[idx];
                    int floor = stain != null && stain[idx] ? StainFloor : 0;
                    if (old <= floor) continue;
                    int take = Mathf.Max(1, Mathf.RoundToInt(amount * 255f * (1f - 0.6f * d / radiusPx)));
                    byte value = (byte)Mathf.Max(floor, old - take);
                    if (old >= 128 && value < 128) InkPixels--;
                    Ink[idx] = value;
                    pixels[idx] = Color32.Lerp(basePixels[idx], floor > 0 ? SmudgeColor : InkColor, value / 255f);
                    changed = true;
                }
            }

            dirty |= changed;
            return changed;
        }

        /// <summary>
        /// Merkt sich, wo gerade Tinte ist, plus <paramref name="marginPx"/> Rand: nur dort kann
        /// beim Radieren verschmiert werden.
        /// </summary>
        public void BeginSmearZone(float marginPx)
        {
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            smearZone ??= new bool[Ink.Length];
            System.Array.Clear(smearZone, 0, smearZone.Length);
            int r = Mathf.CeilToInt(marginPx);
            float r2 = marginPx * marginPx;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (Ink[x + y * w] < 60) continue;
                    for (int dy = -r; dy <= r; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h) continue;
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= w || dx * dx + dy * dy > r2) continue;
                            smearZone[xx + yy * w] = true;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Zu schnell gerieben: die Tinte unter dem Radierer wird um <paramref name="shiftPx"/> in
        /// Reibrichtung <paramref name="dirPx"/> mitgezogen - nur innerhalb der Zone von
        /// BeginSmearZone; <paramref name="coverage"/> (0-1) wie viele Stellen es erwischt. Verschmiertes
        /// bleibt als Fleck (lässt sich nicht ganz wegradieren).
        /// </summary>
        public bool SmearAt(Vector2 uv, Vector2 dirPx, float shiftPx, float radiusPx, float strength, float coverage = 1f)
        {
            if (smearZone == null) return false;
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            stain ??= new bool[Ink.Length];
            Vector2 c = new Vector2(uv.x * w, uv.y * h);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - radiusPx)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + radiusPx));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - radiusPx)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + radiusPx));
            bool changed = false;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if ((new Vector2(x + 0.5f, y + 0.5f) - c).sqrMagnitude > radiusPx * radiusPx) continue;
                    int idx = x + y * w;
                    if (!smearZone[idx]) continue;
                    // Knapp zu schnell schmiert nur ein Teil der Stellen.
                    if (coverage < 1f && Random.value > coverage) continue;
                    int sx = Mathf.RoundToInt(x - dirPx.x * shiftPx), sy = Mathf.RoundToInt(y - dirPx.y * shiftPx);
                    if (sx < 0 || sx >= w || sy < 0 || sy >= h) continue;
                    byte source = Ink[sx + sy * w];
                    if (source < 60) continue;
                    byte value = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(source * strength, StainFloor)), 0, 255);
                    byte old = Ink[idx];
                    if (value <= old && stain[idx]) continue;
                    value = (byte)Mathf.Max(value, old);
                    if (old < 128 && value >= 128) InkPixels++;
                    Ink[idx] = value;
                    if (!stain[idx]) StainPixels++;
                    stain[idx] = true;
                    pixels[idx] = Color32.Lerp(basePixels[idx], SmudgeColor, value / 255f);
                    changed = true;
                }
            }

            dirty |= changed;
            return changed;
        }

        /// <summary>Tintenpixel (ab halber Deckkraft) im Umkreis von <paramref name="centerPx"/>.</summary>
        public int InkAround(Vector2 centerPx, float radiusPx)
        {
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(centerPx.x - radiusPx)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(centerPx.x + radiusPx));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(centerPx.y - radiusPx)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(centerPx.y + radiusPx));
            float r2 = radiusPx * radiusPx;
            int count = 0;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - centerPx.x, dy = y + 0.5f - centerPx.y;
                    if (dx * dx + dy * dy <= r2 && Ink[x + y * w] >= 128) count++;
                }
            }

            return count;
        }

        /// <summary>Pixel im Umkreis von <paramref name="centerPx"/>, die seit <paramref name="original"/> Tinte bekommen haben.</summary>
        public int AddedInkAround(State original, Vector2 centerPx, float radiusPx)
        {
            if (original == null) return 0;
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(centerPx.x - radiusPx)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(centerPx.x + radiusPx));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(centerPx.y - radiusPx)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(centerPx.y + radiusPx));
            int count = 0;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int idx = x + y * w;
                    if (Ink[idx] >= 128 && original.ink[idx] < 128) count++;
                }
            }

            return count;
        }

        public void ApplyIfDirty()
        {
            if (!dirty) return;
            dirty = false;
            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }

        public void Dispose()
        {
            BallotLayout.Changed -= OnPrintChanged;
            if (Texture == null) return;
            if (Application.isPlaying) Object.Destroy(Texture);
            else Object.DestroyImmediate(Texture);
        }
    }
}
