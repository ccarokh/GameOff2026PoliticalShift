using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

/**
 * A Linux build of the current commit, made in the open editor - after every commit a
 * worker calls BuildLinux through the Unity MCP (or someone uses the menu item) so
 * errors that only show up in a player are found right away.
 *
 * The build goes to Builds/Linux/<yyyyMMdd-HHmm>_<short commit hash>/ with the scenes
 * of the build list. Only the newest KeepBuilds build folders are kept. The result
 * (success, path, duration, size, errors and warnings) is returned, logged and written
 * to Builds/Linux/last-build.txt, so it can still be read when the caller timed out.
 * Over the Unity MCP use StartBuildLinux: it returns at once and the build runs on
 * the next editor update - a blocking BuildLinux call outlasts the MCP timeout.
 *
 * The main menu's backdrop (#3636, MenuBackdropBuild): -menuBackdrop video|live on the
 * command line, otherwise the checkout's setting (a fresh checkout: live); the result names it.
 *
 * The active platform of the editor is never switched: if it is not Linux the build
 * is refused, because a switch reimports the whole project.
 */
public static class CommitBuild
{
    public const string MenuPath = "Tools/Political Shift/Build Linux (Commit)";

    /// <summary>Relative to the project folder; ignored by git (/Builds/).</summary>
    public const string OutputRoot = "Builds/Linux";

    public const int KeepBuilds = 5;

    private const string ExecutableName = "PoliticalShift.x86_64";

    private const string LastBuildFile = "last-build.txt";

    private const int MaxListedMessages = 20;

    /// <summary>SessionState flag: StartBuildLinux asked for a build that has not begun yet.</summary>
    private const string PendingBuildKey = "CommitBuild.PendingBuild";

    /// <summary>Build folders made by this script - nothing else in OutputRoot is ever deleted.</summary>
    private static readonly Regex BuildFolderPattern = new Regex(@"^\d{8}-\d{4}_[0-9a-f]+(-\d+)?$");

    public class Result
    {
        public bool Succeeded;
        public string Outcome = string.Empty;
        public string OutputFolder = string.Empty;
        public string Executable = string.Empty;
        public string Commit = string.Empty;

        /// <summary>The main menu's backdrop of the build and what that left out (#3636).</summary>
        public string Backdrop = string.Empty;

        /// <summary>The working tree had changes that are not in the commit (git status --porcelain).</summary>
        public bool Dirty;

        /// <summary>Paths reported by git status --porcelain, at most MaxListedMessages.</summary>
        public List<string> DirtyFiles = new List<string>();

        /// <summary>Open scenes with unsaved changes - the build uses the saved files, not these.</summary>
        public List<string> UnsavedScenes = new List<string>();

        public List<string> Scenes = new List<string>();
        public double DurationSeconds;
        public ulong SizeBytes;
        public int ErrorCount;
        public int WarningCount;
        public List<string> Errors = new List<string>();
        public List<string> Warnings = new List<string>();
        public List<string> RemovedBuilds = new List<string>();

        public override string ToString()
        {
            var text = new StringBuilder();
            text.AppendLine($"{nameof(CommitBuild)}: {Outcome}");
            text.AppendLine($"  Commit: {Commit}{(Dirty ? " (dirty)" : string.Empty)}");
            text.AppendLine($"  Output: {Executable}");
            text.AppendLine($"  Duration: {DurationSeconds:0.0} s, size: {SizeBytes / (1024.0 * 1024.0):0.0} MB");
            text.AppendLine($"  Errors: {ErrorCount}, warnings: {WarningCount}");
            text.AppendLine($"  Scenes: {string.Join(", ", Scenes)}");
            if (!string.IsNullOrEmpty(Backdrop))
            {
                text.AppendLine($"  {Backdrop}");
            }

            AppendList(text, "Dirty files", DirtyFiles);
            AppendList(text, "Unsaved scenes (not in the build)", UnsavedScenes);
            AppendList(text, "Error messages", Errors);
            AppendList(text, "Warning messages", Warnings);
            AppendList(text, "Removed old builds", RemovedBuilds);
            return text.ToString().TrimEnd();
        }

        private static void AppendList(StringBuilder text, string title, List<string> items)
        {
            if (items.Count == 0)
            {
                return;
            }

            text.AppendLine($"  {title}:");
            foreach (string item in items)
            {
                text.AppendLine($"    - {item}");
            }
        }
    }

    #region Public Methods

