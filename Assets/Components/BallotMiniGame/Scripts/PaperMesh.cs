using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Mesh zum Papiergitter. Submesh 0 = bedruckte Vorderseite, Submesh 1 = Rückseite.
    /// Die Vertices liegen in Weltkoordinaten, das GameObject bleibt am Ursprung.
    /// </summary>
    public class PaperMesh
    {
        public readonly Mesh Mesh;

        readonly int count;
        readonly Vector3[] vertices;
        readonly Vector3[] normals;
        readonly int[] frontTriangles;

        public PaperMesh(PaperSimulation sim)
        {
            count = sim.Count;
            int cols = sim.Cols, rows = sim.Rows;
            vertices = new Vector3[count * 2];
            normals = new Vector3[count * 2];
            var uv = new Vector2[count * 2];

            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < cols; i++)
                {
                    int idx = i + j * cols;
                    uv[idx] = uv[idx + count] = new Vector2(i / (float)(cols - 1), j / (float)(rows - 1));
                }
            }

            int quads = (cols - 1) * (rows - 1);
            var front = new int[quads * 6];
            var back = new int[quads * 6];
            int t = 0;
            for (int j = 0; j < rows - 1; j++)
            {
                for (int i = 0; i < cols - 1; i++)
                {
                    int a = i + j * cols, b = a + 1, c = a + cols, d = c + 1;
                    front[t] = a; front[t + 1] = c; front[t + 2] = b;
                    front[t + 3] = b; front[t + 4] = c; front[t + 5] = d;
                    back[t] = a + count; back[t + 1] = b + count; back[t + 2] = c + count;
                    back[t + 3] = b + count; back[t + 4] = d + count; back[t + 5] = c + count;
                    t += 6;
                }
            }

            Mesh = new Mesh { name = "Paper" };
            Mesh.MarkDynamic();
            Mesh.vertices = vertices;
            Mesh.normals = normals;
            Mesh.uv = uv;
            Mesh.subMeshCount = 2;
            frontTriangles = front;
            Mesh.SetTriangles(front, 0);
            Mesh.SetTriangles(back, 1);
            Apply(sim);
        }

        /// <summary>
        /// Blendet die bedruckte Seite aus. Nach dem Falten liegen beide bedruckten Flächen
        /// verdeckt aufeinander und würden sonst mit der Decklage flimmern (Z-Fighting).
        /// </summary>
        public void SetFrontVisible(bool visible)
        {
            Mesh.SetTriangles(visible ? frontTriangles : System.Array.Empty<int>(), 0);
        }

        public void Apply(PaperSimulation sim)
        {
            for (int i = 0; i < count; i++)
            {
                vertices[i] = vertices[i + count] = sim.Positions[i];
                normals[i] = sim.Normals[i];
                normals[i + count] = -sim.Normals[i];
            }
            Mesh.vertices = vertices;
            Mesh.normals = normals;
            Mesh.RecalculateBounds();
        }
    }
}
