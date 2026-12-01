using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PoliticalShift.Menus;
using UnityEditor;
using UnityEngine;

/**
 * The main menu's backdrop in the builds (#3636, MenuBackdrop): Live (the game scene behind
 * the menu, the default) or Video (the recorded clips).
 *
 * - Which: the command line's -menuBackdrop video|live, otherwise this checkout's setting
 *   (menu Tools/Political Shift/Menu Backdrop, also for play mode). A fresh checkout builds
 *   the live backdrop; -menuBackdrop video brings the clips back.
 * - Into the player: Write puts the variant into Resources/MenuBackdrop for the duration of
 *   the build, Remove takes it out again (as BuildVersionFile; .gitignore keeps a leftover out).
 * - Out of a live build: StripVideos deletes the clips (StreamingAssets/MenuFeeds) from the
 *   finished build - StreamingAssets is always copied whole, and the live menu never plays them.
 *
 * PlatformBuild (WebGL, Windows) and CommitBuild (Linux) do all three and name the variant in
 * their report.
 */
public static class MenuBackdropBuild
{
    public const string MenuRoot = "Tools/Political Shift/Menu Backdrop/";

    public const string Folder = "Assets/MainMenu/Resources";

    public const string AssetPath = Folder + "/" + MenuBackdrop.ResourceName + ".txt";

    /// <summary>The folder of the clips inside StreamingAssets.</summary>
    public const string VideoFolder = "MenuFeeds";

    private const string StreamingAssetsFolder = "StreamingAssets";

    /// <summary>
    /// The variant to build: the one <paramref name="arguments"/> ask for, else the editor's
    /// setting. False, with <paramref name="error"/>, for a -menuBackdrop without a known value.
    /// </summary>
    public static bool TryResolve(string[] arguments, MenuBackdropKind setting, out MenuBackdropKind kind, out string error)
    {
        if (MenuBackdrop.TryFromArguments(arguments, out kind, out error))
        {
            return error == null;
        }

        kind = setting;
        return true;
    }

    /// <summary>The variant of a build from the command line of this editor.</summary>
    public static bool TryResolveForThisBuild(out MenuBackdropKind kind, out string error)
    {
        return TryResolve(Environment.GetCommandLineArgs(), MenuBackdrop.EditorSetting, out kind, out error);
    }

    /// <summary>Puts the variant into the player's Resources.</summary>
    public static void Write(MenuBackdropKind kind)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder), Path.GetFileName(Folder));
        }

        File.WriteAllText(AssetPath, MenuBackdrop.Name(kind));
        AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);
    }

    /// <summary>Deletes the file and its Resources folder. Does nothing if they are not there.</summary>
    public static void Remove()
    {
        if (AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.DeleteAsset(Folder);
        }
    }

    /// <summary>Whether a build of <paramref name="kind"/> carries the clips.</summary>
    public static bool ShipsVideos(MenuBackdropKind kind)
    {
        return kind == MenuBackdropKind.Video;
    }

    /// <summary>
    /// Deletes the clips (every StreamingAssets/MenuFeeds) from the finished build in
    /// <paramref name="buildFolder"/> - and a StreamingAssets folder left empty by that.
    /// Returns the files deleted, relative to the build folder.
    /// </summary>
    public static List<string> StripVideos(string buildFolder)
    {
        var deleted = new List<string>();
        if (string.IsNullOrEmpty(buildFolder) || !Directory.Exists(buildFolder))
        {
            return deleted;
        }

        string root = Path.GetFullPath(buildFolder);
        foreach (string streaming in Directory.GetDirectories(root, StreamingAssetsFolder, SearchOption.AllDirectories))
        {
            string videos = Path.Combine(streaming, VideoFolder);
            if (!Directory.Exists(videos))
            {
                continue;
            }

            deleted.AddRange(Directory.GetFiles(videos, "*", SearchOption.AllDirectories)
                .Select(file => file.Substring(root.Length + 1).Replace('\\', '/')));
            Directory.Delete(videos, true);
            if (!Directory.EnumerateFileSystemEntries(streaming).Any())
            {
                Directory.Delete(streaming);
            }
        }

        deleted.Sort(StringComparer.Ordinal);
        return deleted;
    }

    /// <summary>
    /// After the build: a live build loses its clips. The line for the build's report: the
    /// variant, and how many clips went.
    /// </summary>
    public static string Finish(MenuBackdropKind kind, string buildFolder)
    {
        if (ShipsVideos(kind))
        {
            return $"Menu backdrop: {MenuBackdrop.Name(kind)}";
        }

        List<string> deleted = StripVideos(buildFolder);
        return $"Menu backdrop: {MenuBackdrop.Name(kind)} ({deleted.Count} video files left out)";
    }

    [MenuItem(MenuRoot + "Video")]
    private static void SetVideo()
    {
        Set(MenuBackdropKind.Video);
    }

    [MenuItem(MenuRoot + "Video", true)]
    private static bool CheckVideo()
    {
        Menu.SetChecked(MenuRoot + "Video", MenuBackdrop.EditorSetting == MenuBackdropKind.Video);
        return true;
    }

    [MenuItem(MenuRoot + "Live")]
    private static void SetLive()
    {
        Set(MenuBackdropKind.Live);
    }

    [MenuItem(MenuRoot + "Live", true)]
    private static bool CheckLive()
    {
        Menu.SetChecked(MenuRoot + "Live", MenuBackdrop.EditorSetting == MenuBackdropKind.Live);
        return true;
    }

    private static void Set(MenuBackdropKind kind)
    {
        MenuBackdrop.EditorSetting = kind;
        Debug.Log($"{nameof(MenuBackdropBuild)}: the main menu's backdrop is {MenuBackdrop.Name(kind)} - in play mode and in builds without {MenuBackdrop.Argument}.");
    }
}
