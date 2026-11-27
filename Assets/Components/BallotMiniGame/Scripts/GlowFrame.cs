using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Pulsierender Leuchtrahmen, der flach auf einer Fläche liegt und zeigt, wo gerade
    /// interagiert werden kann. Wird zur Laufzeit erzeugt.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class GlowFrame : MonoBehaviour
    {
        static Shader glowShader;

        Mesh mesh;
        Material material;
        Color color;
        Vector2 size;
        float border, fillAlpha;
        float fade;
        bool visible;

        public static GlowFrame Create(string name, Transform parent, Color color, float border = 0.03f, float fillAlpha = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var frame = go.AddComponent<GlowFrame>();
            frame.color = color;
            frame.border = border;
            frame.fillAlpha = fillAlpha;

            if (glowShader == null) glowShader = Shader.Find("Sprites/Default");
            frame.material = new Material(glowShader);
            frame.mesh = new Mesh { name = "GlowFrame" };
            go.GetComponent<MeshFilter>().sharedMesh = frame.mesh;
            var meshRenderer = go.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = frame.material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = false;
            return frame;
        }

        /// <summary>Legt den Rahmen um ein Rechteck (Mitte im lokalen Raum des Minigames, Größe in x und z).</summary>
        public void SetRect(Vector3 center, Vector2 rectSize)
        {
            transform.localPosition = center;
            if ((rectSize - size).sqrMagnitude < 1e-8f) return;
            size = rectSize;
            Rebuild();
        }

        public void SetVisible(bool on)
        {
            visible = on;
        }

        void Update()
        {
            fade = Mathf.MoveTowards(fade, visible ? 1f : 0f, Time.deltaTime * 7f);
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = fade > 0.001f;
            if (!meshRenderer.enabled) return;

            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 5f);
            Color c = color;
            c.a *= fade * pulse;
            material.color = c;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }

        void Rebuild()
        {
            // Drei Ringe: außen transparent, auf der Kante voll, innen auslaufend auf die Füllung.
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            float inner = Mathf.Min(border * 0.7f, Mathf.Min(hx, hz) * 0.9f);
            var vertices = new Vector3[12];
            var colors = new Color[12];
            float[] offsets = { border, 0f, -inner };
            float[] alphas = { 0f, 1f, fillAlpha };
            for (int ring = 0; ring < 3; ring++)
            {
                float x = hx + offsets[ring], z = hz + offsets[ring];
                vertices[ring * 4 + 0] = new Vector3(-x, 0f, -z);
                vertices[ring * 4 + 1] = new Vector3(x, 0f, -z);
                vertices[ring * 4 + 2] = new Vector3(x, 0f, z);
                vertices[ring * 4 + 3] = new Vector3(-x, 0f, z);
                for (int k = 0; k < 4; k++) colors[ring * 4 + k] = new Color(1f, 1f, 1f, alphas[ring]);
            }

            var triangles = new int[2 * 4 * 6 + 6];
            int t = 0;
            for (int ring = 0; ring < 2; ring++)
            {
                for (int k = 0; k < 4; k++)
                {
                    int a0 = ring * 4 + k, a1 = ring * 4 + (k + 1) % 4;
                    int b0 = a0 + 4, b1 = a1 + 4;
                    triangles[t++] = a0; triangles[t++] = b1; triangles[t++] = a1;
                    triangles[t++] = a0; triangles[t++] = b0; triangles[t++] = b1;
                }
            }
            triangles[t++] = 8; triangles[t++] = 10; triangles[t++] = 9;
            triangles[t++] = 8; triangles[t++] = 11; triangles[t++] = 10;

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.uv = new Vector2[12];
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }
    }
}
