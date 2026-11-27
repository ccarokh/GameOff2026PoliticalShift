using TMPro;
using UnityEngine;

namespace PoliticalShift.Duels
{
    /**
     * A campaign stand in the street (#3512): canopy and counter in the party's colour and a
     * name board on top. Built as the Don's red stand and Tired Joey's blue one; while a duel
     * runs each shows the candidate standing on its place, in his party colour (Olaf against
     * Fritz: red against black).
     *
     * The stand takes its colours from the exterior palette (one flat cell per colour): it gets
     * a copy of the palette in which only its party cell has the duel's colour
     * (Recolor.PaletteRecolor). The name board was a tile of the sign atlas; it is drawn anew
     * with the candidate's name (Recolor.UiSnapshot) and laid over the same tile. Both go into
     * copies of the lit materials, the assets stay as they are. Without a duel nothing changes.
     */
    public class DuelStand : MonoBehaviour
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");

        [Tooltip("The place whose candidate the stand is for.")]
        [SerializeField]
        private Party m_Party = Party.Red;

        [Tooltip("The stand itself, coloured from the palette texture.")]
        [SerializeField]
        private Renderer m_Stand;

        [Tooltip("The palette colour the stand was built with for its party (its canopy).")]
        [SerializeField]
        private Color32 m_PartyCell = new(0xC0, 0x39, 0x2B, 0xFF);

        [Tooltip("The name board: a tile of the sign atlas.")]
        [SerializeField]
        private Renderer m_Sign;

        [Tooltip("The tile of the sign atlas the name board shows (UV, origin bottom left).")]
        [SerializeField]
        private Rect m_SignRegion = new(0.799f, 0.866f, 0.124f, 0.061f);

        [Tooltip("The face of the name: the condensed one of the outdoor signs.")]
        [SerializeField]
        private TMP_FontAsset m_Font;

        [Tooltip("Size of the drawn name board in pixels - the tile's aspect.")]
        [SerializeField]
        private Vector2Int m_SignSize = new(512, 252);

        private Material m_BuiltStand;
        private Material m_BuiltSign;
        private Material m_StandMaterial;
        private Texture2D m_Palette;
        private Material m_SignMaterial;
        private Texture2D m_SignTexture;

        public Party Party => m_Party;

        public Renderer Stand => m_Stand;

        public Renderer Sign => m_Sign;

        public Rect SignRegion => m_SignRegion;

        public Color32 PartyCell => m_PartyCell;

        /// <summary>The drawn name board of the running duel; null without a duel.</summary>
        public Texture2D SignTexture => m_SignTexture;

        private void Start()
        {
            Paint();
        }

        private void OnDestroy()
        {
            Release();
        }

        /// <summary>Paints the stand for the running duel's candidate; without a duel it stays as built.</summary>
        public void Paint()
        {
            if (GameManager.CandidateOf(m_Party) == null)
            {
                return;
            }

            // The materials as built: every paint starts from them, not from the last copy.
            if (m_Stand != null && m_BuiltStand == null)
            {
                m_BuiltStand = m_Stand.sharedMaterial;
            }

            if (m_Sign != null && m_BuiltSign == null)
            {
                m_BuiltSign = m_Sign.sharedMaterial;
            }

            Release();
            Color colour = GameManager.PartyColorOf(m_Party);

            if (m_Stand != null && m_BuiltStand != null)
            {
                Material built = m_BuiltStand;
                Texture palette = built.HasProperty(BaseMap) ? built.GetTexture(BaseMap) : built.mainTexture;
                if (palette != null)
                {
                    m_Palette = Recolor.PaletteRecolor.Recolored(palette, m_PartyCell, colour);
                    m_StandMaterial = new Material(built) { name = built.name + " (duel)" };
                    if (m_StandMaterial.HasProperty(BaseMap))
                    {
                        m_StandMaterial.SetTexture(BaseMap, m_Palette);
                    }

                    if (m_StandMaterial.HasProperty(MainTex))
                    {
                        m_StandMaterial.SetTexture(MainTex, m_Palette);
                    }

                    m_Stand.sharedMaterial = m_StandMaterial;
                }
            }

            if (m_Sign != null && m_BuiltSign != null)
            {
                string name = DuelSignArt.Upper(GameManager.CandidateNameOf(m_Party));
                float w = m_SignSize.x, h = m_SignSize.y;
                m_SignTexture = Recolor.UiSnapshot.Render(m_SignSize.x, m_SignSize.y, colour, canvas =>
                    DuelSignArt.Line(canvas, "Name", m_Font, name, DuelSignArt.Ink,
                        new Vector2(w * 0.5f, h * 0.5f), new Vector2(w * 0.86f, h * 0.7f), h * 0.56f, h * 0.18f, 2f));
                m_SignMaterial = DuelSignArt.OnRegion(m_BuiltSign, m_SignTexture, m_SignRegion);
                m_Sign.sharedMaterial = m_SignMaterial;
            }
        }

        private void Release()
        {
            DestroyOwned(ref m_StandMaterial);
            DestroyOwned(ref m_Palette);
            DestroyOwned(ref m_SignMaterial);
            DestroyOwned(ref m_SignTexture);
        }

        private static void DestroyOwned<T>(ref T owned) where T : Object
        {
            if (owned != null)
            {
                Destroy(owned);
                owned = null;
            }
        }
    }
}
