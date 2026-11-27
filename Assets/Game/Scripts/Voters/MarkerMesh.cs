using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * Builds the simple shapes of the party markers (#3506) into one mesh with a submesh per
     * material: spheres, a dome, a brim, discs with a texture, a torus, strips, a tilted band,
     * cylinders and a cone. Normals come with the shapes; every triangle is turned to face
     * along them, so no shape has to care about the winding order.
     */
    public sealed class MarkerMesh
    {
        private readonly List<Vector3> m_Vertices = new();
        private readonly List<Vector3> m_Normals = new();
        private readonly List<Vector2> m_Uvs = new();
        private readonly List<int>[] m_Triangles;

        public MarkerMesh(int submeshes)
        {
            m_Triangles = new List<int>[Mathf.Max(1, submeshes)];
            for (int i = 0; i < m_Triangles.Length; i++)
            {
                m_Triangles[i] = new List<int>();
            }
        }

        public int VertexCount => m_Vertices.Count;

        public int TriangleCount(int submesh) => m_Triangles[submesh].Count / 3;

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(m_Vertices);
            mesh.SetNormals(m_Normals);
            mesh.SetUVs(0, m_Uvs);
            mesh.subMeshCount = m_Triangles.Length;
            for (int i = 0; i < m_Triangles.Length; i++)
            {
                mesh.SetTriangles(m_Triangles[i], i);
            }

            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>An ellipsoid; u runs round it with u 0.25 in front (+z) and 0.75 behind.</summary>
        public void AddSphere(int submesh, Vector3 center, Vector3 radii, int segments, int rings)
        {
            int start = m_Vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float v = ring / (float)rings;
                float latitude = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, v);
                for (int segment = 0; segment <= segments; segment++)
                {
                    float u = segment / (float)segments;
                    Vector3 unit = Round(u * Mathf.PI * 2f, latitude);
                    Vector3 point = Vector3.Scale(unit, radii);
                    Vector3 normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                    Add(center + point, normal, new Vector2(u, v));
                }
            }

            Grid(submesh, start, segments, rings);
        }

        /// <summary>The top of a sphere, from <paramref name="bottomAngle"/> (elevation, rad) up to the pole.</summary>
        public void AddDome(int submesh, Vector3 center, float radius, float bottomAngle, int segments, int rings)
        {
            int start = m_Vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float v = ring / (float)rings;
                float latitude = Mathf.Lerp(bottomAngle, Mathf.PI * 0.5f, v);
                for (int segment = 0; segment <= segments; segment++)
                {
                    float u = segment / (float)segments;
                    Vector3 unit = Round(u * Mathf.PI * 2f, latitude);
                    Add(center + unit * radius, unit, new Vector2(u, v));
                }
            }

            Grid(submesh, start, segments, rings);
        }

        /// <summary>
        /// A cap's brim: a flat half moon in front, from a circle of <paramref name="inner"/>
        /// radius round <paramref name="center"/> up to <paramref name="length"/> forward,
        /// sloping down by <paramref name="droop"/> (m per m); top and bottom side.
        /// </summary>
        public void AddBrim(int submesh, Vector3 center, float inner, float length, float droop, int segments)
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 normal = side == 0 ? Vector3.up : Vector3.down;
                int start = m_Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = Mathf.Lerp(-0.95f, 0.95f, i / (float)segments);
                    var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    float reach = length * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle)), 0.6f);
                    Vector3 from = center + direction * (inner - 0.02f);
                    Vector3 to = center + direction * (inner + reach) + Vector3.up * (droop * reach);
                    float offset = side == 0 ? 0.004f : -0.004f;
                    Add(from + Vector3.up * offset, normal, new Vector2(i / (float)segments, 0f));
                    Add(to + Vector3.up * offset, normal, new Vector2(i / (float)segments, 1f));
                }

                for (int i = 0; i < segments; i++)
                {
                    int a = start + i * 2;
                    Quad(submesh, a, a + 1, a + 3, a + 2);
                }
            }
        }

        /// <summary>
        /// A flat disc facing <paramref name="normal"/>; the texture lies on it upright
        /// (<paramref name="up"/>) and unmirrored for somebody looking at it.
        /// </summary>
        public void AddDisc(int submesh, Vector3 center, Vector3 normal, Vector3 up, float radius, int segments)
        {
            normal = normal.normalized;
            Vector3 right = Vector3.Cross(normal, up).normalized;
            up = Vector3.Cross(right, normal).normalized;
            int middle = m_Vertices.Count;
            Add(center, normal, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                Add(center + (right * x + up * y) * radius, normal, new Vector2(0.5f + 0.5f * x, 0.5f + 0.5f * y));
            }

            for (int i = 0; i < segments; i++)
            {
                Triangle(submesh, middle, middle + 1 + i, middle + 2 + i);
            }
        }

        /// <summary>A torus round the up axis; u runs round the ring <paramref name="uRepeat"/> times.</summary>
        public void AddTorus(int submesh, Vector3 center, float radius, float tube, int segments, int sides, float uRepeat)
        {
            int start = m_Vertices.Count;
            for (int side = 0; side <= sides; side++)
            {
                float v = side / (float)sides;
                float around = v * Mathf.PI * 2f;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float u = segment / (float)segments;
                    float angle = u * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    Vector3 normal = outward * Mathf.Cos(around) + Vector3.up * Mathf.Sin(around);
                    Add(center + outward * radius + normal * tube, normal, new Vector2(u * uRepeat, v));
                }
            }

            Grid(submesh, start, segments, sides);
        }

        /// <summary>
        /// A flat box from <paramref name="top"/> to <paramref name="bottom"/> (a ribbon, a
        /// scarf's end); u runs along it <paramref name="uRepeat"/> times, v across.
        /// </summary>
        public void AddStrip(int submesh, Vector3 top, Vector3 bottom, float width, float thickness, float uRepeat)
        {
            Vector3 along = bottom - top;
            Vector3 across = Vector3.ProjectOnPlane(Vector3.right, along).normalized * (width * 0.5f);
            Vector3 depth = Vector3.Cross(across, along).normalized * (thickness * 0.5f);
            if (Vector3.Dot(depth, Vector3.forward) < 0f)
            {
                depth = -depth;
            }

            Box(submesh, top, bottom, across, depth, uRepeat);
        }

        /// <summary>
        /// A band round the body, tilted by <paramref name="tilt"/> (rad) so it rises to the
        /// right (+x): an ellipse that fits round an upright cylinder of <paramref name="radius"/>.
        /// </summary>
        public void AddTiltedBand(int submesh, Vector3 center, float radius, float tilt, float width, int segments)
        {
            var axisX = new Vector3(Mathf.Cos(tilt), Mathf.Sin(tilt), 0f);
            Vector3 axisZ = Vector3.forward;
            Vector3 bandUp = Vector3.Cross(axisZ, axisX).normalized;
            float a = radius / Mathf.Cos(tilt);
            int start = m_Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float angle = u * Mathf.PI * 2f;
                Vector3 point = center + axisX * (a * Mathf.Cos(angle)) + axisZ * (radius * Mathf.Sin(angle));
                Vector3 normal = new Vector3(point.x - center.x, 0f, point.z - center.z).normalized;
                Add(point + bandUp * (width * 0.5f), normal, new Vector2(u, 1f));
                Add(point - bandUp * (width * 0.5f), normal, new Vector2(u, 0f));
            }

            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Quad(submesh, k, k + 2, k + 3, k + 1);
            }
        }

        /// <summary>A closed cylinder standing on <paramref name="center"/> along <paramref name="axis"/>.</summary>
        public void AddCylinder(int submesh, Vector3 center, Vector3 axis, float radius, float height, int segments)
        {
            axis = axis.normalized;
            Vector3 right = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, axis);
            Vector3 top = center + axis * height;
            int start = m_Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                Vector3 outward = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                Add(center + outward * radius, outward, new Vector2(i / (float)segments, 0f));
                Add(top + outward * radius, outward, new Vector2(i / (float)segments, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Quad(submesh, k, k + 1, k + 3, k + 2);
            }

            int middle = m_Vertices.Count;
            Add(top, axis, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                Add(top + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius, axis, new Vector2(0.5f, 0.5f));
            }

            for (int i = 0; i < segments; i++)
            {
                Triangle(submesh, middle, middle + 1 + i, middle + 2 + i);
            }
        }

        /// <summary>A cone with its base round <paramref name="center"/> and the tip <paramref name="height"/> along <paramref name="direction"/>.</summary>
        public void AddCone(int submesh, Vector3 center, Vector3 direction, float radius, float height, int segments)
        {
            direction = direction.normalized;
            Vector3 right = Vector3.Cross(direction, Mathf.Abs(direction.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, direction);
            Vector3 tip = center + direction * height;
            int start = m_Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                Vector3 outward = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                Vector3 normal = (outward * height + direction * radius).normalized;
                Add(center + outward * radius, normal, new Vector2(i / (float)segments, 0f));
                Add(tip, normal, new Vector2(i / (float)segments, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Triangle(submesh, k, k + 1, k + 2);
            }
        }

        private void Box(int submesh, Vector3 top, Vector3 bottom, Vector3 across, Vector3 depth, float uRepeat)
        {
            Vector3 along = (bottom - top).normalized;
            // Front and back carry the texture along the length; the narrow sides are plain.
            Face(submesh, top + depth, bottom + depth, across, depth.normalized, uRepeat);
            Face(submesh, top - depth, bottom - depth, across, -depth.normalized, uRepeat);
            Face(submesh, top + across, bottom + across, depth, across.normalized, uRepeat);
            Face(submesh, top - across, bottom - across, depth, -across.normalized, uRepeat);
            int start = m_Vertices.Count;
            Add(bottom - across - depth, along, Vector2.zero);
            Add(bottom + across - depth, along, Vector2.zero);
            Add(bottom + across + depth, along, Vector2.zero);
            Add(bottom - across + depth, along, Vector2.zero);
            Quad(submesh, start, start + 1, start + 2, start + 3);
        }

        private void Face(int submesh, Vector3 top, Vector3 bottom, Vector3 half, Vector3 normal, float uRepeat)
        {
            int start = m_Vertices.Count;
            Add(top - half, normal, new Vector2(0f, 0f));
            Add(top + half, normal, new Vector2(0f, 1f));
            Add(bottom + half, normal, new Vector2(uRepeat, 1f));
            Add(bottom - half, normal, new Vector2(uRepeat, 0f));
            Quad(submesh, start, start + 1, start + 2, start + 3);
        }

        private static Vector3 Round(float angle, float latitude)
        {
            // angle 0 points left (-x), a quarter turn later forward (+z).
            float flat = Mathf.Cos(latitude);
            return new Vector3(-Mathf.Cos(angle) * flat, Mathf.Sin(latitude), Mathf.Sin(angle) * flat);
        }

        private void Add(Vector3 position, Vector3 normal, Vector2 uv)
        {
            m_Vertices.Add(position);
            m_Normals.Add(normal);
            m_Uvs.Add(uv);
        }

        private void Grid(int submesh, int start, int segments, int rows)
        {
            int stride = segments + 1;
            for (int row = 0; row < rows; row++)
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = start + row * stride + segment;
                    Quad(submesh, a, a + 1, a + 1 + stride, a + stride);
                }
            }
        }

        private void Quad(int submesh, int a, int b, int c, int d)
        {
            Triangle(submesh, a, b, c);
            Triangle(submesh, a, c, d);
        }

        /// <summary>Adds a triangle facing along its vertices' normals (Unity: cross(b - a, c - a) points out).</summary>
        private void Triangle(int submesh, int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(m_Vertices[b] - m_Vertices[a], m_Vertices[c] - m_Vertices[a]);
            if (face.sqrMagnitude < 1e-14f)
            {
                return;
            }

            Vector3 normal = m_Normals[a] + m_Normals[b] + m_Normals[c];
            List<int> triangles = m_Triangles[submesh];
            if (Vector3.Dot(face, normal) >= 0f)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            else
            {
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
            }
        }
    }
}
