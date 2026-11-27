using System;
using System.IO;
using UnityEditor;
using Versioning;

/**
 * Writes the version of a build into the project right before the build and takes it
 * out again afterwards (#3533), so the player can show it (BuildVersion) and git stays
 * clean. Used by CommitBuild and PlatformBuild:
 *
 *   BuildVersionFile.Write(commit, dirty, time);
 *   try { build } finally { BuildVersionFile.Remove(); }
 *
 * Call Write after the dirty check - the file itself is new and would count. Should a
 * build crash before Remove, .gitignore keeps the folder out of git.
 */
public static class BuildVersionFile
{
    public const string Folder = "Assets/Components/BuildVersion/Resources";

    public const string AssetPath = Folder + "/" + BuildVersion.ResourceName + ".json";

    public static void Write(string commit, bool dirty, DateTime time)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder), Path.GetFileName(Folder));
        }

        File.WriteAllText(AssetPath, BuildVersion.ToJson(commit, dirty, time));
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
}
