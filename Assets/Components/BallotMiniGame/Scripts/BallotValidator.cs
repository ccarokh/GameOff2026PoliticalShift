using System;
using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    public enum BallotVerdict
    {
        Valid,
        NoMark,
        MultipleMarks,
        Scribble,
        NotACross,

        /// <summary>Ein Kreuz beim fehlgedruckten Kandidaten - der steht nicht zur Wahl.</summary>
        Misprint
    }

    public struct BallotResult
    {
        public BallotVerdict verdict;
        /// <summary>Index der angekreuzten Option, -1 wenn keine eindeutige Markierung.</summary>
        public int option;
        public bool IsValid => verdict == BallotVerdict.Valid;
    }

    [Serializable]
    public class BallotValidationSettings
    {
        [Tooltip("Auswertungsradius um einen Kreis als Vielfaches des Kreisradius. Größer = toleranter beim Übermalen.")]
        public float evalRadiusFactor = 1.35f;
        [Tooltip("Ab so vielen Tintenpixeln gilt ein Kreis als markiert.")]
        public int minMarkPixels = 45;
        [Tooltip("So viele Tintenpixel außerhalb der Kreise sind immer erlaubt.")]
        public int strayTolerancePixels = 160;
        [Tooltip("Zusätzlich erlaubte Tinte außerhalb, als Vielfaches der Tinte im markierten Kreis.")]
        public float strayToleranceRatio = 1f;
        [Tooltip("Mindestausdehnung der Markierung quer zur Hauptrichtung in Pixeln. Ein einzelner Strich liegt darunter.")]
        public float minCrossSpreadPx = 2.8f;
        [Tooltip("Mindestverhältnis von Quer- zu Längsausdehnung (Varianzen). Ein einzelner Strich liegt darunter.")]
        public float minCrossRatio = 0.05f;
    }

    public static class BallotValidator
    {
        public static BallotResult Evaluate(BallotPaintSurface paint, BallotValidationSettings settings)
        {
            const int w = BallotLayout.TexWidth, h = BallotLayout.TexHeight;
            byte[] ink = paint.Ink;
            float evalRadius = BallotLayout.CircleRadiusPx * settings.evalRadiusFactor;

            // Ein Kreuz beim fehlgedruckten Kandidaten macht den Zettel ungültig - egal, was sonst
            // darauf steht. Er steht nicht zur Wahl, also zählt der Zettel für niemanden.
            if (paint.Print.Misprint && CountDisc(ink, w, h, paint.MisprintCenterPx, evalRadius) >= settings.minMarkPixels)
            {
                return new BallotResult { verdict = BallotVerdict.Misprint, option = -1 };
            }

            var inside = new int[BallotLayout.OptionCount];
            for (int o = 0; o < BallotLayout.OptionCount; o++)
            {
                inside[o] = CountDisc(ink, w, h, paint.CircleCenterPx(o), evalRadius);
            }

            int marked = -1, markedCount = 0;
            for (int o = 0; o < BallotLayout.OptionCount; o++)
            {
                if (inside[o] < settings.minMarkPixels) continue;
                marked = o;
                markedCount++;
            }

            if (markedCount == 0) return new BallotResult { verdict = BallotVerdict.NoMark, option = -1 };
            if (markedCount > 1) return new BallotResult { verdict = BallotVerdict.MultipleMarks, option = -1 };

            // Alles außerhalb des markierten Kreises zählt als Gekritzel (inkl. Spuren in anderen Kreisen).
            int stray = paint.InkPixels - inside[marked];
            float allowed = settings.strayTolerancePixels + settings.strayToleranceRatio * inside[marked];
            if (stray > allowed) return new BallotResult { verdict = BallotVerdict.Scribble, option = marked };

            if (!LooksLikeCross(ink, w, h, paint.CircleCenterPx(marked), evalRadius, settings))
                return new BallotResult { verdict = BallotVerdict.NotACross, option = marked };

            return new BallotResult { verdict = BallotVerdict.Valid, option = marked };
        }

        static int CountDisc(byte[] ink, int w, int h, Vector2 c, float radius)
        {
            int count = 0;
            float r2 = radius * radius;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - radius)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + radius));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - radius)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + radius));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - c.x, dy = y + 0.5f - c.y;
                    if (dx * dx + dy * dy <= r2 && ink[x + y * w] >= 128) count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Hauptachsenanalyse der Tinte im Kreis: Ein einzelner Strich ist nur in einer Richtung
        /// ausgedehnt, ein Kreuz (oder Plus) in zwei.
        /// </summary>
        static bool LooksLikeCross(byte[] ink, int w, int h, Vector2 c, float radius, BallotValidationSettings settings)
        {
            float r2 = radius * radius;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - radius)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + radius));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - radius)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + radius));

            double n = 0, sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - c.x, dy = y + 0.5f - c.y;
                    if (dx * dx + dy * dy > r2 || ink[x + y * w] < 128) continue;
                    n++;
                    sx += dx; sy += dy;
                    sxx += dx * dx; syy += dy * dy; sxy += dx * dy;
                }
            }
            if (n < 2) return false;

            double mx = sx / n, my = sy / n;
            double a = sxx / n - mx * mx;
            double d = syy / n - my * my;
            double b = sxy / n - mx * my;
            double mean = (a + d) * 0.5;
            double diff = Math.Sqrt((a - d) * (a - d) * 0.25 + b * b);
            double major = mean + diff, minor = mean - diff;

            if (major <= 1e-6) return false;
            if (minor < settings.minCrossSpreadPx * settings.minCrossSpreadPx) return false;
            return minor / major >= settings.minCrossRatio;
        }
    }
}
