using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Settings
{
    /**
     * Where the SettingsManager keeps the player's settings (#3510).
     *
     * Not in the PlayerPrefs on the desktop: the editor and the player share the same
     * PlayerPrefs file, and the editor writes that whole file out of what it read when it
     * started - in play mode, in tests, and for packages of its own (Addressables, the
     * performance tests). Every one of those saves threw away what the player had changed
     * in the build since, e.g. the window mode. So:
     *  - desktop build: settings.json in Application.persistentDataPath, written by this
     *    game only and atomically (a temp file moved over the old one);
     *  - editor: settings-editor.json next to it, so play mode never touches the build's;
     *  - WebGL: the PlayerPrefs - they live in the browser's storage, there is no editor
     *    writing along, and PlayerPrefs.Save stores them at once.
     *
     * A settings file that does not exist yet takes over the values the PlayerPrefs hold
     * (ImportFrom), once, so an update keeps what was set before.
     */
    public abstract class SettingsStore
    {
        public const string BuildFileName = "settings.json";
        public const string EditorFileName = "settings-editor.json";

        public abstract bool HasKey(string key);

        public abstract int GetInt(string key, int fallback);

        public abstract float GetFloat(string key, float fallback);

        public abstract string GetString(string key, string fallback);

        public abstract void SetInt(string key, int value);

        public abstract void SetFloat(string key, float value);

        public abstract void SetString(string key, string value);

        /// <summary>Forgets <paramref name="key"/>, so its default applies again (saved with Save).</summary>
        public abstract void DeleteKey(string key);

        /// <summary>Writes the settings to their storage now.</summary>
        public abstract void Save();

        /// <summary>
        /// A folder of its own for the settings file instead of Application.persistentDataPath
        /// (#3685) - for tests: the editor's settings are the user's. Null = the usual place.
        /// </summary>
        public static string FolderOverride { get; set; }

        /// <summary>The settings file of the editor or of a build - never the same one.</summary>
        public static string FileNameFor(bool editor)
        {
            return editor ? EditorFileName : BuildFileName;
        }

        /// <summary>
        /// The store for this platform (see the class comment). A new settings file takes
        /// over the given keys from the PlayerPrefs.
        /// </summary>
        public static SettingsStore Create(IEnumerable<string> floatKeys, IEnumerable<string> intKeys, IEnumerable<string> stringKeys)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer && FolderOverride == null)
            {
                // The browser's localStorage, which does not hang on the page's URL like the
                // PlayerPrefs do (#3702); without it, as before.
                return Savegames.LocalStorage.IsAvailable
                    ? new BrowserSettingsStore(new Savegames.LocalStorage(), new PlayerPrefsSettingsStore())
                    : new PlayerPrefsSettingsStore();
            }

            var store = new FileSettingsStore(Path.Combine(FolderOverride ?? Application.persistentDataPath, FileNameFor(Application.isEditor)));
            if (!store.Existed)
            {
                store.ImportFrom(new PlayerPrefsSettingsStore(), floatKeys, intKeys, stringKeys);
            }

            return store;
        }

        /// <summary>Copies the keys <paramref name="source"/> has into this store (not saved yet).</summary>
        public void ImportFrom(SettingsStore source, IEnumerable<string> floatKeys, IEnumerable<string> intKeys, IEnumerable<string> stringKeys)
        {
            if (source == null)
            {
                return;
            }

            foreach (string key in floatKeys ?? Array.Empty<string>())
            {
                if (source.HasKey(key))
                {
                    SetFloat(key, source.GetFloat(key, 0f));
                }
            }

            foreach (string key in intKeys ?? Array.Empty<string>())
            {
                if (source.HasKey(key))
                {
                    SetInt(key, source.GetInt(key, 0));
                }
            }

            foreach (string key in stringKeys ?? Array.Empty<string>())
            {
                if (source.HasKey(key))
                {
                    SetString(key, source.GetString(key, string.Empty));
                }
            }
        }
    }

    /// <summary>The settings in Unity's PlayerPrefs (WebGL).</summary>
    public class PlayerPrefsSettingsStore : SettingsStore
    {
        public override bool HasKey(string key) => PlayerPrefs.HasKey(key);

        public override int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);

        public override float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);

        public override string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);

        public override void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);

        public override void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);

        public override void SetString(string key, string value) => PlayerPrefs.SetString(key, value);

        public override void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);

        public override void Save() => PlayerPrefs.Save();
    }

    /// <summary>
    /// The settings in the browser's storage under "Settings.&lt;key&gt;" as invariant text (#3702).
    /// A key it does not have is read from <paramref name="fallback"/> (the PlayerPrefs this page
    /// wrote before), and a write it refuses goes there - then it behaves as before.
    /// </summary>
    public class BrowserSettingsStore : SettingsStore
    {
        private const string KeyPrefix = "Settings.";
        private readonly Savegames.IBrowserStorage m_Storage;
        private readonly SettingsStore m_Fallback;
        private bool m_FallbackChanged;

        public BrowserSettingsStore(Savegames.IBrowserStorage storage, SettingsStore fallback)
        {
            m_Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            m_Fallback = fallback ?? new PlayerPrefsSettingsStore();
        }

        public override bool HasKey(string key) => m_Storage.TryGet(KeyPrefix + key, out _) || m_Fallback.HasKey(key);

        public override int GetInt(string key, int fallback)
        {
            if (m_Storage.TryGet(KeyPrefix + key, out string text))
            {
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
            }

            return m_Fallback.GetInt(key, fallback);
        }

        public override float GetFloat(string key, float fallback)
        {
            if (m_Storage.TryGet(KeyPrefix + key, out string text))
            {
                return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;
            }

            return m_Fallback.GetFloat(key, fallback);
        }

        public override string GetString(string key, string fallback)
        {
            return m_Storage.TryGet(KeyPrefix + key, out string text) ? text : m_Fallback.GetString(key, fallback);
        }

        public override void SetInt(string key, int value)
        {
            if (!Store(key, value.ToString(CultureInfo.InvariantCulture)))
            {
                m_Fallback.SetInt(key, value);
            }
        }

        public override void SetFloat(string key, float value)
        {
            if (!Store(key, value.ToString("R", CultureInfo.InvariantCulture)))
            {
                m_Fallback.SetFloat(key, value);
            }
        }

        public override void SetString(string key, string value)
        {
            if (!Store(key, value ?? string.Empty))
            {
                m_Fallback.SetString(key, value);
            }
        }

        public override void DeleteKey(string key)
        {
            m_Storage.Delete(KeyPrefix + key);
            if (m_Fallback.HasKey(key))
            {
                m_Fallback.DeleteKey(key);
                m_FallbackChanged = true;
            }
        }

        public override void Save()
        {
            if (m_FallbackChanged)
            {
                m_FallbackChanged = false;
                m_Fallback.Save();
            }
        }

        /// <summary>True if the browser took it; false = the caller writes it to the fallback.</summary>
        private bool Store(string key, string text)
        {
            if (m_Storage.TrySet(KeyPrefix + key, text))
            {
                return true;
            }

            m_FallbackChanged = true;
            return false;
        }
    }

    /// <summary>
    /// The settings in a JSON file of their own. Read once when created; Save writes them to
    /// a temp file first and moves that over the old one, so a crash mid-write leaves the
    /// old settings, never half a file. A file that can't be read counts as none.
    /// </summary>
    public class FileSettingsStore : SettingsStore
    {
        [Serializable]
        private class Entry
        {
            public string Key = string.Empty;
            public string Value = string.Empty;
        }

        [Serializable]
        private class FileData
        {
            public List<Entry> Entries = new();
        }

        private readonly string m_Path;
        private readonly Dictionary<string, string> m_Values = new();

        public FileSettingsStore(string path)
        {
            m_Path = path;
            Existed = Load();
        }

        /// <summary>The file existed and could be read when the store was created.</summary>
        public bool Existed { get; }

        public string Path => m_Path;

        public override bool HasKey(string key) => key != null && m_Values.ContainsKey(key);

        public override int GetInt(string key, int fallback)
        {
            return TryGet(key, out string text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : fallback;
        }

        public override float GetFloat(string key, float fallback)
        {
            return TryGet(key, out string text) && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                ? value
                : fallback;
        }

        public override string GetString(string key, string fallback)
        {
            return TryGet(key, out string text) ? text : fallback;
        }

        public override void SetInt(string key, int value) => Set(key, value.ToString(CultureInfo.InvariantCulture));

        public override void SetFloat(string key, float value) => Set(key, value.ToString("R", CultureInfo.InvariantCulture));

        public override void SetString(string key, string value) => Set(key, value ?? string.Empty);

        public override void DeleteKey(string key)
        {
            if (key != null)
            {
                m_Values.Remove(key);
            }
        }

        public override void Save()
        {
            var data = new FileData();
            foreach (KeyValuePair<string, string> pair in m_Values)
            {
                data.Entries.Add(new Entry { Key = pair.Key, Value = pair.Value });
            }

            string temp = m_Path + ".tmp";
            try
            {
                string directory = System.IO.Path.GetDirectoryName(m_Path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(m_Path))
                {
                    File.Replace(temp, m_Path, null);
                }
                else
                {
                    File.Move(temp, m_Path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{nameof(FileSettingsStore)}: the settings could not be saved to {m_Path}: {exception.Message}");
            }
        }

        private bool TryGet(string key, out string text)
        {
            text = null;
            return key != null && m_Values.TryGetValue(key, out text);
        }

        private void Set(string key, string value)
        {
            if (key != null)
            {
                m_Values[key] = value;
            }
        }

        private bool Load()
        {
            try
            {
                if (string.IsNullOrEmpty(m_Path) || !File.Exists(m_Path))
                {
                    return false;
                }

                FileData data = JsonUtility.FromJson<FileData>(File.ReadAllText(m_Path));
                if (data == null || data.Entries == null)
                {
                    return false;
                }

                foreach (Entry entry in data.Entries)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.Key))
                    {
                        m_Values[entry.Key] = entry.Value ?? string.Empty;
                    }
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{nameof(FileSettingsStore)}: {m_Path} could not be read, starting with defaults: {exception.Message}");
                m_Values.Clear();
                return false;
            }
        }
    }
}
