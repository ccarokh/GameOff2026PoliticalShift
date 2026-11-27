using System.Collections.Generic;
using UnityEngine;

namespace Savegames
{
    /// <summary>The key-value storage PlayerPrefsSavegameService writes to.</summary>
    public interface IPrefsBackend
    {
        bool HasKey(string key);

        string GetString(string key);

        void SetString(string key, string value);

        void DeleteKey(string key);

        void Save();
    }

    /// <summary>Unity's PlayerPrefs.</summary>
    public class PlayerPrefsBackend : IPrefsBackend
    {
        public bool HasKey(string key) => PlayerPrefs.HasKey(key);

        public string GetString(string key) => PlayerPrefs.GetString(key);

        public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);

        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);

        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>
    /// Keys in memory only - for tests: the editor shares its PlayerPrefs file with the
    /// desktop build, and every PlayerPrefs.Save in the editor writes that whole file (#3510).
    /// </summary>
    public class MemoryPrefsBackend : IPrefsBackend
    {
        private readonly Dictionary<string, string> m_Values = new();

        public int SaveCount { get; private set; }

        public bool HasKey(string key) => m_Values.ContainsKey(key);

        public string GetString(string key) => m_Values.TryGetValue(key, out string value) ? value : string.Empty;

        public void SetString(string key, string value) => m_Values[key] = value;

        public void DeleteKey(string key) => m_Values.Remove(key);

        public void Save() => SaveCount++;
    }

    /**
     * Keeps savegames in the PlayerPrefs instead of files - for WebGL, where a file in
     * Application.persistentDataPath only reaches the browser's storage (IndexedDB) once
     * the file system is synced, which nothing does unless asked to. The PlayerPrefs of a
     * WebGL build live in IndexedDB as well and PlayerPrefs.Save writes them at once, so
     * a save survives reloading or closing the tab - a browser never quits the app.
     *
     * The data is stored as it comes (plain text, under "Savegame.<filename>").
     */
    public class PlayerPrefsSavegameService : SavegameService
    {
        private const string KeyPrefix = "Savegame.";

        private readonly IPrefsBackend m_Prefs;

        public PlayerPrefsSavegameService() : this(new PlayerPrefsBackend())
        {
        }

        public PlayerPrefsSavegameService(IPrefsBackend prefs)
        {
            m_Prefs = prefs ?? new PlayerPrefsBackend();
        }

        public static string KeyFor(string filename)
        {
            return KeyPrefix + filename;
        }

        public override void DeleteSavegameData(string filename)
        {
            string key = KeyFor(filename);
            if (!m_Prefs.HasKey(key))
            {
                return;
            }

            m_Prefs.DeleteKey(key);
            m_Prefs.Save();
        }

        /// <returns>null if there is no savegame of that name.</returns>
        public override string ReadSavegameData(string filename)
        {
            string key = KeyFor(filename);
            return m_Prefs.HasKey(key) ? m_Prefs.GetString(key) : null;
        }

        public override void WriteSavegameData(string data, string filename)
        {
            m_Prefs.SetString(KeyFor(filename), data ?? string.Empty);
            m_Prefs.Save();
        }
    }
}
