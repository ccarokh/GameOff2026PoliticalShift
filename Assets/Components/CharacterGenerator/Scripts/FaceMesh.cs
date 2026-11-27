using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * The geometry of the procedural face (#3516) for the body's skinned mesh: simple shapes
     * made in a bone's own frame and moved into the space of "Visual", each vertex on one
     * face bone (its index into FaceRig.Bones.All). Colours are spots on the palette (UV).
     * Every triangle is turned to face along its normals, so no shape has to care about the
     * winding order.
     */
    public sealed class FaceMesh
    {
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<int> Bones = new();
        public readonly List<int> Triangles = new();

        private readonly Transform m_Visual;

        public FaceMesh(Transform visual)
        {
            m_Visual = visual;
        }

        public void AddEllipsoid(int bone, Transform frame, Vector3 center, Vector3 radii, Vector2 uv, int segments, int rings)
        {
            Matrix4x4 m = Frame(frame);
            int start = Vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, ring / (float)rings);
                for (int segment = 0; segment <= segments; segment++)
                {
                    float angle = segment / (float)segments * Mathf.PI * 2f;
                    var unit = new Vector3(Mathf.Cos(angle) * Mathf.Cos(latitude), Mathf.Sin(latitude), Mathf.Sin(angle) * Mathf.Cos(latitude));
                    Vector3 normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                    Add(m, center + Vector3.Scale(unit, radii), normal, uv, bone);
                }
            }

            Grid(start, segments, rings);
        }

        /// <summary>Half a sphere round the frame's origin: the upper (y ≥ 0) or the lower half - a lid.</summary>
        public void AddHemisphere(int bone, Transform frame, float radius, bool upper, Vector2 uv, int segments, int rings)
        {
            Matrix4x4 m = Frame(frame);
            int start = Vertices.Count;
            float sign = upper ? 1f : -1f;
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = ring / (float)rings * Mathf.PI * 0.5f * sign;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float angle = segment / (float)segments * Mathf.PI * 2f;
                    var unit = new Vector3(Mathf.Cos(angle) * Mathf.Cos(latitude), Mathf.Sin(latitude), Mathf.Sin(angle) * Mathf.Cos(latitude));
                    Add(m, unit * radius, unit, uv, bone);
                }
            }

            Grid(start, segments, rings);
        }

        /// <summary>A tube along an arc in the frame's xy plane (angles in degrees, 0 = +x, 90 = up): ^^ eyes.</summary>
        public void AddArc(int bone, Transform frame, Vector3 center, float radius, float from, float to, float tube, Vector2 uv)
        {
            var points = new List<Vector3>();
            const int Steps = 10;
            for (int i = 0; i <= Steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)Steps) * Mathf.Deg2Rad;
                points.Add(center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
            }

            Tube(bone, Frame(frame), points, tube, uv);
        }

        /// <summary>A straight bar through the frame's origin, turned by <paramref name="angle"/> (deg) in its xy plane: one stroke of an X.</summary>
        public void AddBar(int bone, Transform frame, float angle, float length, float thickness, Vector2 uv)
        {
            float a = angle * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Tube(bone, Frame(frame), new List<Vector3> { -direction * (length * 0.5f), direction * (length * 0.5f) }, thickness * 0.5f, uv);
        }

        /// <summary>A flat spiral in the frame's xy plane: dizzy eyes.</summary>
        public void AddSpiral(int bone, Transform frame, float radius, float turns, float tube, Vector2 uv)
        {
            var points = new List<Vector3>();
            int steps = Mathf.CeilToInt(turns * 16f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = t * turns * Mathf.PI * 2f;
                points.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius * Mathf.Lerp(0.12f, 1f, t)));
            }

            Tube(bone, Frame(frame), points, tube, uv);
        }

        /// <summary>A flat five-pointed star facing +z: starry eyes.</summary>
        public void AddStar(int bone, Transform frame, float radius, float thickness, Vector2 uv)
        {
            Matrix4x4 m = Frame(frame);
            int middle = Vertices.Count;
            Add(m, new Vector3(0f, 0f, thickness), Vector3.forward, uv, bone);
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.PI * 0.5f + i / 10f * Mathf.PI * 2f;
                float r = i % 2 == 0 ? radius : radius * 0.45f;
                Add(m, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, thickness), Vector3.forward, uv, bone);
            }

            for (int i = 0; i < 10; i++)
            {
                Triangle(middle, middle + 1 + i, middle + 2 + i);
            }
        }

        /// <summary>
        /// A five-pointed star at <paramref name="center"/> in the frame's xy plane that shows
        /// from the front and the back: stars circling the head, sparkles.
        /// </summary>
        public void AddStarBothSides(int bone, Transform frame, Vector3 center, float radius, float thickness, Vector2 uv)
        {
            Matrix4x4 m = Frame(frame);
            for (int face = -1; face <= 1; face += 2)
            {
                var normal = new Vector3(0f, 0f, face);
                int middle = Vertices.Count;
                Add(m, center + normal * thickness, normal, uv, bone);
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.PI * 0.5f + i / 10f * Mathf.PI * 2f;
                    float r = i % 2 == 0 ? radius : radius * 0.45f;
                    Add(m, center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, face * thickness * 0.3f), normal, uv, bone);
                }

                for (int i = 0; i < 10; i++)
                {
                    Triangle(middle, middle + 1 + i, middle + 2 + i);
                }
            }
        }

        /// <summary>A tube through <paramref name="points"/> (the frame's space): strokes of ! and ?, gloom lines.</summary>
        public void AddTube(int bone, Transform frame, List<Vector3> points, float radius, Vector2 uv)
        {
            Tube(bone, Frame(frame), points, radius, uv);
        }

        /// <summary>A box centred at <paramref name="center"/> in the frame: teeth.</summary>
        public void AddBox(int bone, Transform frame, Vector3 center, Vector3 size, Vector2 uv)
        {
            Matrix4x4 m = Frame(frame);
            Vector3 h = size * 0.5f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            foreach (Vector3 axis in axes)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 normal = axis * sign;
                    Vector3 u = axis == Vector3.right ? Vector3.up : Vector3.right;
                    Vector3 v = Vector3.Cross(normal, u);
                    Vector3 c = center + Vector3.Scale(normal, h);
                    Vector3 du = Vector3.Scale(u, h);
                    Vector3 dv = Vector3.Scale(v, h);
                    int start = Vertices.Count;
                    Add(m, c - du - dv, normal, uv, bone);
                    Add(m, c + du - dv, normal, uv, bone);
                    Add(m, c + du + dv, normal, uv, bone);
                    Add(m, c - du + dv, normal, uv, bone);
                    Quad(start, start + 1, start + 2, start + 3);
                }
            }
        }

        /// <summary>A lip: a tube through the given lip bones, each ring on its own bone, so the lip bends with them.</summary>
        public void AddLip(FaceRig.Bones bones, Transform[] points, float radius, Vector2 uv)
        {
            const int Sides = 6;
            int start = Vertices.Count;
            for (int i = 0; i < points.Length; i++)
            {
                Matrix4x4 m = Frame(points[i]);
                int bone = bones.All.IndexOf(points[i]);
                // Thinner towards the corners.
                float t = i / (float)(points.Length - 1);
                float r = radius * Mathf.Lerp(0.6f, 1f, Mathf.Sin(t * Mathf.PI));
                for (int s = 0; s < Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2f;
                    var normal = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                    Add(m, normal * r, normal, uv, bone);
                }
            }

            for (int i = 0; i < points.Length - 1; i++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int a = start + i * Sides + s;
                    int b = start + i * Sides + (s + 1) % Sides;
                    Quad(a, b, b + Sides, a + Sides);
                }
            }
        }

        /// <summary>The dark inside of the mouth: between the two lips, a little behind them.</summary>
        public void AddMouthInside(FaceRig.Bones bones, Transform[] upper, Transform[] lower, float depth, Vector2 uv)
        {
            int start = Vertices.Count;
            for (int i = 0; i < upper.Length; i++)
            {
                Add(Frame(upper[i]), new Vector3(0f, 0f, depth), Vector3.forward, uv, bones.All.IndexOf(upper[i]));
                Add(Frame(lower[i]), new Vector3(0f, 0f, depth), Vector3.forward, uv, bones.All.IndexOf(lower[i]));
            }

            for (int i = 0; i < upper.Length - 1; i++)
            {
                int a = start + i * 2;
                Quad(a, a + 2, a + 3, a + 1);
            }
        }

        private void Tube(int bone, Matrix4x4 m, List<Vector3> points, float radius, Vector2 uv)
        {
            const int Sides = 6;
            int start = Vertices.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 along = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(along, Vector3.forward).normalized;
                if (side.sqrMagnitude < 1e-6f)
                {
                    side = Vector3.up;
                }

                Vector3 other = Vector3.Cross(side, along);
                for (int s = 0; s < Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2f;
                    Vector3 normal = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    Add(m, points[i] + normal * radius, normal, uv, bone);
                }
            }

            for (int i = 0; i < points.Count - 1; i++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int a = start + i * Sides + s;
                    int b = start + i * Sides + (s + 1) % Sides;
                    Quad(a, b, b + Sides, a + Sides);
                }
            }
        }

        /// <summary>The bone's frame in the space of Visual (the skeleton below Visual carries no scale).</summary>
        private Matrix4x4 Frame(Transform frame) => m_Visual.worldToLocalMatrix * frame.localToWorldMatrix;

        private void Add(Matrix4x4 m, Vector3 local, Vector3 normal, Vector2 uv, int bone)
        {
            Vertices.Add(m.MultiplyPoint3x4(local));
            Normals.Add(m.MultiplyVector(normal).normalized);
            Uvs.Add(uv);
            Bones.Add(bone);
        }

        private void Grid(int start, int segments, int rows)
        {
            int stride = segments + 1;
            for (int row = 0; row < rows; row++)
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = start + row * stride + segment;
                    Quad(a, a + 1, a + 1 + stride, a + stride);
                }
            }
        }

        private void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        /// <summary>A triangle facing along its vertices' normals (Unity: cross(b - a, c - a) points out).</summary>
        private void Triangle(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            if (face.sqrMagnitude < 1e-16f)
            {
                return;
            }

            Vector3 normal = Normals[a] + Normals[b] + Normals[c];
            Triangles.Add(a);
            if (Vector3.Dot(face, normal) >= 0f)
            {
                Triangles.Add(b);
                Triangles.Add(c);
            }
            else
            {
                Triangles.Add(c);
                Triangles.Add(b);
            }
        }
    }
}
