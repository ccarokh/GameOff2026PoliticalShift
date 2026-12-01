using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Savegames;
using Settings;

/**
 * The game's data in the browser's storage (#3702): it must not hang on the page's URL like
 * Unity's PlayerPrefs do, and wherever the storage fails the game behaves as before.
 */
public class BrowserStorageTests
{
    private sealed class FakeStorage : IBrowserStorage
    {
        public readonly Dictionary<string, string> Values = new();
        public bool Refuses;

        public bool TryGet(string key, out string value) => Values.TryGetValue(key, out value);

        public bool TrySet(string key, string value)
        {
            if (Refuses)
            {
                return false;
            }

            Values[key] = value;
            return true;
        }

        public void Delete(string key) => Values.Remove(key);
    }

    [Test]
    public void ACampaignSaved_IsThereForAnotherPageOfTheSameSite()
    {
        var site = new FakeStorage();
        var oldUpload = new PlayerPrefsSavegameService(new BrowserPrefsBackend(site, new MemoryPrefsBackend()));
        oldUpload.WriteSavegameData("{\"Version\":1}", "campaign");

        // A new upload: other URL, so empty PlayerPrefs - the same browser storage.
        var newUpload = new PlayerPrefsSavegameService(new BrowserPrefsBackend(site, new MemoryPrefsBackend()));
        Assert.AreEqual("{\"Version\":1}", newUpload.ReadSavegameData("campaign"));
    }

    [Test]
    public void Writes_GoToTheStorage_NotToThePlayerPrefs()
    {
        var site = new FakeStorage();
        var prefs = new MemoryPrefsBackend();
        var backend = new BrowserPrefsBackend(site, prefs);
        backend.SetString("Savegame.campaign", "x");
        backend.Save();
        Assert.AreEqual("x", site.Values["Savegame.campaign"]);
        Assert.IsFalse(prefs.HasKey("Savegame.campaign"));
        Assert.AreEqual(0, prefs.SaveCount);
    }

    [Test]
    public void AKeyTheStorageLacks_IsReadFromThePlayerPrefs()
    {
        var prefs = new MemoryPrefsBackend();
        prefs.SetString("Savegame.records", "old");
        var backend = new BrowserPrefsBackend(new FakeStorage(), prefs);
        Assert.IsTrue(backend.HasKey("Savegame.records"));
        Assert.AreEqual("old", backend.GetString("Savegame.records"));
    }

    [Test]
    public void AWriteTheStorageRefuses_GoesToThePlayerPrefs_AsBefore()
    {
        var site = new FakeStorage { Refuses = true };
        var prefs = new MemoryPrefsBackend();
        var backend = new BrowserPrefsBackend(site, prefs);
        backend.SetString("Savegame.campaign", "x");
        backend.Save();
        Assert.AreEqual("x", prefs.GetString("Savegame.campaign"));
        Assert.AreEqual(1, prefs.SaveCount);
        Assert.AreEqual("x", backend.GetString("Savegame.campaign"));
    }

    [Test]
    public void AWriteToTheStorage_DropsAnOlderCopyInThePlayerPrefs()
    {
        var site = new FakeStorage();
        var prefs = new MemoryPrefsBackend();
        prefs.SetString("Savegame.campaign", "old");
        var backend = new BrowserPrefsBackend(site, prefs);
        backend.SetString("Savegame.campaign", "new");
        backend.DeleteKey("Savegame.campaign");
        Assert.IsFalse(backend.HasKey("Savegame.campaign"), "the old copy must not come back");
    }

    [Test]
    public void LocalStorage_IsOnlyThereInTheBrowser()
    {
        Assert.IsFalse(LocalStorage.IsAvailable);
        var storage = new LocalStorage();
        Assert.IsFalse(storage.TrySet("x", "y"));
        Assert.IsFalse(storage.TryGet("x", out _));
        storage.Delete("x");
    }

    [Test]
    public void Settings_KeepTheirValuesInTheStorage_AndFallBackWhenItRefuses()
    {
        string file = Path.Combine(Path.GetTempPath(), $"browser-settings-{System.Guid.NewGuid():N}.json");
        try
        {
            var site = new FakeStorage();
            var store = new BrowserSettingsStore(site, new FileSettingsStore(file));
            store.SetInt("quality", 2);
            store.SetFloat("volume", 0.35f);
            store.SetString("language", "de");
            store.Save();
            Assert.AreEqual("2", site.Values["Settings.quality"]);
            Assert.AreEqual("de", site.Values["Settings.language"]);

            var again = new BrowserSettingsStore(site, new FileSettingsStore(file + ".other"));
            Assert.AreEqual(2, again.GetInt("quality", 0));
            Assert.AreEqual(0.35f, again.GetFloat("volume", 1f), 1e-6f);
            Assert.AreEqual("de", again.GetString("language", "en"));

            site.Refuses = true;
            var fallback = new FileSettingsStore(file);
            var refused = new BrowserSettingsStore(site, fallback);
            refused.SetInt("fov", 80);
            refused.Save();
            Assert.AreEqual(80, fallback.GetInt("fov", 0));
        }
        finally
        {
            File.Delete(file);
            File.Delete(file + ".other");
        }
    }
}
