using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>Rechteckige Ablagezone auf dem Tisch (Tischmitte, Urne) mit Highlight und Farbblitz.</summary>
    public class DropZone : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Größe der Zone in x und z, zentriert auf dem Transform.")]
        public Vector2 size = new Vector2(0.7f, 0.8f);
        public Renderer highlightRenderer;
        public Color highlightColor = new Color(1f, 0.9f, 0.45f);
        public float fadeSpeed = 14f;
        public float flashDuration = 0.45f;

        Color normalColor = Color.white;
        bool normalColorSet;
        Color currentColor;
        Color flashColor;
        float flashTimer;
        bool highlighted;
        MaterialPropertyBlock block;
        Transform space;

        /// <summary>
        /// Die Farbe der Zone ohne Highlight und Blitz: die des Materials, bis jemand eine
        /// andere setzt (z. B. die Parteifarbe des Spiels). Highlight und Blitz laufen weiter
        /// von ihr aus, das Material-Asset bleibt unverändert.
        /// </summary>
        public Color NormalColor
        {
            get => normalColor;
            set
            {
                normalColor = value;
                normalColorSet = true;
                currentColor = value;
            }
        }

        void Awake()
        {
            // Punkte kommen im lokalen Raum des Minigames.
            var controller = GetComponentInParent<BallotMiniGameController>();
            var counting = GetComponentInParent<CountingMiniGameController>();
            space = controller != null ? controller.transform : counting != null ? counting.transform : null;

            block = new MaterialPropertyBlock();
            if (!normalColorSet && highlightRenderer != null && highlightRenderer.sharedMaterial != null
                && highlightRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                normalColor = highlightRenderer.sharedMaterial.GetColor(BaseColorId);
            }
            currentColor = normalColor;
        }

        public bool Contains(Vector3 point)
        {
            Vector3 c = space != null ? space.InverseTransformPoint(transform.position) : transform.position;
            return Mathf.Abs(point.x - c.x) <= size.x * 0.5f && Mathf.Abs(point.z - c.z) <= size.y * 0.5f;
        }

        public void SetHighlight(bool on)
        {
            highlighted = on;
        }

        public void Flash(Color color)
        {
            flashColor = color;
            flashTimer = flashDuration;
        }

        void Update()
        {
            if (highlightRenderer == null) return;

            Color target = highlighted ? highlightColor : normalColor;
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                target = Color.Lerp(target, flashColor, Mathf.Clamp01(flashTimer / flashDuration * 2f));
            }

            currentColor = Color.Lerp(currentColor, target, 1f - Mathf.Exp(-fadeSpeed * Time.deltaTime));
            highlightRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, currentColor);
            highlightRenderer.SetPropertyBlock(block);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, 0.01f, size.y));
        }
    }
}
