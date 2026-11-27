using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

/**
 * The StringTableHandler class manages localized string tables by loading and
 * handling changes to a LocalizedStringTable instance. It interacts with Unity's
 * localization system to retrieve and provide localized text entries, supporting
 * asynchronous loading and event-driven updates. Notably, it includes warnings for
 * missing keys and ensures the table is loaded before accessing entries.
 */
public class StringTableHandler
{
    public UnityAction LocalizationTableLoaded;

    protected LocalizedStringTable m_Table = null;

    public StringTable StringTable { get; private set; } = null;

    #region Public

    public StringTableHandler(LocalizedStringTable stringTable)
    {
        if (stringTable == null)
        {
            Debug.LogError("Got no string table to load!");

            return;
        }

        m_Table = stringTable;

        m_Table.TableChanged += OnTableChanged;

        if (m_Table.GetTableAsync().IsDone)
        {
            StringTable = m_Table.GetTableAsync().Result;
        }
    }

    public string GetLocalizedTextFor(string key, MonoBehaviour values, bool warn = true)
    {
        if (string.IsNullOrEmpty(key) || StringTable == null)
        {
            //Debug.Log("StringTable or key ist null/empty: ");

            return null;
        }

        StringTableEntry entry = StringTable[key];

        if (entry == null)
        {
            if (warn)
            {
                Debug.LogWarning(
                    $"No {StringTable.LocaleIdentifier.Code} translation found for key '{key}' in Table '{m_Table.TableReference.TableCollectionName}'!"
                );

                return "KeyNotFound ( " + key + ")";
            }

            return null;
        }

        if (entry.IsSmart)
        {
            return entry.GetLocalizedString(values);
        }

        return entry.LocalizedValue;
    }

    /// <summary>
    /// Stops listening for table and language changes. Call it when the owner goes
    /// away - the subscription otherwise keeps the handler alive and loading.
    /// </summary>
    public void Dispose()
    {
        if (m_Table != null)
        {
            m_Table.TableChanged -= OnTableChanged;
        }
    }

    #endregion

    #region Private

    private void OnTableChanged(StringTable table)
    {
        AsyncOperationHandle<StringTable> asyncTableOperation = m_Table.GetTableAsync();

        asyncTableOperation.Completed -= OnTableLoaded;

        asyncTableOperation.Completed += OnTableLoaded;
    }

    private void OnTableLoaded(AsyncOperationHandle<StringTable> operationHandle)
    {
        StringTable = operationHandle.Result;

        LocalizationTableLoaded?.Invoke();
    }

    #endregion
}
