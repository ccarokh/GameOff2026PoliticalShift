using System.Collections.Generic;
using UnityEngine;

namespace Interaction
{
    /**
     * A thick arrow that hovers over something to pick up or use and points down at it (#3669):
     * it bobs up and down and turns slowly, so it reads as "here, interact" from every side of
     * the room. Switch the object off to hide it; put it on an empty child above the target.
     *
     * The look (#3692) is a small toy-like game asset made at start, no model file needed:
     * - the body: the arrow outline with rounded corners, extruded, with a bevel around front and
     *   back. Light and shade are baked into its vertex colours (light from the upper left, from
     *   whichever side the player looks at: the back is lit mirrored), so it reads the same in a
     *   bright office and in the dark counting room and needs no light. Two glints on the face.
     * - the outline: a slightly bigger shell of the same shape, drawn only from behind ("inverted
     *   hull"), so a dark ink rim runs round the arrow from every side, like the HUD's yellow line
     *   on its ink.
     * Both materials are unlit and multiply the vertex colours (URP Particles/Unlit): the fill
     * white, both faces; the outline in ink, Render Face Back.
     */
    public class HintArrow : MonoBehaviour
    {
        // The shape, in shares of the arrow's height.
        private const float Depth = 0.30f;
        private const float BevelWidth = 0.04f;
        private const float BevelDepth = 0.045f;
        private const float OutlineWidth = 0.035f;

        /// <summary>tan(22.5°): how far an offset slides along the faces at the bevel's 135° edges.</summary>
        private const float Mitre = 0.414f;

        /// <summary>The glints sit this far in front of the face.</summary>
        private const float GlintLift = 0.006f;

        /// <summary>Corner radii of the outline's corners (Outline order: tip, right head, right neck, right tail, left tail, left neck, left head).</summary>
        private static readonly float[] Radii = { 0.07f, 0.045f, 0.06f, 0.07f, 0.07f, 0.06f, 0.045f };

        /// <summary>Arc segments per corner.</summary>
        private static readonly int[] Segments = { 7, 4, 4, 4, 4, 4, 4 };

        /// <summary>Where the light comes from, seen from the side the player looks at: upper left.</summary>
        private static readonly Vector2 LightFrom = new Vector2(-0.55f, 0.83f).normalized;

        [Tooltip("The body: unlit, multiplies the vertex colours (URP Particles/Unlit), white, both faces.")]
        [SerializeField]
        private Material m_Fill;

        [Tooltip("The ink outline: unlit, multiplies the vertex colours, Render Face Back - only its far side shows, as a rim round the body. Empty = no outline.")]
        [SerializeField]
        private Material m_Outline;

        [Tooltip("The arrow's colour; its light and shadow tones are made from it. Default: the HUD's yellow.")]
        [SerializeField]
        private Color m_Color = new Color32(0xFF, 0xD2, 0x3F, 0xFF);

        [Tooltip("Height of the whole arrow, tip to tail (m).")]
        [SerializeField, Min(0.01f)]
        private float m_Height = 0.14f;

        [Tooltip("How far it bobs up and down (m).")]
        [SerializeField, Min(0f)]
        private float m_Bob = 0.025f;

        [Tooltip("Seconds for one bob up and down.")]
        [SerializeField, Min(0.1f)]
        private float m_BobSeconds = 1.1f;

        [Tooltip("Degrees per second it turns around its upright axis.")]
        [SerializeField]
        private float m_TurnSpeed = 90f;

        private Transform m_Body;
        private Vector3 m_Home;
        private uint m_RenderingLayers = 1u;
        private readonly List<Mesh> m_Meshes = new();

        #region Shape

        /// <summary>The outline of the arrow, tip at the origin pointing down, in units of its height.</summary>
        public static Vector2[] Outline()
        {
            const float headWidth = 0.62f, headHeight = 0.48f, shaftWidth = 0.28f;
            return new[]
            {
                new Vector2(0f, 0f),
                new Vector2(headWidth * 0.5f, headHeight),
                new Vector2(shaftWidth * 0.5f, headHeight),
                new Vector2(shaftWidth * 0.5f, 1f),
                new Vector2(-shaftWidth * 0.5f, 1f),
                new Vector2(-shaftWidth * 0.5f, headHeight),
                new Vector2(-headWidth * 0.5f, headHeight),
            };
        }

