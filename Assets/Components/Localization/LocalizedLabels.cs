using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/**
 * Fills TextMeshPro texts from a string table: one key per text, set in the inspector.
 * For everything painted into the world that only changes with the language - signs,
 * posters, notices, the vending machine, the boards in the office.
 *
 * It waits for its table instead of trusting that the table has answered by the time
 * it wakes up. An object wakes up with its scene while the table is still loading;
 * every lookup then comes back empty, and a text that was authored in English would
 * stay English for the rest of the run. After that it writes again only when the
 * player switches language.
 */
public class LocalizedLabels : AbstractStringLocalization
{
    /// <summary>One text and the key it says.</summary>
    [Serializable]
    public struct Label
    {
        public TMP_Text Text;

        public string Key;
    }

    /// <summary>How long it waits for its table before giving up (seconds).</summary>
    private const float Patience = 30f;

    [Tooltip("Every text and its key in the table above.")]
    [SerializeField]
    protected Label[] m_Labels = Array.Empty<Label>();

    /// <summary>The texts, for the editor setup and the tests.</summary>
    public Label[] Labels => m_Labels;

    #region Unity Event Functions

    protected virtual void Start()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        RunLocalization();
        if (StringTable == null)
        {
            StartCoroutine(WriteWhenTableArrives());
        }
    }

    protected virtual void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    #endregion

    #region Protected

    protected override void Localize()
    {
        WriteLabels();
        WriteMore();
    }

    /// <summary>What a subclass writes on top of its fixed texts. Nothing by default.</summary>
    protected virtual void WriteMore()
    {
    }

    #endregion

    #region Private

    private IEnumerator WriteWhenTableArrives()
    {
        for (float waited = 0f; waited < Patience; waited += Time.unscaledDeltaTime)
        {
            if (StringTable != null)
            {
                RunLocalization();
                yield break;
            }

            yield return null;
        }

        Debug.LogWarning($"{name}: the string table never arrived - the texts stay in the language they were built in.", this);
    }

    private void OnLocaleChanged(Locale locale)
    {
        RunLocalization();
        if (StringTable == null)
        {
            StartCoroutine(WriteWhenTableArrives());
        }
    }

    private void WriteLabels()
    {
        if (m_Labels == null)
        {
            return;
        }

        foreach (Label label in m_Labels)
        {
            if (label.Text == null || string.IsNullOrEmpty(label.Key))
            {
                continue;
            }

            string text = GetLocalizedTextFor(label.Key, false);
            if (!string.IsNullOrEmpty(text))
            {
                label.Text.text = text;
            }
        }
    }

    #endregion
}
