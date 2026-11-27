using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Fertige Markierungen auf einem Wahlzettel: ein sauberes Kreuz im Kreis einer Option
    /// (Stempel, vorbereitete Zettel) und welche Option an einer Stelle des Zettels liegt.
    /// </summary>
    public static class BallotMarks
    {
        /// <summary>Halbe Länge eines Kreuzbalkens als Anteil des Kreisradius.</summary>
        const float CrossReach = 0.7f;

        /// <summary>
        /// Malt ein Kreuz in den Kreis von <paramref name="option"/>, das der Validator als gültig
        /// wertet - bei BallotLayout.MisprintOption (nur auf einem Zettel mit Fehldruck) eines, das
        /// ihn ungültig macht.
        /// </summary>
        public static void PaintCross(BallotPaintSurface paint, int option, float brushRadiusPx)
        {
            if (paint == null || option < 0 || option >= paint.Print.RowCount) return;

            Vector2 c = paint.CircleCenterPx(option);
            float r = BallotLayout.CircleRadiusPx * CrossReach;
            paint.PaintLine(ToUV(c + new Vector2(-r, -r)), ToUV(c + new Vector2(r, r)), brushRadiusPx);
            paint.PaintLine(ToUV(c + new Vector2(-r, r)), ToUV(c + new Vector2(r, -r)), brushRadiusPx);
        }

        /// <summary>
        /// Ein Gekritzel quer über den Kopf des Zettels, wie ein Wähler, der seine Meinung
        /// dazuschreibt - weit genug weg von den Kreisen, aber so viel Tinte, dass der Validator
        /// den Zettel als Gekritzel verwirft. <paramref name="variation"/> (0..1) ändert die Form.
        /// </summary>
        public static void PaintScribble(BallotPaintSurface paint, float brushRadiusPx, float variation)
        {
            if (paint == null) return;

            const int Segments = 12;
            float left = BallotLayout.TexWidth * 0.12f;
            float right = BallotLayout.TexWidth * 0.88f;
            float baseline = BallotLayout.TexHeight * (0.83f + 0.04f * variation);
            float amplitude = 14f + 10f * variation;
            Vector2 last = new Vector2(left, baseline);
            for (int i = 1; i <= Segments; i++)
            {
                float x = Mathf.Lerp(left, right, i / (float)Segments);
                float y = baseline + (i % 2 == 0 ? -amplitude : amplitude) * (0.7f + 0.3f * Mathf.Sin(i * 1.7f + variation * 6f));
                var next = new Vector2(x, y);
                paint.PaintLine(ToUV(last), ToUV(next), brushRadiusPx);
                last = next;
            }
        }

        /// <summary>
        /// Die Zeile, die der Höhe <paramref name="v"/> (UV, 0 = Unterkante) am nächsten liegt - auf einem
        /// normalen Zettel die Option; gemischt fragt man den Zettel (BallotPaintSurface.OptionNearest).
        /// </summary>
        public static int NearestOption(float v) => NearestOption(v, BallotLayout.OptionCount);

        /// <summary>
        /// Die nächste von <paramref name="rows"/> Zeilen zur Höhe <paramref name="v"/> - mit
        /// Fehldruck hat der Zettel eine Zeile mehr (BallotLayout.RowCount).
        /// </summary>
        public static int NearestOption(float v, int rows)
        {
            float y = v * BallotLayout.TexHeight;
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int o = 0; o < Mathf.Max(1, rows); o++)
            {
                float d = Mathf.Abs(BallotLayout.CircleCenterPx(o).y - y);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = o;
                }
            }
            return best;
        }

        static Vector2 ToUV(Vector2 px)
        {
            return new Vector2(px.x / BallotLayout.TexWidth, px.y / BallotLayout.TexHeight);
        }
    }
}
