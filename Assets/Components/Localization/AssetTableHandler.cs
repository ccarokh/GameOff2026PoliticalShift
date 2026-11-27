using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

/**
 * The AssetTableHandler class is responsible for loading and managing localized
 * asset tables in a Unity project. It interacts with Unity's localization system
 * to retrieve and update localized assets based on table references and keys. The
 * class employs asynchronous operations and event-driven updates to ensure assets
 * are loaded efficiently and dynamically.
 */
public class AssetTableHandler
{
    public UnityAction LocalizationTableLoaded;

    protected LocalizedAssetTable m_Table = null;

    public AssetTable AssetTable { get; private set; } = null;

    #region Public

    public AssetTableHandler( LocalizedAssetTable assetTable )
    {
        if (assetTable == null)
        {
            Debug.LogError("Got no asset table to load!");

            return;
        }

        m_Table = assetTable;

        m_Table.TableChanged += OnTableChanged;

        if (m_Table.GetTableAsync().IsDone)
        {
            AssetTable = m_Table.GetTableAsync().Result;
        }
    }

    public TObject GetLocalizedAsset<TObject>(string key, bool warn = true) where TObject : Object
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        return LocalizationSettings.AssetDatabase.GetLocalizedAsset<TObject>(m_Table.TableReference, key);
    }

    #endregion

    #region Private

    private void OnTableChanged( AssetTable table )
    {
        AsyncOperationHandle < AssetTable > asyncTableOperation = m_Table.GetTableAsync();

        asyncTableOperation.Completed -= OnTableLoaded;

        asyncTableOperation.Completed += OnTableLoaded;
    }

    private void OnTableLoaded( AsyncOperationHandle < AssetTable > operationHandle )
    {
        AssetTable = operationHandle.Result;

        LocalizationTableLoaded?.Invoke();
    }

    #endregion
}