        /// <summary>
        /// The outline with rounded corners (counter-clockwise, units of the height) and the outward
        /// normal at every point. An offset along the normals keeps the corners round: the arcs of
        /// the convex corners shrink inward, the ones of the two inner corners at the neck grow.
        /// </summary>
        public static void Contour(List<Vector2> points, List<Vector2> normals)
        {
            points.Clear();
            normals.Clear();
            Vector2[] corners = Outline();
            int n = corners.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 corner = corners[i], prev = corners[(i + n - 1) % n], next = corners[(i + 1) % n];
                Vector2 u = (prev - corner).normalized, w = (next - corner).normalized;
                float half = 0.5f * Mathf.Acos(Mathf.Clamp(Vector2.Dot(u, w), -1f, 1f));
                float radius = Radii[i];
                float along = radius / Mathf.Tan(half);
                Vector2 centre = corner + (u + w).normalized * (radius / Mathf.Sin(half));
                Vector2 from = corner + u * along - centre, to = corner + w * along - centre;
                bool convex = Cross(corner - prev, next - corner) > 0f;

                float start = Mathf.Atan2(from.y, from.x);
                float sweep = Mathf.DeltaAngle(start * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int s = 0; s <= Segments[i]; s++)
                {
                    float angle = start + sweep * s / Segments[i];
                    var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    points.Add(centre + radial * radius);
                    normals.Add(convex ? radial : -radial);
                }
            }
        }

        /// <summary>Triangles of a simple counter-clockwise polygon (ear clipping), as index triples into it.</summary>
        public static List<int> Triangulate(IReadOnlyList<Vector2> polygon)
        {
            var triangles = new List<int>();
            var open = new List<int>();
            for (int i = 0; i < polygon.Count; i++)
            {
                open.Add(i);
            }

            int guard = polygon.Count * polygon.Count;
            while (open.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < open.Count && !clipped; i++)
                {
                    int a = open[(i + open.Count - 1) % open.Count], b = open[i], c = open[(i + 1) % open.Count];
                    if (Cross(polygon[b] - polygon[a], polygon[c] - polygon[b]) <= 1e-9f)
                    {
                        continue;
                    }

                    bool ear = true;
                    foreach (int p in open)
                    {
                        if (p != a && p != b && p != c && Inside(polygon[p], polygon[a], polygon[b], polygon[c]))
                        {
                            ear = false;
                            break;
                        }
                    }

                    if (!ear)
                    {
                        continue;
                    }

                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    open.RemoveAt(i);
                    clipped = true;
                }

                if (!clipped)
                {
                    break;
                }
            }

            if (open.Count == 3)
            {
                triangles.Add(open[0]);
                triangles.Add(open[1]);
                triangles.Add(open[2]);
            }

