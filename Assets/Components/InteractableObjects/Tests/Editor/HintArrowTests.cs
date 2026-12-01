using Interaction;
using NUnit.Framework;
using UnityEngine;

/**
 * The arrow over something to take (#3669): it points down at it and bobs above its place,
 * never into the thing under it.
 */
public class HintArrowTests
{
    [Test]
    public void Outline_PointsDown_AndIsSymmetric()
    {
        Vector2[] outline = HintArrow.Outline();
        Assert.AreEqual(Vector2.zero, outline[0], "the tip at the bottom, on the arrow's origin");
        foreach (Vector2 p in outline)
        {
            Assert.GreaterOrEqual(p.y, 0f);
            Assert.LessOrEqual(p.y, 1f);
        }

        for (int i = 1; i < outline.Length; i++)
        {
            Vector2 mirror = outline[outline.Length - i];
            Assert.AreEqual(-outline[i].x, mirror.x, 1e-5f);
            Assert.AreEqual(outline[i].y, mirror.y, 1e-5f);
        }
    }

    [Test]
    public void Bob_StaysAboveItsPlace()
    {
        for (float t = 0f; t < 3f; t += 0.05f)
        {
            float y = HintArrow.BobOffset(t, 0.025f, 1.1f);
            Assert.GreaterOrEqual(y, -1e-6f);
            Assert.LessOrEqual(y, 0.025f + 1e-6f);
        }

        Assert.AreEqual(0f, HintArrow.BobOffset(0f, 0.025f, 1.1f), 1e-6f);
        Assert.AreEqual(0.025f, HintArrow.BobOffset(0.55f, 0.025f, 1.1f), 1e-5f, "at the top half a bob in");
    }

    [Test]
    public void Contour_IsRounded_InsideTheOutline_AndSymmetric()
    {
        // #3692: the corners are rounded, so the contour stays within the sharp outline's box and
        // the rounded tip sits a little above the origin.
        var points = new System.Collections.Generic.List<Vector2>();
        var normals = new System.Collections.Generic.List<Vector2>();
        HintArrow.Contour(points, normals);

        Assert.AreEqual(points.Count, normals.Count);
        float lowest = float.MaxValue;
        foreach (Vector2 p in points)
        {
            Assert.GreaterOrEqual(p.y, 0f);
            Assert.LessOrEqual(p.y, 1f + 1e-5f);
            Assert.LessOrEqual(Mathf.Abs(p.x), 0.31f + 1e-5f);
            lowest = Mathf.Min(lowest, p.y);
        }

        Assert.Greater(lowest, 0.03f, "the tip is rounded");
        foreach (Vector2 n in normals)
        {
            Assert.AreEqual(1f, n.magnitude, 1e-4f);
        }

        // Every point has its mirror image.
        foreach (Vector2 p in points)
        {
            Assert.IsTrue(points.Exists(q => Mathf.Abs(q.x + p.x) < 1e-4f && Mathf.Abs(q.y - p.y) < 1e-4f), $"no mirror of {p}");
        }
    }

    [Test]
    public void Triangulate_CoversTheContourExactly()
    {
        // Ear clipping on the rounded contour and on the bevel's inset of it: the triangles add up to
        // the polygon's area, none of them turned over - no hole in the face, no sliver outside it.
        var points = new System.Collections.Generic.List<Vector2>();
        var normals = new System.Collections.Generic.List<Vector2>();
        HintArrow.Contour(points, normals);

        foreach (float offset in new[] { 0f, -0.04f, 0.035f })
        {
            var polygon = new Vector2[points.Count];
            for (int i = 0; i < polygon.Length; i++)
            {
                polygon[i] = points[i] + normals[i] * offset;
            }

            float expected = 0f;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
                expected += (a.x * b.y - a.y * b.x) * 0.5f;
            }

            var triangles = HintArrow.Triangulate(polygon);
            Assert.AreEqual((polygon.Length - 2) * 3, triangles.Count, $"offset {offset}: one triangle less than corners");

            float sum = 0f;
            for (int t = 0; t < triangles.Count; t += 3)
            {
                Vector2 a = polygon[triangles[t]], b = polygon[triangles[t + 1]], c = polygon[triangles[t + 2]];
                float area = ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * 0.5f;
                Assert.Greater(area, 0f, $"offset {offset}: a triangle turned over");
                sum += area;
            }

            Assert.AreEqual(expected, sum, 1e-5f, $"offset {offset}");
        }
    }

    [Test]
    public void BodyAndOutline_NeverHangBelowTheirPlace_AndTheOutlineWrapsTheBody()
    {
        Mesh body = HintArrow.BuildBody(0.3f, new Color32(0xFF, 0xD2, 0x3F, 0xFF));
        Mesh shell = HintArrow.BuildShell(0.3f);
        try
        {
            Assert.GreaterOrEqual(body.bounds.min.y, 0f, "the arrow never dips into what it points at");
            Assert.GreaterOrEqual(shell.bounds.min.y, 0f);
            Assert.AreEqual(body.vertexCount, body.colors.Length, "every vertex has its baked tone");

            Bounds outer = shell.bounds;
            Assert.IsTrue(outer.Contains(body.bounds.min) && outer.Contains(body.bounds.max), "the rim runs round the body");
            Assert.Greater(outer.size.x, body.bounds.size.x);
            Assert.Greater(outer.size.z, body.bounds.size.z);
        }
        finally
        {
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(shell);
        }
    }

    [Test]
    public void Tone_LightensUpAndDeepensDown()
    {
        Color yellow = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        Assert.AreEqual(yellow, HintArrow.Tone(yellow, 0f));
        Assert.Greater(HintArrow.Tone(yellow, 0.8f).grayscale, yellow.grayscale);
        Assert.Less(HintArrow.Tone(yellow, -0.8f).grayscale, yellow.grayscale);

        // The shadow turns warmer (more orange), not grey.
        Color.RGBToHSV(HintArrow.Tone(yellow, -1f), out float h, out float s, out _);
        Color.RGBToHSV(yellow, out float baseH, out float baseS, out _);
        Assert.Less(h, baseH);
        Assert.GreaterOrEqual(s, baseS);
    }
}
