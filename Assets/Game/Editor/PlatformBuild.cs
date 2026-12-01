using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/**
 * Test builds for the platforms the game is published on: WebGL (itch.io, in the
 * browser) and Windows. Made from the command line in a second checkout of the
 * repository - never in the shared editor, which stays on Linux because a platform
 * switch reimports the whole project:
 *
 *   Unity -batchmode -quit -projectPath <checkout> -buildTarget WebGL \
 *         -executeMethod PlatformBuild.BuildWebGL [-platformBuildOutput <folder>]
 *   Unity -batchmode -quit -projectPath <checkout> -buildTarget Win64 \
 *         -executeMethod PlatformBuild.BuildWindows [-platformBuildOutput <folder>]
 *
 * The main menu's backdrop (#3636, MenuBackdropBuild): add -menuBackdrop video|live; without
 * it the checkout's setting counts (a fresh checkout: live). The report names it.
 *
 * Each build goes to <output>/<Platform>/<yyyyMMdd-HHmm>_<short commit hash>/ and is
 * packed next to it as a ZIP with the build at its top level (for itch.io: index.html
 * at the root). The default output is the Builds folder of the checkout.
 *
 * The build profiles in BuildProfileFolder are used when they exist (their scene list
 * is the global one); CreateBuildProfiles makes them. The WebGL publishing settings
 * itch.io needs (compression with decompression fallback) are project settings, set
 * once with ConfigureWebGL.
 */
public static class PlatformBuild
{
    public const string BuildProfileFolder = "Assets/Settings/Build Profiles";

    public const string WebGLProfilePath = BuildProfileFolder + "/WebGL.asset";

    public const string WindowsProfilePath = BuildProfileFolder + "/Windows.asset";

    private const string ProductFileName = "PoliticalShift";

    private const string OutputArgument = "-platformBuildOutput";

    private const string DoNotShipSuffix = "_DoNotShip";

    #region Public Methods

    /// <summary>Command line: builds the WebGL player and its ZIP. Exits the editor with 0 on success.</summary>
    public static void BuildWebGL()
    {
        bool succeeded = false;
        try
        {
            if (!PlayerSettingsAreFitForItch(out string problem))
            {
                Debug.LogError($"{nameof(PlatformBuild)}: {problem} - run {nameof(PlatformBuild)}.{nameof(ConfigureWebGL)} and commit ProjectSettings.asset.");
            }
            else
            {
                succeeded = Build(BuildTarget.WebGL, "WebGL", WebGLProfilePath, folder => folder);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }

        ExitIfBatchMode(succeeded);
    }

    /// <summary>Command line: builds the Windows player (Mono) and its ZIP. Exits the editor with 0 on success.</summary>
    public static void BuildWindows()
    {
        bool succeeded = false;
        try
        {
            succeeded = Build(BuildTarget.StandaloneWindows64, "Windows", WindowsProfilePath, folder => Path.Combine(folder, ProductFileName + ".exe"));
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }

        ExitIfBatchMode(succeeded);
    }

    /// <summary>
    /// The WebGL settings for itch.io: Gzip with decompression fallback - itch.io does not
    /// send the Content-Encoding header, so the loader must unpack the files itself.
    /// </summary>
    [MenuItem("Tools/Political Shift/Configure WebGL for itch.io")]
    public static void ConfigureWebGL()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        AssetDatabase.SaveAssets();
        Debug.Log($"{nameof(PlatformBuild)}: WebGL set to Gzip with decompression fallback.");
    }

    /// <summary>Command line: ConfigureWebGL and CreateBuildProfiles in one go.</summary>
    public static void PrepareProject()
    {
        ConfigureWebGL();
        CreateBuildProfiles();
    }

    /// <summary>Makes the WebGL and Windows build profiles that do not exist yet.</summary>
    [MenuItem("Tools/Political Shift/Create Build Profiles (WebGL, Windows)")]
    public static void CreateBuildProfiles()
    {
        CreateBuildProfile(WebGLProfilePath, BuildTarget.WebGL);
        CreateBuildProfile(WindowsProfilePath, BuildTarget.StandaloneWindows64);
        AssetDatabase.SaveAssets();
    }

    #endregion

    #region Private Methods

    private static bool Build(BuildTarget target, string platformName, string profilePath, Func<string, string> locationInFolder)
    {
        if (EditorUserBuildSettings.activeBuildTarget != target)
        {
            Debug.LogError($"{nameof(PlatformBuild)}: the active platform is {EditorUserBuildSettings.activeBuildTarget}, not {target} - start the editor with -buildTarget.");
            return false;
        }

        string projectFolder = Path.GetDirectoryName(Application.dataPath);
        string commit = RunGit(projectFolder, "rev-parse --short HEAD").Trim();
        if (string.IsNullOrEmpty(commit))
        {
            commit = "nogit";
        }

        bool dirty = RunGit(projectFolder, "status --porcelain").Trim().Length > 0;
        DateTime buildTime = DateTime.Now;
        string name = $"{buildTime:yyyyMMdd-HHmm}_{commit}";
        string root = Path.Combine(OutputFolder(projectFolder), platformName);
        string folder = Path.Combine(root, name);
        string zip = Path.Combine(root, $"{ProductFileName}-{platformName}-{name}.zip");
        Directory.CreateDirectory(root);

        BuildReport report;
        var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profilePath);
        if (!MenuBackdropBuild.TryResolveForThisBuild(out PoliticalShift.Menus.MenuBackdropKind backdrop, out string backdropError))
        {
            Debug.LogError($"{nameof(PlatformBuild)}: {backdropError}");
            return false;
        }

