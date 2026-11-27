using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/**
 * AbstractStringLocalization provides a base implementation for localizing strings
 * in Unity applications. It manages localization tables and leverages
 * StringTableHandler to fetch localized text based on keys. The class ensures
 * proper initialization and cleanup of localization resources through Unity's
 * event lifecycle.
 */
public abstract class AbstractStringLocalization : MonoBehaviour
{
    [SerializeField]
    protected MonoBehaviour m_Values = null;

    [SerializeField]
    protected LocalizedStringTable m_Table = null;

    public UnityAction LocalizationFinished;

    protected bool m_Initialized = false;

    protected StringTableHandler m_TableHandler = null;

    public StringTable StringTable => m_TableHandler.StringTable;

    #region Unity Event Functions

    protected void OnDisable()
    {
        if (m_TableHandler != null)
        {
            m_TableHandler.LocalizationTableLoaded -= OnTableLoaded;
        }

        m_Initialized = false;
    }

    protected void OnEnable()
    {
        if (!m_Initialized)
        {
            Initialize();
        }

        if (m_TableHandler != null)
        {
            m_TableHandler.LocalizationTableLoaded += OnTableLoaded;
        }
    }

    #endregion

    #region Public

    public string GetLocalizedTextFor(string key, bool warn = true)
    {
        // The handler is only created in this component's OnEnable - callers that
        // run before that (or while the component is disabled) get the same null
        // fallback as an unloaded table instead of a NullReferenceException.
        if (m_TableHandler == null)
        {
            return null;
        }

        return m_TableHandler.GetLocalizedTextFor(key, m_Values, warn);
    }

    public void RunLocalization()
    {
        Localize();

        LocalizationFinished?.Invoke();
    }

    public void SetLocalizationTable(LocalizedStringTable newTable)
    {
        m_Table = newTable;        
    }

    #endregion

    #region Protected

    protected abstract void Localize();

    #endregion

    #region Private

    private void Initialize()
    {
        if (m_Table == null)
        {
            Debug.LogError(
                $"Initialize localization on GameObject '{gameObject.name}' failed. Got no table."
            );

            m_Initialized = true;

            return;
        }

        m_TableHandler = new StringTableHandler(m_Table);

        m_Initialized = true;
    }

    private void OnTableLoaded()
    {
        RunLocalization();
    }

    #endregion
}
