using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using Savegames;
using Settings;
using UnityEngine;

/**
 * Where the tests keep what they save (#3685). Outside any namespace, so it runs once around
 * every test of this assembly: savegames (SavegameManager) and the settings file
 * (SettingsStore) go to a temporary folder of their own, which is deleted afterwards. The
 * game's files in the real folder - Application.persistentDataPath, where the user's
 * savegames and settings are (IsGuarded) - are fingerprinted before and checked after every
 * test (StorageGuard): the test that wrote there fails, by name.
 */
[SetUpFixture]
[StorageGuard]
public class TestStorage
{
    private static IDisposable s_Redirect;

    /// <summary>The temporary folder the tests save to.</summary>
    public static string Folder { get; private set; }

    /// <summary>The real folder's files and their checksums when the run began.</summary>
    public static IReadOnlyDictionary<string, string> RealBefore { get; private set; } = new Dictionary<string, string>();

    [OneTimeSetUp]
    public void Begin()
    {
        RealBefore = Fingerprint(Application.persistentDataPath);
        Folder = Path.Combine(Path.GetTempPath(), "PoliticalShiftTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        s_Redirect = SavegameManager.RedirectTo(Folder);
        SettingsStore.FolderOverride = Folder;
    }

    [OneTimeTearDown]
    public void End()
    {
        s_Redirect?.Dispose();
        s_Redirect = null;
        SettingsStore.FolderOverride = null;
        try
        {
            Directory.Delete(Folder, true);
        }
        catch (Exception)
        {
            // Already gone.
        }

        CollectionAssert.IsEmpty(Changes(RealBefore, Fingerprint(Application.persistentDataPath)),
            "A test wrote into the real save folder (the user's savegames and settings)");
    }

    /// <summary>Every file of the game under <paramref name="folder"/> (IsGuarded) with its checksum.</summary>
    public static Dictionary<string, string> Fingerprint(string folder)
    {
        var files = new Dictionary<string, string>();
        if (!Directory.Exists(folder))
        {
            return files;
        }

        using SHA256 sha = SHA256.Create();
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (!IsGuarded(relative))
            {
                continue;
            }

            try
            {
                files[relative] = Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)));
            }
            catch (IOException)
            {
                files[relative] = "unreadable";
            }
        }

        return files;
    }

    /// <summary>
    /// Whether a file of the folder is one of the game's own that the guard watches (#3685):
    /// the savegames (*.sav, the build's and the editor's under Editor/) and the build's
    /// settings (settings.json). Not what Unity and other editors write there at times of their
    /// own - the test runner's results, crash reports, the editor's PlayerPrefs ("prefs") and
    /// the editor's settings (settings-editor.json), which another Unity open on the project
    /// writes whenever it likes. No test writes those; the tests' settings go to their own folder.
    /// </summary>
    public static bool IsGuarded(string relative) =>
        relative.EndsWith(".sav", StringComparison.Ordinal) || relative == SettingsStore.BuildFileName;

    /// <summary>The files that were added, removed or changed between two fingerprints.</summary>
    public static List<string> Changes(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after)
    {
        var changes = new List<string>();
        foreach (var (file, sum) in before)
        {
            if (!after.TryGetValue(file, out string now))
            {
                changes.Add($"{file} deleted");
            }
            else if (now != sum)
            {
                changes.Add($"{file} changed");
            }
        }

        changes.AddRange(after.Keys.Where(f => !before.ContainsKey(f)).Select(f => $"{f} created"));
        return changes;
    }
}

/// <summary>
/// Checks the real save folder around every test of the assembly (#3685): a test that adds,
/// removes or changes a file there fails. Sizes and times only, so it stays cheap; the whole
/// run is checked by checksum at its end (TestStorage).
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class)]
public sealed class StorageGuardAttribute : Attribute, ITestAction
{
    private static Dictionary<string, string> s_Before;

    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test)
    {
        s_Before = QuickPrint(Application.persistentDataPath);
    }

    public void AfterTest(ITest test)
    {
        if (s_Before == null)
        {
            return;
        }

        List<string> changes = TestStorage.Changes(s_Before, QuickPrint(Application.persistentDataPath));
        s_Before = null;
        if (changes.Count > 0)
        {
            Assert.Fail($"{test.FullName} wrote into the real save folder (the user's savegames and settings): {string.Join(", ", changes)}");
        }
    }

    /// <summary>Every file of the game in the folder (TestStorage.IsGuarded) with its size and time of writing.</summary>
    public static Dictionary<string, string> QuickPrint(string folder)
    {
        var files = new Dictionary<string, string>();
        if (!Directory.Exists(folder))
        {
            return files;
        }

        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (TestStorage.IsGuarded(relative))
            {
                var info = new FileInfo(file);
                files[relative] = $"{info.Length}/{info.LastWriteTimeUtc.Ticks}";
            }
        }

        return files;
    }
}