        // The version line in the main menu (#3533) and its backdrop (#3636) - written after the dirty check.
        BuildVersionFile.Write(commit, dirty, buildTime);
        MenuBackdropBuild.Write(backdrop);
        try
        {
            if (profile != null)
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
                {
                    buildProfile = profile,
                    locationPathName = locationInFolder(folder),
                    options = BuildOptions.None,
                });
            }
            else
            {
                Debug.LogWarning($"{nameof(PlatformBuild)}: no build profile at {profilePath}, building with the global settings.");
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                    locationPathName = locationInFolder(folder),
                    target = target,
                    targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                    options = BuildOptions.None,
                });
            }
        }
        finally
        {
            BuildVersionFile.Remove();
            MenuBackdropBuild.Remove();
        }

        BuildSummary summary = report.summary;
        bool succeeded = summary.result == BuildResult.Succeeded;
        string backdropLine = succeeded ? MenuBackdropBuild.Finish(backdrop, folder) : $"Menu backdrop: {PoliticalShift.Menus.MenuBackdrop.Name(backdrop)}";
        string text = $"{nameof(PlatformBuild)} {platformName}: {(succeeded ? "Succeeded" : $"Failed ({summary.result})")}\n"
            + $"  Commit: {commit}{(dirty ? " (dirty)" : string.Empty)}\n"
            + $"  Duration: {summary.totalTime.TotalSeconds:0.0} s, errors: {summary.totalErrors}, warnings: {summary.totalWarnings}\n"
            + $"  Scripting backend: {PlayerSettings.GetScriptingBackend(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)))}\n"
            + $"  {backdropLine}\n"
            + $"  Output: {folder}";

        if (succeeded)
        {
            Pack(folder, zip);
            text += $"\n  Size: {FolderSize(folder) / 1048576.0:0.0} MB, ZIP: {new FileInfo(zip).Length / 1048576.0:0.0} MB\n  ZIP file: {zip}";
            Debug.Log(text);
        }
        else
        {
            Debug.LogError(text);
        }

        return succeeded;
    }

    /// <summary>
    /// The build folder's content as a ZIP, the files at its top level. Folders Unity
    /// marks as not to be shipped (..._DoNotShip, e.g. the Burst debug information) stay out.
    /// </summary>
    private static void Pack(string folder, string zip)
    {
        if (File.Exists(zip))
        {
            File.Delete(zip);
        }

        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string entry = file.Substring(folder.Length + 1).Replace('\\', '/');
                if (entry.Split('/')[0].EndsWith(DoNotShipSuffix, StringComparison.Ordinal))
                {
                    continue;
                }

                archive.CreateEntryFromFile(file, entry, System.IO.Compression.CompressionLevel.Optimal);
            }
        }
    }

    private static bool PlayerSettingsAreFitForItch(out string problem)
    {
        problem = null;
        if (PlayerSettings.WebGL.compressionFormat == WebGLCompressionFormat.Disabled)
        {
            problem = "WebGL compression is off";
        }
        else if (!PlayerSettings.WebGL.decompressionFallback)
        {
            problem = "the WebGL decompression fallback is off (itch.io would not load the build)";
        }

        return problem == null;
    }

    private static void CreateBuildProfile(string path, BuildTarget target)
    {
        if (AssetDatabase.LoadAssetAtPath<BuildProfile>(path) != null)
        {
            return;
        }

        // Unity has no public way to make a build profile from a script (only the Build
        // Profiles window); this is the factory that window uses.
        MethodInfo create = typeof(BuildProfile).GetMethod(
            "CreateInstance",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(BuildTarget), typeof(StandaloneBuildSubtarget) },
            null);
        if (create == null)
        {
            Debug.LogError($"{nameof(PlatformBuild)}: BuildProfile.CreateInstance(BuildTarget, StandaloneBuildSubtarget) not found - create {path} in the Build Profiles window.");
            return;
        }

        var profile = (BuildProfile)create.Invoke(null, new object[] { target, StandaloneBuildSubtarget.Player });
        Directory.CreateDirectory(BuildProfileFolder);
        AssetDatabase.CreateAsset(profile, path);
        Debug.Log($"{nameof(PlatformBuild)}: created the build profile {path}.");
    }

    private static string OutputFolder(string projectFolder)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, OutputArgument);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : Path.Combine(projectFolder, "Builds");
    }

    private static void ExitIfBatchMode(bool succeeded)
    {
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(succeeded ? 0 : 1);
        }
    }

    private static long FolderSize(string folder)
    {
        return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length);
    }

    private static string RunGit(string workingFolder, string arguments)
    {
        try
        {
            var start = new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = workingFolder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using (Process process = Process.Start(start))
            {
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(10000);
                return process.ExitCode == 0 ? output : string.Empty;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(PlatformBuild)}: git {arguments} failed - {exception.Message}");
            return string.Empty;
        }
    }

    #endregion
}
