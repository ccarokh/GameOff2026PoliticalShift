using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hud
{
    /**
     * Paper confetti and sparks in the UI: Emit throws a handful of small pieces from a point
     * of the canvas; they fly out, fall, tumble like paper (they flip around their own axis)
     * and fade. Runs in real time, so it also plays while the game time stands still. Pooled -
     * no garbage after the first bursts. Needs no particle shader, so it works in every build.
     */
    public class UiBurst : MonoBehaviour
    {
        private sealed class Piece
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Spin;
            public float Flip;
            public float FlipSpeed;
            public float Age;
            public float Life;
            public Color Color;
        }

        private const int MaxPieces = 220;

        private readonly List<Piece> m_Active = new();
        private readonly Stack<Piece> m_Free = new();
        private RectTransform m_Rect;

        /// <summary>Gravity in canvas pixels per second².</summary>
        public float Gravity { get; set; } = -1400f;

        /// <summary>Air drag (share of the speed lost per second).</summary>
        public float Drag { get; set; } = 1.6f;

        /// <summary>A burst layer stretched over <paramref name="parent"/>.</summary>
        public static UiBurst Create(string name, Transform parent)
        {
            RectTransform rect = HudUi.Rect(name, parent);
            HudUi.Fill(rect);
            var burst = rect.gameObject.AddComponent<UiBurst>();
            burst.m_Rect = rect;
            return burst;
        }

        /// <summary>
        /// Throws <paramref name="count"/> pieces from <paramref name="position"/> (local to this
        /// layer), upwards in a cone of <paramref name="spread"/> degrees at about
        /// <paramref name="speed"/> pixels per second, in the colours of <paramref name="palette"/>.
        /// </summary>
        public void Emit(Vector2 position, int count, Color[] palette, float speed, float spread = 70f, float life = 0.9f, float size = 12f)
        {
            if (palette == null || palette.Length == 0)
            {
                return;
            }

            for (int i = 0; i < count && m_Active.Count < MaxPieces; i++)
            {
                Piece piece = m_Free.Count > 0 ? m_Free.Pop() : MakePiece();
                float angle = (90f + Random.Range(-spread, spread)) * Mathf.Deg2Rad;
                float v = speed * Random.Range(0.55f, 1.15f);
                piece.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * v;
                piece.Spin = Random.Range(-540f, 540f);
                piece.Flip = Random.Range(0f, Mathf.PI * 2f);
                piece.FlipSpeed = Random.Range(6f, 14f);
                piece.Age = 0f;
                piece.Life = life * Random.Range(0.75f, 1.25f);
                piece.Color = palette[Random.Range(0, palette.Length)];
                piece.Image.color = piece.Color;
                piece.Rect.anchoredPosition = position;
                piece.Rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                float s = size * Random.Range(0.7f, 1.3f);
                piece.Rect.sizeDelta = new Vector2(s, s * Random.Range(0.45f, 0.8f));
                piece.Rect.gameObject.SetActive(true);
                m_Active.Add(piece);
            }
        }

        private Piece MakePiece()
        {
            Image image = HudUi.Image("Piece", m_Rect != null ? m_Rect : (RectTransform)transform, Color.white);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return new Piece { Rect = image.rectTransform, Image = image };
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = m_Active.Count - 1; i >= 0; i--)
            {
                Piece piece = m_Active[i];
                piece.Age += dt;
                if (piece.Age >= piece.Life)
                {
                    piece.Rect.gameObject.SetActive(false);
                    m_Active.RemoveAt(i);
                    m_Free.Push(piece);
                    continue;
                }

                piece.Velocity += new Vector2(0f, Gravity * dt);
                piece.Velocity *= Mathf.Max(0f, 1f - Drag * dt);
                piece.Rect.anchoredPosition += piece.Velocity * dt;
                piece.Rect.localRotation *= Quaternion.Euler(0f, 0f, piece.Spin * dt);

                // Paper tumbles: it turns over and shows its edge now and then.
                piece.Flip += piece.FlipSpeed * dt;
                piece.Rect.localScale = new Vector3(Mathf.Cos(piece.Flip), 1f, 1f);

                float fade = Mathf.Clamp01((piece.Life - piece.Age) / (piece.Life * 0.35f));
                Color c = piece.Color;
                c.a *= fade;
                piece.Image.color = c;
            }
        }
    }
}
