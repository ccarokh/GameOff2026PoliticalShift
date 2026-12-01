using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// A fine grid in front of the face (#3657): the triangles of a part, seen from the front
    /// (x, y), fill its cells. What two parts share is what of them covers each other - with
    /// holes, hollows and straps as they are, not as a convex outline would have them.
    /// </summary>
    public sealed class ClipRaster
    {
        private readonly Rect m_Area;
        private readonly float m_Cell;
        private readonly int m_Columns;
        private readonly int m_Rows;

        public ClipRaster(Rect area, float cell)
        {
            m_Area = area;
            m_Cell = cell;
            m_Columns = Mathf.CeilToInt(area.width / cell);
            m_Rows = Mathf.CeilToInt(area.height / cell);
            Empty = new Mask(this, new BitArray(m_Columns * m_Rows), 0);
        }

        public Mask Empty { get; }

        /// <summary>The cells the triangles cover seen from the front, the cells of their corners too (thin parts).</summary>
        public Mask Fill(IEnumerable<ClipCheck.Triangle> triangles) => Fill(triangles, null);

        /// <summary>
        /// As above, but only where the triangle's point at a cell passes <paramref name="seen"/>
        /// (#3657: what of a hat lies inside the head doesn't hide the eyes) - a depth test per cell.
        /// </summary>
        public Mask Fill(IEnumerable<ClipCheck.Triangle> triangles, System.Func<Vector3, bool> seen)
        {
            var bits = new BitArray(m_Columns * m_Rows);
            int count = 0;
            foreach (ClipCheck.Triangle t in triangles)
            {
                Vector2 a = Grid(t.A), b = Grid(t.B), c = Grid(t.C);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int x1 = Mathf.Min(m_Columns - 1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int y1 = Mathf.Min(m_Rows - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                float area = Edge(a, b, c);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        if (Mathf.Abs(area) > 1e-9f)
                        {
                            float w0 = Edge(b, c, p) / area, w1 = Edge(c, a, p) / area, w2 = Edge(a, b, p) / area;
                            if (w0 < 0f || w1 < 0f || w2 < 0f)
                                continue;
                            if (seen != null && !seen(t.A * w0 + t.B * w1 + t.C * w2))
                                continue;
                        }
                        else if (!(Near(a, p) || Near(b, p) || Near(c, p)) || seen != null && !seen(t.A))
                        {
                            continue;
                        }

                        Set(bits, x, y, ref count);
                    }
                }

                foreach (var (corner, point) in new[] { (a, t.A), (b, t.B), (c, t.C) })
                {
                    int x = Mathf.FloorToInt(corner.x), y = Mathf.FloorToInt(corner.y);
                    if (x >= 0 && x < m_Columns && y >= 0 && y < m_Rows && (seen == null || seen(point)))
                        Set(bits, x, y, ref count);
                }
            }

            return new Mask(this, bits, count);
        }

        private void Set(BitArray bits, int x, int y, ref int count)
        {
            int i = y * m_Columns + x;
            if (bits[i])
                return;
            bits[i] = true;
            count++;
        }

        private Vector2 Grid(Vector3 p) => new((p.x - m_Area.xMin) / m_Cell, (p.y - m_Area.yMin) / m_Cell);

        private static float Edge(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        private static bool Near(Vector2 corner, Vector2 p) => Mathf.Abs(corner.x - p.x) <= 0.5f && Mathf.Abs(corner.y - p.y) <= 0.5f;

        /// <summary>The cells a part covers seen from the front.</summary>
        public sealed class Mask
        {
            private readonly ClipRaster m_Raster;
            private readonly BitArray m_Bits;

            public Mask(ClipRaster raster, BitArray bits, int count)
            {
                m_Raster = raster;
                m_Bits = bits;
                Count = count;
            }

            public int Count { get; }

            /// <summary>How many cells both cover.</summary>
            public int Shared(Mask other)
            {
                int shared = 0;
                for (int i = 0; i < m_Bits.Length; i++)
                {
                    if (m_Bits[i] && other.m_Bits[i])
                        shared++;
                }

                return shared;
            }

            /// <summary>What both cover, as a part of the smaller one (0..1).</summary>
            public float Overlap(Mask other)
            {
                int smaller = Mathf.Min(Count, other.Count);
                return smaller == 0 ? 0f : (float)Shared(other) / smaller;
            }

            /// <summary>What of this one <paramref name="other"/> covers (0..1).</summary>
            public float Covered(Mask other) => Count == 0 ? 0f : (float)Shared(other) / Count;

            /// <summary>The band of <paramref name="height"/> right above this part (over its width), as a part of its own.</summary>
            public Mask Above(ClipRaster raster, float height)
            {
                int rows = Mathf.Max(1, Mathf.RoundToInt(height / raster.m_Cell));
                var bits = new BitArray(m_Bits.Length);
                int count = 0;
                for (int x = 0; x < raster.m_Columns; x++)
                {
                    int top = -1;
                    for (int y = raster.m_Rows - 1; y >= 0; y--)
                    {
                        if (m_Bits[y * raster.m_Columns + x])
                        {
                            top = y;
                            break;
                        }
                    }

                    if (top < 0)
                        continue;
                    for (int y = top + 1; y <= Mathf.Min(raster.m_Rows - 1, top + rows); y++)
                        raster.Set(bits, x, y, ref count);
                }

                return new Mask(raster, bits, count);
            }
        }
    }
}