            return triangles;
        }

        /// <summary>
        /// A tone of <paramref name="color"/> (sRGB): 0 = the colour itself, towards 1 a warm white
        /// (light), towards -1 a deeper, more orange shade of it (shadow).
        /// </summary>
        public static Color Tone(Color color, float k)
        {
            k = Mathf.Clamp(k, -1f, 1f);
            if (k >= 0f)
            {
                return Color.Lerp(color, new Color(1f, 0.98f, 0.9f, color.a), k);
            }

            Color.RGBToHSV(color, out float h, out float s, out float v);
            Color deep = Color.HSVToRGB(Mathf.Repeat(h - 0.04f, 1f), Mathf.Min(1f, s * 1.1f + 0.1f), v * 0.55f);
            deep.a = color.a;
            return Color.Lerp(color, deep, -k);
        }

        /// <summary>The body: rounded, bevelled, shaded in <paramref name="color"/> (sRGB), <paramref name="height"/> tall.</summary>
        public static Mesh BuildBody(float height, Color color)
        {
            var outer = new List<Vector2>();
            var normals = new List<Vector2>();
            Contour(outer, normals);

            var mesh = new MeshData();
            float half = Depth * 0.5f;

            // Each side is lit as seen from it. The front (-z) is seen with +x to the right; on the
            // back +x is to the left, so x is mirrored there and the light comes from the left too.
            mesh.Prism(outer, normals, -BevelWidth, half, 0f, half - BevelDepth,
                (p, side) => Tone(color, FaceShade(-p.x * side, p.y)),
                (n, side) => Tone(color, BevelShade(new Vector2(-n.x * side, n.y))),
                n => Tone(color, SideShade(n)));

            foreach (float side in new[] { -1f, 1f })
            {
                Color glint = Tone(color, 0.9f);
                mesh.Flat(Capsule(new Vector2(0.05f * side, 0.60f), new Vector2(0.05f * side, 0.86f), 0.018f), side * (half + GlintLift), glint);
                mesh.Flat(Capsule(new Vector2(0.035f * side, 0.192f), new Vector2(0.1215f * side, 0.326f), 0.016f), side * (half + GlintLift), glint);
            }

            return mesh.ToMesh("Hint Arrow", height);
        }

        /// <summary>The outline: the body grown by the rim's width all round, white (the material gives the ink).</summary>
        public static Mesh BuildShell(float height)
        {
            var outer = new List<Vector2>();
            var normals = new List<Vector2>();
            Contour(outer, normals);

            var mesh = new MeshData();
            float half = Depth * 0.5f;
            mesh.Prism(outer, normals, -BevelWidth + OutlineWidth * Mitre, half + OutlineWidth,
                OutlineWidth, half - BevelDepth + OutlineWidth * Mitre,
                (p, side) => Color.white, (n, side) => Color.white, n => Color.white);
            return mesh.ToMesh("Hint Arrow Outline", height);
        }

        /// <summary>The height offset of the bob <paramref name="time"/> seconds in (0 at the start, never below 0).</summary>
        public static float BobOffset(float time, float bob, float seconds)
        {
            return bob * 0.5f * (1f - Mathf.Cos(time / Mathf.Max(0.01f, seconds) * 2f * Mathf.PI));
        }

        /// <summary>The face: lighter towards the tail and the light, deeper towards the tip.</summary>
        private static float FaceShade(float x, float y) => -0.32f + 0.48f * y - 0.12f * x / 0.31f;

        /// <summary>The bevel catches the light on the upper left edges and falls into shade on the lower right.</summary>
        private static float BevelShade(Vector2 normal) => 0.2f + 0.75f * Vector2.Dot(normal, LightFrom);

        /// <summary>
        /// The sides, seen when it turns: darker than the face, lighter where they face up. Only up
        /// and down - a side wall stands on the right of the front and on the left of the back, so
        /// a light from one side would be wrong on one of them.
        /// </summary>
        private static float SideShade(Vector2 normal) => -0.5f + 0.45f * normal.y;

        /// <summary>A rounded stripe from <paramref name="from"/> to <paramref name="to"/>, counter-clockwise.</summary>
        private static List<Vector2> Capsule(Vector2 from, Vector2 to, float radius, int segments = 6)
        {
            Vector2 along = (to - from).normalized;
            var right = new Vector2(along.y, -along.x);
            var points = new List<Vector2>();
            for (int s = 0; s <= segments; s++)
            {
                float a = Mathf.PI * s / segments;
                points.Add(to + (right * Mathf.Cos(a) + along * Mathf.Sin(a)) * radius);
            }

            for (int s = 0; s <= segments; s++)
            {
                float a = Mathf.PI * s / segments;
                points.Add(from - (right * Mathf.Cos(a) + along * Mathf.Sin(a)) * radius);
            }

            // Mirrored on the back the order turns clockwise: the triangulation wants it counter-clockwise.
            if (SignedArea(points) < 0f)
            {
                points.Reverse();
            }

            return points;
        }

        private static float SignedArea(IReadOnlyList<Vector2> polygon)
        {
            float area = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                area += Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
            }

            return area * 0.5f;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, p - a) > 0f && Cross(c - b, p - b) > 0f && Cross(a - c, p - c) > 0f;
        }

        /// <summary>
        /// Vertices, colours and triangles of a mesh in the making, in units of the height. Faces
        /// look outward (clockwise seen from outside), so the outline can be drawn from behind.
        /// </summary>
        private sealed class MeshData
        {
            private readonly List<Vector3> m_Vertices = new();
            private readonly List<Color> m_Colors = new();
            private readonly List<int> m_Triangles = new();

            /// <summary>
            /// The contour pushed out to a prism with a bevel at front (-z) and back (+z): the caps
            /// on the contour offset by <paramref name="capOffset"/> at ±<paramref name="capZ"/>,
            /// the bevel down to the contour offset by <paramref name="edgeOffset"/> at
            /// ±<paramref name="edgeZ"/>, the sides between. Cap, bevel and sides have vertices of
            /// their own, so they meet in crisp edges.
            /// </summary>
            public void Prism(List<Vector2> contour, List<Vector2> normals, float capOffset, float capZ, float edgeOffset, float edgeZ,
                System.Func<Vector2, float, Color> face, System.Func<Vector2, float, Color> bevel, System.Func<Vector2, Color> sides)
            {
                int n = contour.Count;
                var cap = new Vector2[n];
                var edge = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    cap[i] = contour[i] + normals[i] * capOffset;
                    edge[i] = contour[i] + normals[i] * edgeOffset;
                }

                List<int> capTriangles = Triangulate(cap);
                foreach (float side in new[] { -1f, 1f })
                {
                    // The cap. Counter-clockwise in x/y is clockwise seen from +z: flipped for the front.
                    int b = m_Vertices.Count;
                    for (int i = 0; i < n; i++)
                    {
                        Add(cap[i], side * capZ, face(cap[i], side));
                    }

                    for (int t = 0; t < capTriangles.Count; t += 3)
                    {
                        if (side < 0f)
                        {
                            Triangle(b + capTriangles[t], b + capTriangles[t + 2], b + capTriangles[t + 1]);
                        }
                        else
                        {
                            Triangle(b + capTriangles[t], b + capTriangles[t + 1], b + capTriangles[t + 2]);
                        }
                    }

                    // The bevel ring, from the cap out to the edge.
                    int r = m_Vertices.Count;
                    for (int i = 0; i < n; i++)
                    {
                        Color c = bevel(normals[i], side);
                        Add(cap[i], side * capZ, c);
                        Add(edge[i], side * edgeZ, c);
                    }

                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        if (side < 0f)
                        {
                            Quad(r + 2 * i, r + 2 * j, r + 2 * j + 1, r + 2 * i + 1);
                        }
                        else
                        {
                            Quad(r + 2 * i + 1, r + 2 * j + 1, r + 2 * j, r + 2 * i);
                        }
                    }

                }

                // The sides, front edge to back edge.
                int s0 = m_Vertices.Count;
                for (int i = 0; i < n; i++)
                {
                    Color c = sides(normals[i]);
                    Add(edge[i], -edgeZ, c);
                    Add(edge[i], edgeZ, c);
                }

                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Quad(s0 + 2 * i, s0 + 2 * j, s0 + 2 * j + 1, s0 + 2 * i + 1);
                }
            }

            /// <summary>A flat shape at depth <paramref name="z"/>, facing away from the body's middle.</summary>
            public void Flat(List<Vector2> polygon, float z, Color color)
            {
                int b = m_Vertices.Count;
                foreach (Vector2 p in polygon)
                {
                    Add(p, z, color);
                }

                List<int> triangles = Triangulate(polygon);
                for (int t = 0; t < triangles.Count; t += 3)
                {
                    if (z < 0f)
                    {
                        Triangle(b + triangles[t], b + triangles[t + 2], b + triangles[t + 1]);
                    }
                    else
                    {
                        Triangle(b + triangles[t], b + triangles[t + 1], b + triangles[t + 2]);
                    }
                }
            }

            public Mesh ToMesh(string name, float height)
            {
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                var vertices = new List<Vector3>(m_Vertices.Count);
                var colors = new List<Color>(m_Colors.Count);
                for (int i = 0; i < m_Vertices.Count; i++)
                {
                    vertices.Add(m_Vertices[i] * height);

                    // The shader takes the vertex colour as it is: in a linear project it has to be linear already.
                    colors.Add(linear ? m_Colors[i].linear : m_Colors[i]);
                }

                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(m_Triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            private void Add(Vector2 p, float z, Color color)
            {
                m_Vertices.Add(new Vector3(p.x, p.y, z));
                m_Colors.Add(color);
            }

            private void Triangle(int a, int b, int c)
            {
                m_Triangles.Add(a);
                m_Triangles.Add(b);
                m_Triangles.Add(c);
            }

            /// <summary>a-b-c-d in order round the quad, clockwise seen from where it faces.</summary>
            private void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }
        }

        #endregion

        #region Unity Event Functions

        private void Awake()
        {
            m_Body = new GameObject("Arrow").transform;
            m_Body.SetParent(transform, false);
            m_Home = Vector3.zero;

            // On the rendering layers of what it points at (the room's lights), like everything around it.
            Renderer near = transform.parent != null ? transform.parent.GetComponentInChildren<Renderer>(true) : null;
            if (near != null)
            {
                m_RenderingLayers = near.renderingLayerMask;
            }

            Add("Fill", m_Fill, BuildBody(m_Height, m_Color));
            if (m_Outline != null)
            {
                Add("Outline", m_Outline, BuildShell(m_Height));
            }
        }

        private void Update()
        {
            float t = Time.time;
            m_Body.localPosition = m_Home + Vector3.up * BobOffset(t, m_Bob, m_BobSeconds);
            m_Body.localRotation = Quaternion.Euler(0f, t * m_TurnSpeed, 0f);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in m_Meshes)
            {
                if (mesh != null)
                {
                    Destroy(mesh);
                }
            }

            m_Meshes.Clear();
        }

        #endregion

        private void Add(string name, Material material, Mesh mesh)
        {
            m_Meshes.Add(mesh);
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(m_Body, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderingLayerMask = m_RenderingLayers;
            part.layer = gameObject.layer;
        }
    }
}