    [MenuItem(MenuPath)]
    private static void BuildFromMenu()
    {
        BuildLinux();
    }

    [MenuItem(MenuPath, true)]
    private static bool CanBuildFromMenu()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
    }

    /// <summary>
    /// Starts BuildLinux on the next editor update (after a pending compile and domain
    /// reload, if there is one) and returns at once - for callers
    /// that time out long before the build is done (a Unity MCP call: the build blocks
    /// the editor for minutes). Read the result from OutputRoot/last-build.txt or the
    /// console afterwards.
    /// </summary>
    public static string StartBuildLinux()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            return $"{nameof(CommitBuild)}: not started - the editor is in play mode or compiling.";
        }

        // Gone until this build writes it, so a caller waiting for the file can't read the last one.
        string lastBuild = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputRoot, LastBuildFile);
        if (File.Exists(lastBuild))
        {
            File.Delete(lastBuild);
        }

        // Kept in the session, so a domain reload before the build begins (a script
        // changed meanwhile) does not drop the request - ResumePendingBuild picks it up.
        SessionState.SetBool(PendingBuildKey, true);
        SchedulePendingBuild();
        return $"{nameof(CommitBuild)}: build started, the result goes to {OutputRoot}/{LastBuildFile}.";
    }

    /// <summary>
    /// Builds the scenes of the build list for StandaloneLinux64 into a new folder
    /// under OutputRoot and removes old builds. Blocks the editor until the build is
    /// done. The result is also logged and written to OutputRoot/last-build.txt.
    /// </summary>
    public static Result BuildLinux()
    {
        var result = new Result();
        var clock = Stopwatch.StartNew();

        try
        {
            Build(result);
        }
        catch (Exception exception)
        {
            result.Succeeded = false;
            result.Outcome = $"Failed: {exception.GetType().Name}: {exception.Message}";
        }

        if (result.DurationSeconds <= 0)
        {
            result.DurationSeconds = clock.Elapsed.TotalSeconds;
        }

        Report(result);
        return result;
    }

    /// <summary>
    /// The folder names to delete so that only the newest `keep` builds stay. Only
    /// names in the format of this script (yyyyMMdd-HHmm_hash, optionally -n) are
    /// builds - anything else is never picked. Newest by name, which starts with the
    /// date.
    /// </summary>
    public static IEnumerable<string> SelectBuildsToRemove(IEnumerable<string> folderNames, int keep)
    {
        return folderNames
            .Where(name => name != null && BuildFolderPattern.IsMatch(name))
            .OrderByDescending(name => name, StringComparer.Ordinal)
            .Skip(Math.Max(0, keep))
            .ToArray();
    }

    #endregion

    #region Private Methods

    [InitializeOnLoadMethod]
    private static void ResumePendingBuild()
    {
        if (SessionState.GetBool(PendingBuildKey, false))
        {
            SchedulePendingBuild();
        }
    }

    private static void SchedulePendingBuild()
    {
        EditorApplication.update -= RunPendingBuild;
        EditorApplication.update += RunPendingBuild;

        // An editor without focus may sit idle - wake it so the update comes.
        EditorApplication.QueuePlayerLoopUpdate();
    }

    private static void RunPendingBuild()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        EditorApplication.update -= RunPendingBuild;
        SessionState.EraseBool(PendingBuildKey);
        BuildLinux();
    }

    private static void Build(Result result)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            result.Outcome = "Refused: the editor is in play mode.";
            return;
        }

        if (EditorApplication.isCompiling)
        {
            result.Outcome = "Refused: scripts are compiling.";
            return;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
        {
            result.Outcome = $"Refused: the active platform is {EditorUserBuildSettings.activeBuildTarget}, not StandaloneLinux64 - switching would reimport the project.";
            return;
        }

        string projectFolder = Path.GetDirectoryName(Application.dataPath);

        result.Commit = RunGit(projectFolder, "rev-parse --short HEAD").Trim();
        if (string.IsNullOrEmpty(result.Commit))
        {
            result.Commit = "nogit";
        }

        string[] changes = RunGit(projectFolder, "status --porcelain")
            .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        result.Dirty = changes.Length > 0;
        result.DirtyFiles.AddRange(changes.Take(MaxListedMessages).Select(line => line.TrimEnd()));
        if (changes.Length > MaxListedMessages)
        {
            result.DirtyFiles.Add($"... and {changes.Length - MaxListedMessages} more");
        }

        for (int index = 0; index < EditorSceneManager.sceneCount; index++)
        {
            var scene = EditorSceneManager.GetSceneAt(index);
            if (scene.isDirty)
            {
                result.UnsavedScenes.Add(string.IsNullOrEmpty(scene.path) ? "(untitled)" : scene.path);
            }
        }

        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        result.Scenes.AddRange(scenes);
        if (scenes.Length == 0)
        {
            result.Outcome = "Refused: the build list has no enabled scene.";
            return;
        }

        string root = Path.Combine(projectFolder, OutputRoot);
        DateTime buildTime = DateTime.Now;
        string folderName = $"{buildTime:yyyyMMdd-HHmm}_{result.Commit}";
        string folder = Path.Combine(root, folderName);
        for (int suffix = 2; Directory.Exists(folder); suffix++)
        {
            folder = Path.Combine(root, $"{folderName}-{suffix}");
        }

        result.OutputFolder = folder;
        result.Executable = Path.Combine(folder, ExecutableName);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = result.Executable,
            target = BuildTarget.StandaloneLinux64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };

        if (!MenuBackdropBuild.TryResolveForThisBuild(out PoliticalShift.Menus.MenuBackdropKind backdrop, out string backdropError))
        {
            result.Outcome = $"Refused: {backdropError}.";
            return;
        }

        // The version line in the main menu (#3533) and its backdrop (#3636) - written after the dirty check.
        BuildReport report;
        BuildVersionFile.Write(result.Commit, result.Dirty, buildTime);
        MenuBackdropBuild.Write(backdrop);
        try
        {
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            BuildVersionFile.Remove();
            MenuBackdropBuild.Remove();
        }

        result.Backdrop = report.summary.result == BuildResult.Succeeded
            ? MenuBackdropBuild.Finish(backdrop, folder)
            : $"Menu backdrop: {PoliticalShift.Menus.MenuBackdrop.Name(backdrop)}";

        BuildSummary summary = report.summary;

        result.Succeeded = summary.result == BuildResult.Succeeded;
        result.Outcome = result.Succeeded ? "Succeeded" : $"Failed ({summary.result})";
        result.DurationSeconds = summary.totalTime.TotalSeconds;
        result.SizeBytes = Directory.Exists(folder) ? FolderSize(folder) : summary.totalSize;
        result.ErrorCount = summary.totalErrors;
        result.WarningCount = summary.totalWarnings;
        CollectMessages(report, result);

        if (result.Succeeded)
        {
            RemoveOldBuilds(root, result);
        }
        else if (Directory.Exists(folder))
        {
            // A broken build must not push a working one out of the last KeepBuilds.
            Directory.Delete(folder, true);
        }
    }

    private static void CollectMessages(BuildReport report, Result result)
    {
        foreach (BuildStep step in report.steps)
        {
            foreach (BuildStepMessage message in step.messages)
            {
                string line = message.content.Split('\n')[0].Trim();
                if (message.type == LogType.Error || message.type == LogType.Exception || message.type == LogType.Assert)
                {
                    AddLimited(result.Errors, line);
                }
                else if (message.type == LogType.Warning)
                {
                    AddLimited(result.Warnings, line);
                }
            }
        }
    }

    private static void AddLimited(List<string> list, string line)
    {
        if (list.Count < MaxListedMessages && !list.Contains(line))
        {
            list.Add(line);
        }
    }

    /// <summary>Deletes the build folders SelectBuildsToRemove picks from the folders in root.</summary>
    private static void RemoveOldBuilds(string root, Result result)
    {
        string[] folders = Directory.GetDirectories(root).Select(Path.GetFileName).ToArray();

        foreach (string old in SelectBuildsToRemove(folders, KeepBuilds))
        {
            Directory.Delete(Path.Combine(root, old), true);
            result.RemovedBuilds.Add(old);
        }
    }

    private static ulong FolderSize(string folder)
    {
        ulong size = 0;
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            size += (ulong)new FileInfo(file).Length;
        }

        return size;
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
            Debug.LogWarning($"{nameof(CommitBuild)}: git {arguments} failed - {exception.Message}");
            return string.Empty;
        }
    }

    private static void Report(Result result)
    {
        string text = result.ToString();

        if (result.Succeeded)
        {
            Debug.Log(text);
        }
        else
        {
            Debug.LogError(text);
        }

        try
        {
            string root = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputRoot);
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, LastBuildFile), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{text}\n");
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"{nameof(CommitBuild)}: could not write {LastBuildFile} - {exception.Message}");
        }
    }

    #endregion
}
