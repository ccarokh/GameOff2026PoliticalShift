using PoliticalShift.Voters;
using TMPro;
using UnityEngine;

namespace PoliticalShift.Duels
{
    /**
     * The big campaign billboard on the east side (#3512, #3538): pasted strip by strip over the
     * day (PosterPaster). It was painted into the sign atlas as Tired Joey against the Don in
     * blue and red; while a duel runs it shows the running duel - the blue place's candidate on
     * the left, the red place's on the right, each in his party colour (Olaf against Fritz is
     * black against red), with his name and the claim of his poster in the game's language, the
     * cream stripe slanting between them as before.
     *
     * The picture is drawn once (Recolor.UiSnapshot) and again when the language changes, and
     * goes into a copy of the billboard's lit material over the atlas region the poster mesh
     * uses - so it is pasted, lit and dark at night like the old one. Without a duel the
     * billboard stays as built.
     */
    public class DuelBillboard : LocalizedLabels
    {
        // The layout, in parts of the picture (origin bottom left) - measured on the atlas billboard.
        private const float StripeTop = 0.611f;
        private const float StripeBottom = 0.517f;
        private const float StripeWidth = 0.034f;

        [Tooltip("The billboard's poster: its material gets the duel's picture.")]
        [SerializeField]
        private MeshRenderer m_Poster;

        [Tooltip("The paster on the ladder: his pasted copy of the poster gets the picture as well.")]
        [SerializeField]
        private PosterPaster m_Paster;

        [Tooltip("The part of the sign atlas the poster mesh shows (UV, origin bottom left).")]
        [SerializeField]
        private Rect m_Region = new(0.256f, 0.131f, 0.499f, 0.187f);

        [Tooltip("The face of the lettering: the condensed one of the outdoor signs.")]
        [SerializeField]
        private TMP_FontAsset m_Font;

        [Tooltip("Size of the drawn picture in pixels - the region's aspect.")]
        [SerializeField]
        private Vector2Int m_Size = new(2048, 768);

        private Material m_Built;
        private Material m_Material;
        private Texture2D m_Texture;

        public MeshRenderer Poster => m_Poster;

        public Rect Region => m_Region;

        /// <summary>The picture of the running duel; null without a duel or before it was drawn.</summary>
        public Texture2D Picture => m_Texture;

        protected override void WriteMore()
        {
            Paint();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Release();
        }

        /// <summary>Draws the running duel onto the billboard; without a duel it stays as built.</summary>
        public void Paint()
        {
            DuelCandidate red = GameManager.CandidateOf(Party.Red);
            DuelCandidate blue = GameManager.CandidateOf(Party.Blue);
            if (red == null || blue == null || m_Poster == null)
            {
                return;
            }

            // The billboard's own material, as built: every picture goes into a fresh copy of it.
            m_Built ??= m_Poster.sharedMaterial;
            Texture2D picture = Recolor.UiSnapshot.Render(m_Size.x, m_Size.y, GameManager.PartyColorOf(Party.Red),
                canvas => Build(canvas, red, blue));
            Material material = DuelSignArt.OnRegion(m_Built, picture, m_Region);

            Release();
            m_Texture = picture;
            m_Material = material;
            m_Poster.sharedMaterial = material;
            if (m_Paster != null)
            {
                m_Paster.SetPosterMaterial(material);
            }
        }

        private void Build(RectTransform canvas, DuelCandidate red, DuelCandidate blue)
        {
            float w = m_Size.x, h = m_Size.y;
            Color redColour = GameManager.PartyColorOf(Party.Red);
            Color blueColour = GameManager.PartyColorOf(Party.Blue);

            // The slant: a line from StripeBottom (below) to StripeTop (above), the stripe on it.
            float top = StripeTop * w, bottom = StripeBottom * w;
            var centre = new Vector2((top + bottom) * 0.5f, h * 0.5f);
            float tilt = Mathf.Atan2(top - bottom, h) * Mathf.Rad2Deg;
            float half = StripeWidth * w * 0.5f;
            var normal = new Vector2(Mathf.Cos(tilt * Mathf.Deg2Rad), -Mathf.Sin(tilt * Mathf.Deg2Rad));

            // Left of the stripe: the blue place's field; the canvas's background is the red one.
            RectTransform left = DuelSignArt.Field(canvas, "Blue Field", blueColour);
            Place(left, centre - normal * half, new Vector2(1f, 0.5f), new Vector2(w * 3f, h * 3f), -tilt);
            RectTransform stripe = DuelSignArt.Field(canvas, "Stripe", new Color32(0xEF, 0xE6, 0xD2, 0xFF));
            Place(stripe, centre, new Vector2(0.5f, 0.5f), new Vector2(half * 2f, h * 3f), -tilt);

            WriteSide(canvas, blue, Party.Blue, blueColour, 0.245f * w, 0.43f * w);
            WriteSide(canvas, red, Party.Red, redColour, 0.79f * w, 0.36f * w);
        }

        private void WriteSide(RectTransform canvas, DuelCandidate candidate, Party party, Color colour, float x, float width)
        {
            float h = m_Size.y;
            string name = DuelSignArt.Upper(GameManager.CandidateNameOf(party));
            string claim = DuelSignArt.Upper(GetLocalizedTextFor(candidate.ClaimKey, false));
            DuelSignArt.Line(canvas, party + " Name", m_Font, name, DuelSignArt.Ink,
                new Vector2(x, 0.585f * h), new Vector2(width, 0.24f * h), 0.25f * h, 0.08f * h, 0f);
            DuelSignArt.Line(canvas, party + " Claim", m_Font, claim, DuelSignArt.LineColour(colour),
                new Vector2(x, 0.37f * h), new Vector2(width, 0.12f * h), 0.115f * h, 0.04f * h, 8f);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 pivot, Vector2 size, float angle)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void Release()
        {
            if (m_Material != null)
            {
                Destroy(m_Material);
                m_Material = null;
            }

            if (m_Texture != null)
            {
                Destroy(m_Texture);
                m_Texture = null;
            }
        }
    }
}
