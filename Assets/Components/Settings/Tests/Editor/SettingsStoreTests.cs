using System.IO;
using NUnit.Framework;
using Settings;

/**
 * The settings file (#3510): the editor and the desktop build shared the PlayerPrefs, and
 * the editor wrote that file over and over with what it had read at its start - the
 * window mode set in the build was gone at the next start. Now the build keeps its
 * settings in a file of its own, the editor in another; a new file takes over the
 * PlayerPrefs values once. Everything here runs in a temp folder, never in the real one.
 */
public class SettingsStoreTests
{
    private string m_Folder;

    [SetUp]
    public void SetUp()
    {
        m_Folder = Path.Combine(Path.GetTempPath(), "SettingsStoreTests-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_Folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_Folder))
        {
            Directory.Delete(m_Folder, true);
        }
    }

    private string FilePath => Path.Combine(m_Folder, SettingsStore.BuildFileName);

    [Test]
    public void TheEditor_HasAFileOfItsOwn()
    {
        Assert.AreEqual("settings.json", SettingsStore.FileNameFor(false));
        Assert.AreEqual("settings-editor.json", SettingsStore.FileNameFor(true));
    }

    [Test]
    public void WindowModeAndResolution_SurviveARestart()
    {
        var first = new FileSettingsStore(FilePath);
        first.SetInt("DisplayFullscreen", 0);
        first.SetInt("ResolutionWidth", 1920);
        first.SetInt("ResolutionHeight", 1080);
        first.SetFloat("Volume_Master", 0.35f);
        first.SetString("LanguageKey", "de");
        first.Save();

        var next = new FileSettingsStore(FilePath);

        Assert.IsTrue(next.Existed);
        Assert.AreEqual(0, next.GetInt("DisplayFullscreen", 1));
        Assert.AreEqual(1920, next.GetInt("ResolutionWidth", 0));
        Assert.AreEqual(1080, next.GetInt("ResolutionHeight", 0));
        Assert.AreEqual(0.35f, next.GetFloat("Volume_Master", 1f), 1e-6f);
        Assert.AreEqual("de", next.GetString("LanguageKey", "en"));
    }

    [Test]
    public void WithoutAFile_EverythingFallsBack()
    {
        var store = new FileSettingsStore(FilePath);

        Assert.IsFalse(store.Existed);
        Assert.IsFalse(store.HasKey("DisplayFullscreen"));
        Assert.AreEqual(1, store.GetInt("DisplayFullscreen", 1));
        Assert.AreEqual("en", store.GetString("LanguageKey", "en"));
    }

    [Test]
    public void ABrokenFile_CountsAsNone()
    {
        File.WriteAllText(FilePath, "{ not json");

        var store = new FileSettingsStore(FilePath);

        Assert.IsFalse(store.Existed);
        Assert.AreEqual(7, store.GetInt("ResolutionWidth", 7));
    }

    [Test]
    public void Saving_LeavesNoTempFile_AndReplacesTheOldOne()
    {
        var store = new FileSettingsStore(FilePath);
        store.SetInt("DisplayFullscreen", 1);
        store.Save();
        store.SetInt("DisplayFullscreen", 0);
        store.Save();

        Assert.IsFalse(File.Exists(FilePath + ".tmp"));
        Assert.AreEqual(0, new FileSettingsStore(FilePath).GetInt("DisplayFullscreen", 1));
    }

    [Test]
    public void ANewFile_TakesOverTheOldValues_OnlyTheOnesThatExist()
    {
        var old = new FileSettingsStore(Path.Combine(m_Folder, "old.json"));
        old.SetFloat("Volume_Music", 0.2f);
        old.SetInt("DisplayFullscreen", 0);
        old.SetString("LanguageKey", "de");

        var store = new FileSettingsStore(FilePath);
        store.ImportFrom(old, new[] { "Volume_Music", "Volume_UI" }, new[] { "DisplayFullscreen", "ResolutionWidth" }, new[] { "LanguageKey" });

        Assert.AreEqual(0.2f, store.GetFloat("Volume_Music", 1f), 1e-6f);
        Assert.AreEqual(0, store.GetInt("DisplayFullscreen", 1));
        Assert.AreEqual("de", store.GetString("LanguageKey", "en"));
        Assert.IsFalse(store.HasKey("Volume_UI"), "not there before: stays unset");
        Assert.IsFalse(store.HasKey("ResolutionWidth"));
    }

    [Test]
    public void NumbersDoNotDependOnTheSystemLanguage()
    {
        System.Globalization.CultureInfo before = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            // German writes 0,35 - the file must read the same everywhere.
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var store = new FileSettingsStore(FilePath);
            store.SetFloat("Volume_SFXPlayer", 0.35f);
            store.Save();

            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Assert.AreEqual(0.35f, new FileSettingsStore(FilePath).GetFloat("Volume_SFXPlayer", 1f), 1e-6f);
            StringAssert.Contains("0.35", File.ReadAllText(FilePath));
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }
    }
}
