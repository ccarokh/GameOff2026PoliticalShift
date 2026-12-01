using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Savegames
{
    /// <summary>A key-value storage that can refuse (#3702): blocked or full.</summary>
    public interface IBrowserStorage
    {
        /// <summary>Whether <paramref name="key"/> is stored; its text in <paramref name="value"/>.</summary>
        bool TryGet(string key, out string value);

        /// <summary>Stores <paramref name="value"/> under <paramref name="key"/>; false if the storage refused.</summary>
        bool TrySet(string key, string value);

        void Delete(string key);
    }

    /**
     * The browser's localStorage, every key under "PoliticalShift." (#3702). Unity's PlayerPrefs
     * of a WebGL build live under a folder named after the page's URL (md5 of the URL up to its
     * last "/"), and itch.io serves every upload under a new URL - so each upload started with
     * an empty campaign. localStorage belongs to the origin (html-classic.itch.zone for every
     * upload), so the game's data stays; the prefix keeps it apart from other games there.
     * Only in a WebGL build - in the editor and on the desktop IsAvailable is false.
     */
    public sealed class LocalStorage : IBrowserStorage
    {
        public const string Prefix = "PoliticalShift.";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int BrowserStorage_IsAvailable();

        [DllImport("__Internal")]
        private static extern string BrowserStorage_Get(string key);

        [DllImport("__Internal")]
        private static extern int BrowserStorage_Set(string key, string value);

        [DllImport("__Internal")]
        private static extern void BrowserStorage_Delete(string key);

        private static bool Probe() => BrowserStorage_IsAvailable() != 0;
#else
        private static bool Probe() => false;

        private static string BrowserStorage_Get(string key) => null;

        private static int BrowserStorage_Set(string key, string value) => 0;

        private static void BrowserStorage_Delete(string key) { }
#endif

        private static bool? s_Available;

        /// <summary>Whether the browser lets the game use its localStorage (asked once).</summary>
        public static bool IsAvailable => s_Available ??= Probe();

        public bool TryGet(string key, out string value)
        {
            value = BrowserStorage_Get(Prefix + key);
            return value != null;
        }

        public bool TrySet(string key, string value)
        {
            return BrowserStorage_Set(Prefix + key, value ?? string.Empty) != 0;
        }

        public void Delete(string key)
        {
            BrowserStorage_Delete(Prefix + key);
        }
    }

    /**
     * Savegames in the browser's storage (#3702), the PlayerPrefs only where it fails: a key
     * the storage does not have is read from the PlayerPrefs (what this page wrote before),
     * and a write the storage refuses goes to the PlayerPrefs - the game then behaves as
     * before, it never loses a write it was able to make.
     */
    public class BrowserPrefsBackend : IPrefsBackend
    {
        private readonly IBrowserStorage m_Storage;
        private readonly IPrefsBackend m_Fallback;
        private bool m_FallbackChanged;

        public BrowserPrefsBackend(IBrowserStorage storage, IPrefsBackend fallback)
        {
            m_Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            m_Fallback = fallback ?? new PlayerPrefsBackend();
        }

        public bool HasKey(string key) => m_Storage.TryGet(key, out _) || m_Fallback.HasKey(key);

        public string GetString(string key)
        {
            return m_Storage.TryGet(key, out string value) ? value : m_Fallback.GetString(key);
        }

        public void SetString(string key, string value)
        {
            if (m_Storage.TrySet(key, value))
            {
                // An older copy in the PlayerPrefs must not come back if the storage loses the key.
                if (m_Fallback.HasKey(key))
                {
                    m_Fallback.DeleteKey(key);
                    m_FallbackChanged = true;
                }

                return;
            }

            m_Fallback.SetString(key, value);
            m_FallbackChanged = true;
        }

        public void DeleteKey(string key)
        {
            m_Storage.Delete(key);
            if (m_Fallback.HasKey(key))
            {
                m_Fallback.DeleteKey(key);
                m_FallbackChanged = true;
            }
        }

        public void Save()
        {
            // localStorage writes at once; only what went to the PlayerPrefs still needs saving.
            if (m_FallbackChanged)
            {
                m_FallbackChanged = false;
                m_Fallback.Save();
            }
        }
    }
}
