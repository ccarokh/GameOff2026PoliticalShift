using UnityEditor;
using UnityEngine;

/**
 * Builds the mesh of the invisible roof blocks that keep the sun out of the
 * building (Rooms/Shell/Ceilings/RoofShadow): a unit cube like Unity's, but with
 * its faces cut into a grid of small quads.
 *
 * Why: the near shadow cascades of the sun are only a few metres deep. Casters in
 * front of a cascade are flattened onto its near plane ("pancaking"). With a plain
 * cube scaled to 31 x 1 x 8 m that flattens the corners of two giant triangles,
 * which bends their depth across the whole face, and the ceiling no longer shades
 * the corridor wall behind it: a slanted wedge of sunlight under the ceiling
 * (OP#3534). Small quads keep that error small. With 16 cuts the corridor block
 * has tiles of 1.94 x 0.5 m.
 *
 * Only X and Z are cut (the blocks are flat), Y stays one quad high.
 */
public static class ShadowBlockMeshBuilder
{
    public const string AssetPath = "Assets/Game/Art/Meshes/ShadowBlockTiled.asset";
    public const int Cuts = 16;

    [MenuItem("Tools/Political Shift/Rebuild Shadow Block Mesh")]
    public static void Rebuild()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetPath);
        bool isNew = mesh == null;
        if (isNew)
        {
            mesh = new Mesh();
        }

        Fill(mesh, Cuts);
        if (isNew)
        {
            AssetDatabase.CreateAsset(mesh, AssetPath);
        }
        else
        {
            EditorUtility.SetDirty(mesh);
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>Fills <paramref name="mesh"/> with a unit cube (-0.5 to 0.5) whose faces are cut <paramref name="cuts"/> times along X and Z.</summary>
    public static void Fill(Mesh mesh, int cuts)
    {
        var vertices = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var triangles = new System.Collections.Generic.List<int>();

        // origin, axis u, axis v, segments along u, segments along v; normal = u x v
        AddFace(new Vector3(-0.5f, 0.5f, -0.5f), Vector3.forward, Vector3.right, cuts, cuts);   // top (+Y)
        AddFace(new Vector3(-0.5f, -0.5f, -0.5f), Vector3.right, Vector3.forward, cuts, cuts);  // bottom (-Y)
        AddFace(new Vector3(-0.5f, -0.5f, -0.5f), Vector3.up, Vector3.right, 1, cuts);          // front (-Z)
        AddFace(new Vector3(0.5f, -0.5f, 0.5f), Vector3.up, Vector3.left, 1, cuts);             // back (+Z)
        AddFace(new Vector3(-0.5f, -0.5f, 0.5f), Vector3.up, Vector3.back, 1, cuts);            // left (-X)
        AddFace(new Vector3(0.5f, -0.5f, -0.5f), Vector3.up, Vector3.forward, 1, cuts);         // right (+X)

        mesh.Clear();
        mesh.name = "ShadowBlockTiled";
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        void AddFace(Vector3 origin, Vector3 u, Vector3 v, int segmentsU, int segmentsV)
        {
            Vector3 normal = Vector3.Cross(u, v);
            int start = vertices.Count;
            for (int j = 0; j <= segmentsV; j++)
            {
                for (int i = 0; i <= segmentsU; i++)
                {
                    float a = (float)i / segmentsU;
                    float b = (float)j / segmentsV;
                    vertices.Add(origin + u * a + v * b);
                    normals.Add(normal);
                    uvs.Add(new Vector2(a, b));
                }
            }

            int row = segmentsU + 1;
            for (int j = 0; j < segmentsV; j++)
            {
                for (int i = 0; i < segmentsU; i++)
                {
                    int p = start + j * row + i;
                    // Unity's front faces wind clockwise: normal = cross(v1 - v0, v2 - v0) = u x v.
                    triangles.Add(p);
                    triangles.Add(p + 1);
                    triangles.Add(p + row);
                    triangles.Add(p + 1);
                    triangles.Add(p + row + 1);
                    triangles.Add(p + row);
                }
            }
        }
    }
}
