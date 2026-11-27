using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/**
 * The AssetLocalization class manages localized assets in a Unity project by
 * interacting with LocalizedAssetTable and AssetTableHandler to retrieve and
 * handle localized content. It uses event-driven mechanisms to load and notify
 * when localization tables are ready, ensuring assets are available for use. The
 * class supports generic asset types and integrates with Unity's lifecycle methods
 * for proper initialization and cleanup.
 */
public class AssetLocalization : MonoBehaviour
{
    [SerializeField]
    protected LocalizedAssetTable m_Table = null;

    public UnityAction LocalizationFinished;

    protected bool m_Initialized = false;

    protected AssetTableHandler m_TableHandler = null;

    public AssetTable AssetTable => m_TableHandler.AssetTable;

    #region Unity Event Functions

    private void OnDisable()
    {
        if ( m_TableHandler != null )
        {
            m_TableHandler.LocalizationTableLoaded -= OnTableLoaded;
        }
    }

    private void OnEnable()
    {
        if ( !m_Initialized )
        {
            Initialize();
        }

        if ( m_TableHandler != null )
        {
            m_TableHandler.LocalizationTableLoaded += OnTableLoaded;
        }
    }

    #endregion

    #region Public

    public TObject GetLocalizedAsset < TObject >( string key, bool warn = true ) where TObject : Object
    {
        return m_TableHandler.GetLocalizedAsset < TObject >( key, warn );
    }

    #endregion

    #region Private

    private void Initialize()
    {
        if ( m_Table == null )
        {
            Debug.LogError( $"Initialize localization on GameObject '{gameObject.name}' failed. Got no table." );

            m_Initialized = true;

            return;
        }

        m_TableHandler = new AssetTableHandler( m_Table );

        m_Initialized = true;
    }

    private void OnTableLoaded()
    {
        LocalizationFinished?.Invoke();
    }

    #endregion
}
