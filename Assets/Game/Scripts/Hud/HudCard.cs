using Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PoliticalShift.Hud
{
    /**
     * An explanation card: a dark sheet over the screen with a paper card on it, a title, a line
     * under it, numbered rows and the yellow bar that closes it by holding (HoldButton,
     * HoldToConfirm). Game time stands still while one is open.
     *
     * The layout is the one the counting night's cards have had since #3428 - this class is it,
     * pulled out so the day can have cards too (#3581, #3504) without a second copy of the same
     * sheet drifting away from the first. The three cards inside CountingHud still build their
     * own; they work and the night is verified, so they are left where they are, and whoever
     * touches them next can move them over.
     *
     * Use:
     *   m_Card = new HudCard(root, "Smuggler", 3, font, heavy, regular);   // once, when building
     *   m_Card.Open(texts, "key_prefix");                                 // when it is due
     *   m_Card.Tick(texts);                                               // every frame
     *   if (m_Card.IsOpen) { the game is held }
     *
     * The texts come from the "Hud" table by one prefix: "<prefix>_title", "<prefix>_1_head",
     * "<prefix>_1", "<prefix>_2_head" ... and "night_go" for the bar, which every card in the
     * game shares. Since #3586 no card has a sub line under its title.
     */
    public sealed class HudCard
    {
        /// <summary>The key of the closing bar - the same words on every card.</summary>
        public const string GoKey = "night_go";

        private readonly GameObject m_Root;
        private readonly Text m_Title;
        private readonly Text[] m_Heads;
        private readonly Text[] m_Lines;
        private readonly HoldButton m_Go;
        private readonly HoldToConfirm m_Confirm = new();
        private string m_Prefix;
        private object[] m_Args;

        /// <summary>The card is up; the game should be held while it is.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Raised once when the player has closed the card.</summary>
        public event System.Action Closed;

        /// <param name="rows">Numbered rows; the last one is marked "!" and drawn red, like the night's cards.</param>
        public HudCard(Transform parent, string name, int rows, Font heavy, Font regular, Color[] colors = null)
        {
            rows = Mathf.Max(1, rows);
            m_Heads = new Text[rows];
            m_Lines = new Text[rows];

            Image shade = HudUi.Image(name, parent, new Color(0.03f, 0.04f, 0.05f, 0.82f));
            HudUi.Fill(shade.rectTransform);
            shade.raycastTarget = true;
            Image card = HudUi.Image("Card", shade.rectTransform, HudColors.Paper);
            // No sub line under the title any more (#3586): the rows start 52 px higher and
            // the card is 52 px shorter than it used to be.
            float height = 118f + rows * 104f + 80f;
            RectTransform rect = HudUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, height));

            m_Title = HudUi.Text("Title", rect, heavy, 48, HudColors.Ink, TextAnchor.UpperLeft);
            HudUi.Place(m_Title.rectTransform, new Vector2(0f, 1f), new Vector2(44f, -30f), new Vector2(900f, 60f));

            for (int i = 0; i < rows; i++)
            {
                float y = -108f - i * 104f;
                Color col = colors != null && i < colors.Length ? colors[i] : i == rows - 1 ? HudColors.Red : HudColors.Ink;
                Image number = HudUi.Image("Step " + (i + 1), rect, col);
                HudUi.Place(number.rectTransform, new Vector2(0f, 1f), new Vector2(44f, y), new Vector2(60f, 60f));
                Text digit = HudUi.Text("Number", number.rectTransform, heavy, 32, HudColors.Paper, TextAnchor.MiddleCenter);
                HudUi.Fill(digit.rectTransform);
                digit.text = i == rows - 1 ? "!" : (i + 1).ToString();
                m_Heads[i] = HudUi.Text("Head " + (i + 1), rect, heavy, 26, col, TextAnchor.UpperLeft);
                HudUi.Place(m_Heads[i].rectTransform, new Vector2(0f, 1f), new Vector2(126f, y + 2f), new Vector2(800f, 32f));
                m_Lines[i] = HudUi.Text("Line " + (i + 1), rect, regular, 21, HudColors.Ink, TextAnchor.UpperLeft);
                m_Lines[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                HudUi.Place(m_Lines[i].rectTransform, new Vector2(0f, 1f), new Vector2(126f, y - 32f), new Vector2(810f, 60f));
            }

            m_Go = new HoldButton(rect, heavy, 26f);
            m_Root = shade.gameObject;
            m_Root.SetActive(false);
        }

        /// <summary>
        /// Puts the card up and fills it from the "Hud" table: <paramref name="prefix"/>_title,
        /// _1_head, _1, _2_head ... <paramref name="args"/> go into every row's line and head,
        /// so a card can name a key.
        /// </summary>
        public void Open(HudTexts texts, string prefix, params object[] args)
        {
            m_Prefix = prefix;
            m_Args = args;
            IsOpen = true;
            m_Confirm.Reset();
            Fill(texts);
            EnsureEventSystem();
        }

        /// <summary>Takes the card down without the player closing it (the election ended, a reset).</summary>
        public void Close()
        {
            IsOpen = false;
            m_Root.SetActive(false);
        }

        /// <summary>
        /// Every frame: shows the card and closes it when the player has held long enough. While
        /// <paramref name="canConfirm"/> is false (something covers it, CardSlot #3621) it only stands.
        /// </summary>
        public void Tick(HudTexts texts, bool canConfirm = true)
        {
            m_Root.SetActive(IsOpen);
            if (!IsOpen)
            {
                return;
            }

            if (!canConfirm)
            {
                m_Confirm.Reset();
            }
            else if (m_Confirm.TickFromDevices())
            {
                IsOpen = false;
                m_Root.SetActive(false);
                Closed?.Invoke();
                return;
            }

            m_Go.Show(texts != null ? texts.Get(GoKey) : string.Empty, m_Confirm.Progress);
        }

        private void Fill(HudTexts texts)
        {
            if (texts == null)
            {
                return;
            }

            m_Title.text = texts.Get(m_Prefix + "_title");
            for (int i = 0; i < m_Heads.Length; i++)
            {
                m_Heads[i].text = texts.Get($"{m_Prefix}_{i + 1}_head", m_Args);
                m_Lines[i].text = texts.Get($"{m_Prefix}_{i + 1}", m_Args);
            }

            m_Go.Show(texts.Get(GoKey), 0f);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
