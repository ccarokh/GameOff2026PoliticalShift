using UnityEngine;
using UnityEngine.UI;

namespace Interaction
{
    /**
     * The interaction overlay: the hint shown while the player looks at an
     * interactable, e.g. "[E] Benutzen", and the crosshair in the middle of the
     * screen. Lives on the root of the InteractionPrompt prefab (a screen-space
     * overlay canvas); the PlayerInteractor spawns one instance per player and
     * drives it. The root stays active - hint and crosshair are switched on and off
     * on their own. Style them in the prefab - this component only sets the text and
     * visibility.
     */
    public class InteractionPrompt : MonoBehaviour
    {
        [SerializeField]
        private Text m_Label;

        /// <summary>What Show / Hide switch - the label or a container around it. Empty = the label itself.</summary>
        [SerializeField]
        private GameObject m_LabelRoot;

        [SerializeField]
        private GameObject m_Crosshair;

        /// <summary>How the key and the action are put together.</summary>
        [SerializeField]
        private string m_Format = "[{0}] {1}";

        /// <summary>Whether the hint is showing.</summary>
        public bool IsShown => m_LabelRoot != null && m_LabelRoot.activeSelf;

        #region Unity Event Functions

        private void Awake()
        {
            if (m_Label == null)
            {
                m_Label = GetComponentInChildren<Text>(true);
            }

            if (m_LabelRoot == null && m_Label != null)
            {
                m_LabelRoot = m_Label.gameObject;
            }

            Hide();
            SetCrosshairVisible(false);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// The hint as one line, e.g. "[E] Use" - the very text <see cref="Show"/> writes into
        /// the label. Objects that show the hint somewhere else of their own
        /// (Interactable.ShowsOwnPrompt) take it from here, so the wording stays in one place.
        /// </summary>
        public string Compose(string key, string action)
        {
            action ??= string.Empty;
            return string.IsNullOrEmpty(key) ? action : string.Format(m_Format, key, action);
        }

        public void Show(string key, string action)
        {
            if (m_Label != null)
            {
                m_Label.text = Compose(key, action);
            }

            if (m_LabelRoot != null)
            {
                m_LabelRoot.SetActive(true);
            }
        }

        public void Hide()
        {
            if (m_LabelRoot != null)
            {
                m_LabelRoot.SetActive(false);
            }
        }

        public void SetCrosshairVisible(bool visible)
        {
            if (m_Crosshair != null && m_Crosshair.activeSelf != visible)
            {
                m_Crosshair.SetActive(visible);
            }
        }

        #endregion
    }
}
