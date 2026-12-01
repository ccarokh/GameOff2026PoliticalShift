namespace Savegames
{
    /**
     * The SavegameManager class is responsible for managing savegame operations within
     * the application. It initializes and provides access to either an encrypted or
     * plaintext savegame service based on configuration settings. It employs a
     * singleton pattern with thread-safe instantiation and handles encryption using a
     * predefined passphrase.
     *
     * In a WebGL build the savegames go to the PlayerPrefs instead (PlayerPrefsSavegameService):
     * files there would only reach the browser's storage after a file system sync, and a
     * browser never quits the app to do one (#3487).
     *
     * The editor keeps its savegames in a folder of its own (EditorFolder): it shares
     * Application.persistentDataPath with the desktop build, and a day played in the
     * editor must not overwrite - or a new campaign delete - the player's (#3510).
     *
     * Tests send every savegame to a folder of their own (RedirectTo, #3685): the editor's
     * savegames are the user's, and a test that starts a campaign must not delete them.
     */
    public class SavegameManager
    {
        // Neutral since #3655: savegames written with the key before can't be read any more and count as none.
        private string s_PassPhrase = "PoliticalShiftSavegameKey2026";

        private static SavegameManager m_Instance;

        private static readonly object m_Lock = new object();

        /// <summary>The folder under Application.persistentDataPath the editor keeps its savegames in.</summary>
        public const string EditorFolder = "Editor";

        private readonly SavegameService m_Service;

        // Flag zum Umschalten zwischen Debug und Release
        private static bool m_UseEncryption = true; // Default: verschl�sselt

        private SavegameManager(string folder = null)
        {
            if (folder != null)
            {
                // A folder of its own (tests, #3685): always files there, never the PlayerPrefs.
                m_Service = CreateEncryptedService(folder);
                Folder = folder;
            }
            else if (UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer)
            {
                // The browser's localStorage, not the PlayerPrefs alone: those hang on the page's URL,
                // and every itch.io upload has a new one (#3702). Without it, as before.
                m_Service = LocalStorage.IsAvailable
                    ? new PlayerPrefsSavegameService(new BrowserPrefsBackend(new LocalStorage(), new PlayerPrefsBackend()))
                    : new PlayerPrefsSavegameService();
            }
            else
            {
                m_Service = m_UseEncryption ? CreateEncryptedService() : CreatePlaintextService();
            }
        }

        /// <summary>The folder the savegames are redirected to (RedirectTo, #3685); null = where the game keeps them.</summary>
        public string Folder { get; }

        /// <summary>
        /// Sends every savegame to <paramref name="folder"/> until the returned scope is disposed
        /// (#3685) - for tests: the game's own savegames, and the editor's, stay untouched.
        /// </summary>
        public static System.IDisposable RedirectTo(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                throw new System.ArgumentException("A folder is needed.", nameof(folder));
            }

            lock (m_Lock)
            {
                SavegameManager previous = m_Instance;
                m_Instance = new SavegameManager(folder);
                return new Redirect(previous);
            }
        }

        private sealed class Redirect : System.IDisposable
        {
            private SavegameManager m_Previous;
            private bool m_Done;

            public Redirect(SavegameManager previous)
            {
                m_Previous = previous;
            }

            public void Dispose()
            {
                if (m_Done)
                {
                    return;
                }

                m_Done = true;
                lock (m_Lock)
                {
                    m_Instance = m_Previous;
                }

                m_Previous = null;
            }
        }

        public static SavegameManager Instance
        {
            get
            {
                if (m_Instance == null)
                {
                    lock (m_Lock)
                    {
                        if (m_Instance == null)
                        {
                            m_Instance = new SavegameManager();
                        }
                    }
                }
                return m_Instance;
            }
        }

        private SavegameService CreateEncryptedService(string folder = null)
        {
            EncryptedSavegameService encryptedService = new EncryptedSavegameService(folder);
            
            encryptedService.SetPassPhrase(s_PassPhrase);

            return encryptedService;
        }

        private SavegameService CreatePlaintextService()
        {
            return new PlaintextSavegameService();
        }

        // Muss VOR dem ersten Zugriff auf Instance aufgerufen werden!
        public static void SetEncryption(bool useEncryption)
        {
            if (m_Instance != null)
            {
                throw new System.InvalidOperationException(
                    "Encryption mode cannot be changed after SavegameManager has been initialized!");
            }
            m_UseEncryption = useEncryption;
        }

        // Zugriff auf EncryptedService f�r spezielle Einstellungen
        public void SetPassPhrase(string passPhrase)
        {
            if (m_Service is EncryptedSavegameService encryptedService)
            {
                encryptedService.SetPassPhrase(passPhrase);
            }
        }

        /// <summary>The name a savegame is stored under: in the editor inside EditorFolder, apart from the build's.</summary>
        public static string SlotFor(string filename, bool editor)
        {
            return editor ? EditorFolder + "/" + filename : filename;
        }

        public void SaveGame(string data, string filename)
        {
            m_Service.WriteSavegameData(data, SlotFor(filename, UnityEngine.Application.isEditor));
        }

        public string LoadGame(string filename)
        {
            return m_Service.ReadSavegameData(SlotFor(filename, UnityEngine.Application.isEditor));
        }

        public void DeleteGame(string filename)
        {
            m_Service.DeleteSavegameData(SlotFor(filename, UnityEngine.Application.isEditor));
        }
    }
}