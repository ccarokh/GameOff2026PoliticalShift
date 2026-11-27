using TMPro;
using UnityEngine;

namespace PoliticalShift.Duels
{
    /**
     * A campaign poster in the corridor (#3512): the poster of the running duel's candidate on
     * one place (red or blue), the same picture the whiteboard in the office shows.
     *
     * The picture is the artwork without its lettering (DuelCandidate.Poster), put on the
     * poster's quad through a property block, so the material asset stays as it is. Name,
     * slogan and claim lie over it as text where the artwork leaves room for them - name in
     * the top banner, slogan under the portrait, claim in the banner at the foot - and size
     * themselves to fit, so every language fits on the poster. The lines are keys of the
     * string table "Hud"; the name is the same in every language.
     *
     * Without a duel the poster stays as the scene was built and its lettering is hidden.
     *
     * The yard signs at the entrance use it too, without a picture: name and claim of the
     * candidate on their board (the board's colour comes from PartyTint).
     */
    public class DuelPoster : LocalizedLabels
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");

        [Tooltip("The place whose candidate hangs here.")]
        [SerializeField]
        private Party m_Party = Party.Red;

        [Tooltip("The poster's quad: it gets the candidate's picture.")]
        [SerializeField]
        private Renderer m_Picture;

        [Tooltip("The lettering over the picture: shown only while a duel runs.")]
        [SerializeField]
        private GameObject m_Lettering;

        [Tooltip("The name in the top banner.")]
        [SerializeField]
        private TMP_Text m_NameText;

        [Tooltip("The small line under the portrait.")]
        [SerializeField]
        private TMP_Text m_SloganText;

        [Tooltip("The banner at the foot.")]
        [SerializeField]
        private TMP_Text m_ClaimText;

        private MaterialPropertyBlock m_Block;

        public Party Party => m_Party;

        public Renderer Picture => m_Picture;

        public TMP_Text NameText => m_NameText;

        public TMP_Text SloganText => m_SloganText;

        public TMP_Text ClaimText => m_ClaimText;

        protected override void Start()
        {
            ShowPicture();
            base.Start();
        }

        protected override void WriteMore()
        {
            ShowPicture();
            DuelCandidate candidate = GameManager.CandidateOf(m_Party);
            if (candidate == null)
            {
                return;
            }

            SetText(m_NameText, GameManager.CandidateNameOf(m_Party));
            SetText(m_SloganText, GetLocalizedTextFor(candidate.SloganKey, false));
            SetText(m_ClaimText, GetLocalizedTextFor(candidate.ClaimKey, false));
        }

        /// <summary>The candidate's picture on the quad and the lettering shown - or the scene's poster without a duel.</summary>
        private void ShowPicture()
        {
            DuelCandidate candidate = GameManager.CandidateOf(m_Party);
            if (m_Lettering != null)
            {
                m_Lettering.SetActive(candidate != null);
            }

            if (candidate == null || candidate.Poster == null || m_Picture == null)
            {
                return;
            }

            m_Block ??= new MaterialPropertyBlock();
            m_Picture.GetPropertyBlock(m_Block);
            m_Block.SetTexture(BaseMap, candidate.Poster);
            m_Block.SetTexture(MainTex, candidate.Poster);
            m_Picture.SetPropertyBlock(m_Block);
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null && !string.IsNullOrEmpty(value))
            {
                text.text = value.ToUpper(Hud.HudTexts.Culture);
            }
        }
    }
}
