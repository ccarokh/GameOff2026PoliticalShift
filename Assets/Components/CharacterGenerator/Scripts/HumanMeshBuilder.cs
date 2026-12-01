using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /**
     * The meshes of the procedural human look (#3493), in kit space: feet at 0, the body a
     * capsule of radius 0.5 with its straight part from y 0.5 to 1.5, the face along +Z.
     * They carry no colours of their own: every vertex gets a UV that points into the
     * capsule palette (CapsulePalette), so all of them share the kit's palette material -
     * no material instances, the SRP batcher stays happy.
     */
    public static class HumanMeshBuilder
    {
        public const float Radius = 0.5f;
        public const float BottomY = 0.5f;
        public const float TopY = 1.5f;
        public const float Height = 2f;

        const int Segments = 20;
        const int HemisphereSteps = 6;
        // A ring every 0.1: the body bends in a curve between hips, spine and chest, and the
        // clothes of an outfit lie a few millimetres above it - with coarse rings they would cut through.
        const int CylinderSteps = 10;

        /// <summary>
        /// The body: a capsule in bands from the feet up - trousers, stripe, shirt, stripe,
        /// skin. At every band edge the ring of vertices is doubled, one ring in the colour
        /// below and one in the colour above, so the edge stays sharp.
        /// </summary>
        public static Mesh BuildBody(HumanLook look)
        {
            var bands = Bands(look);
            var ys = new List<float>();
            for (int i = 0; i <= HemisphereSteps; i++)
                ys.Add(BottomY + Radius * Mathf.Sin(Mathf.Lerp(-90f, 0f, i / (float)HemisphereSteps) * Mathf.Deg2Rad));
            for (int i = 1; i < CylinderSteps; i++)
                ys.Add(Mathf.Lerp(BottomY, TopY, i / (float)CylinderSteps));
            for (int i = 0; i <= HemisphereSteps; i++)
                ys.Add(TopY + Radius * Mathf.Sin(Mathf.Lerp(0f, 90f, i / (float)HemisphereSteps) * Mathf.Deg2Rad));

            var edges = new List<float>();
            for (int i = 1; i < bands.Count; i++)
                edges.Add(bands[i].From);

            // Rings: (height, band). An edge gives two rings at the same height.
            var rings = new List<(float y, int band, bool edgeTop)>();
            var all = new SortedSet<float>(ys);
            foreach (float edge in edges)
                all.Add(edge);
            foreach (float y in all)
            {
                int edgeIndex = edges.IndexOf(y);
                if (edgeIndex >= 0)
                {
                    rings.Add((y, edgeIndex, false));
                    rings.Add((y, edgeIndex + 1, true));
                }
                else
                {
                    rings.Add((y, BandAt(bands, y), false));
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r < rings.Count; r++)
            {
                (float y, int band, _) = rings[r];
                Profile(y, out float radius, out float normalY, out float normalOut);
                // Like the kit's baked shading: a little darker towards the feet.
                Vector2 uv = bands[band].Color.Shifted((y - 1f) * 0.03f).ToUv();
                for (int s = 0; s < Segments; s++)
                {
                    float angle = s / (float)Segments * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    vertices.Add(dir * radius + Vector3.up * y);
                    normals.Add((dir * normalOut + Vector3.up * normalY).normalized);
                    uvs.Add(uv);
                }
            }

            for (int r = 0; r < rings.Count - 1; r++)
            {
                if (rings[r + 1].edgeTop)
                    continue; // the two rings of an edge lie on top of each other
                AddStrip(triangles, r * Segments, (r + 1) * Segments, Segments);
            }

            return Finish("Human Body", vertices, normals, uvs, triangles);
        }

        /// <summary>A UV sphere of radius 0.5 around the origin in one palette colour (nose, ears, bun).</summary>
        public static Mesh BuildSphere(PaletteColor color, string name)
        {
            const int Rings = 6;
            const int Around = 10;
            Vector2 uv = color.ToUv();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r <= Rings; r++)
            {
                float lat = Mathf.Lerp(-90f, 90f, r / (float)Rings) * Mathf.Deg2Rad;
                for (int s = 0; s < Around; s++)
                {
                    float lon = s / (float)Around * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                    vertices.Add(n * 0.5f);
                    normals.Add(n);
                    uvs.Add(uv);
                }
            }

            for (int r = 0; r < Rings; r++)
                AddStrip(triangles, r * Around, (r + 1) * Around, Around);
            return Finish(name, vertices, normals, uvs, triangles);
        }

        /// <summary>
        /// A hair cap: a shell of <paramref name="radius"/> over the top of the head, down to
        /// <paramref name="frontY"/> at the face (the fringe) and to <paramref name="backY"/>
        /// at the back and the sides - below y 1.5 it follows the straight part of the capsule.
        /// </summary>
        public static Mesh BuildHairCap(PaletteColor color, float radius, float frontY, float backY)
        {
            const int Around = 24;
            const int Rows = 8;
            Vector2 uv = color.ToUv();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float quarter = radius * Mathf.PI * 0.5f;
            for (int r = 0; r <= Rows; r++)
            {
                for (int s = 0; s < Around; s++)
                {
                    float angle = s / (float)Around * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.85f, dir.z));
                    float cutY = Mathf.Lerp(backY, frontY, front);
                    float length = ArcLength(cutY, radius);
                    float s01 = r / (float)Rows;
                    float arc = length * s01;
                    float y, ring, nUp, nOut;
                    if (arc <= quarter)
                    {
                        float elevation = Mathf.PI * 0.5f - arc / radius;
                        y = TopY + radius * Mathf.Sin(elevation);
                        ring = radius * Mathf.Cos(elevation);
                        nUp = Mathf.Sin(elevation);
                        nOut = Mathf.Cos(elevation);
                    }
                    else
                    {
                        y = TopY - (arc - quarter);
                        ring = radius;
                        nUp = 0f;
                        nOut = 1f;
                    }

                    vertices.Add(dir * ring + Vector3.up * y);
                    normals.Add((dir * nOut + Vector3.up * nUp).normalized);
                    uvs.Add(uv);
                }
            }

            // Row 0 is the top of the head, so row r + 1 is the lower one.
            for (int r = 0; r < Rows; r++)
                AddStrip(triangles, (r + 1) * Around, r * Around, Around);
            return Finish("Hair", vertices, normals, uvs, triangles);
        }

        /// <summary>The bands of the body from the feet up: (start height, colour).</summary>
        public static List<(float From, PaletteColor Color)> Bands(HumanLook look)
        {
            var bands = new List<(float, PaletteColor)> { (0f, look.Pants) };
            float bottom = Mathf.Clamp(look.ShirtBottom, 0.05f, Height - 0.2f);
            float top = Mathf.Clamp(look.ShirtTop, bottom + 0.05f, Height - 0.1f);
            if (look.StripeBottomWidth > 0f)
                bands.Add((Mathf.Max(0.02f, bottom - look.StripeBottomWidth), look.StripeBottom));
            bands.Add((bottom, look.Shirt));
            bands.Add((top, look.StripeTopWidth > 0f ? look.StripeTop : look.Skin));
            if (look.StripeTopWidth > 0f)
                bands.Add((top + look.StripeTopWidth, look.Skin));
            return bands;
        }

        /// <summary>Distance from the top of the head down the surface to height <paramref name="y"/>.</summary>
        static float ArcLength(float y, float radius)
        {
            if (y >= TopY)
                return radius * (Mathf.PI * 0.5f - Mathf.Asin(Mathf.Clamp01((y - TopY) / radius)));
            return radius * Mathf.PI * 0.5f + (TopY - y);
        }

        static int BandAt(List<(float From, PaletteColor Color)> bands, float y)
        {
            int band = 0;
            for (int i = 0; i < bands.Count; i++)
            {
                if (y >= bands[i].From)
                    band = i;
            }

            return band;
        }

        /// <summary>Radius of the capsule at height y and its normal there (up and outwards part).</summary>
        static void Profile(float y, out float radius, out float normalY, out float normalOut)
        {
            float dy = y < BottomY ? y - BottomY : y > TopY ? y - TopY : 0f;
            radius = Mathf.Sqrt(Mathf.Max(0f, Radius * Radius - dy * dy));
            normalY = dy / Radius;
            normalOut = radius / Radius;
        }

        /// <summary>
        /// Quads between a lower and an upper ring of <paramref name="count"/> vertices each,
        /// going round from +Z towards +X; wound clockwise as seen from outside (Unity's front face).
        /// </summary>
        static void AddStrip(List<int> triangles, int lower, int upper, int count)
        {
            for (int s = 0; s < count; s++)
            {
                int next = (s + 1) % count;
                triangles.Add(lower + s);
                triangles.Add(upper + next);
                triangles.Add(upper + s);
                triangles.Add(lower + s);
                triangles.Add(lower + next);
                triangles.Add(upper + next);
            }
        }

        static Mesh Finish(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
