using System;
using System.Globalization;
using UnityEngine;

namespace Versioning
{
    /**
     * Which build is running (#3533): the short commit hash, whether the working tree had
     * changes that are not in that commit, and when the build was made, e.g.
     * "8aff733 · 17.11. 20:30". In the editor it is just "Editor".
     *
     * The build scripts (CommitBuild, PlatformBuild) write the data as JSON into
     * Resources/BuildVersion right before the build and delete it again afterwards, so
     * the file only exists inside a player. Its stamp is the same as the one in the name
     * of the build folder (yyyyMMdd-HHmm_hash).
     */
    [Serializable]
    public class BuildVersion
    {
        /// <summary>Resources.Load name of the file the build scripts write.</summary>
        public const string ResourceName = "BuildVersion";

        /// <summary>The time format of the build folder names.</summary>
        public const string StampFormat = "yyyyMMdd-HHmm";

        public const string EditorText = "Editor";

        public string Commit;

        public bool Dirty;

        /// <summary>Build time in <see cref="StampFormat"/>.</summary>
        public string Stamp;

        private static string s_Current;

        /// <summary>The line for this build: "Editor" in the editor, empty if a player has no data.</summary>
        public static string Current
        {
            get
            {
                if (s_Current == null)
                {
                    var file = Application.isEditor ? null : Resources.Load<TextAsset>(ResourceName);
                    s_Current = Describe(Application.isEditor, file != null ? file.text : null);
                }

                return s_Current;
            }
        }

        /// <summary>The line for the given data. Missing or broken data gives an empty line.</summary>
        public static string Describe(bool isEditor, string json)
        {
            if (isEditor)
            {
                return EditorText;
            }

            if (string.IsNullOrEmpty(json))
            {
                return string.Empty;
            }

            BuildVersion version;
            try
            {
                version = JsonUtility.FromJson<BuildVersion>(json);
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }

            if (version == null || string.IsNullOrEmpty(version.Commit)
                || !DateTime.TryParseExact(version.Stamp, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time))
            {
                return string.Empty;
            }

            return Format(version.Commit, version.Dirty, time);
        }

        /// <summary>"8aff733 · 17.11. 20:30", with " dirty" after the hash if the tree had changes.</summary>
        public static string Format(string commit, bool dirty, DateTime time)
        {
            return $"{commit}{(dirty ? " dirty" : string.Empty)} · {time.ToString("dd.MM. HH:mm", CultureInfo.InvariantCulture)}";
        }

        /// <summary>The JSON the build scripts write.</summary>
        public static string ToJson(string commit, bool dirty, DateTime time)
        {
            return JsonUtility.ToJson(new BuildVersion
            {
                Commit = commit,
                Dirty = dirty,
                Stamp = time.ToString(StampFormat, CultureInfo.InvariantCulture),
            });
        }
    }
}
