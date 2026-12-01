using System;
using UnityEngine;

namespace PoliticalShift.Menus
{
    /// <summary>What runs behind the main menu (#3636).</summary>
    public enum MenuBackdropKind
    {
        /// <summary>The recorded clips from StreamingAssets/MenuFeeds (UiVideoFeed).</summary>
        Video,

        /// <summary>The game scene itself, loaded behind the menu and filmed by one feed camera (LiveBackdrop).</summary>
        Live,
    }

    /**
     * Which backdrop the main menu shows, chosen when the game is built (#3636): Live (the
     * default) or Video.
     *
     * - A build: the build scripts (PlatformBuild, CommitBuild through MenuBackdropBuild) write
     *   the variant into Resources/MenuBackdrop for the duration of the build, the way they
     *   write the build version. Without that file a player shows the live scene.
     * - The editor: the menu "Tools/Political Shift/Menu Backdrop" sets it for this checkout
     *   (UserSettings, not in git) - for play mode and for builds without -menuBackdrop.
     *   Switched in play mode, the running main menu changes over at once (Changed).
     */
    public static class MenuBackdrop
    {
        /// <summary>The resource the build writes the variant into ("video" or "live").</summary>
        public const string ResourceName = "MenuBackdrop";

        /// <summary>The command line argument of the build scripts: -menuBackdrop video|live.</summary>
        public const string Argument = "-menuBackdrop";

        /// <summary>The key of the editor's setting (EditorUserSettings).</summary>
        public const string EditorKey = "PoliticalShift.MenuBackdrop";

        /// <summary>Without a choice: the game scene, live - the videos only when asked for.</summary>
        public const MenuBackdropKind Default = MenuBackdropKind.Live;

        private static bool s_Read;
        private static MenuBackdropKind s_Current;

        /// <summary>The editor's setting changed (only in the editor).</summary>
        public static event Action<MenuBackdropKind> Changed;

        /// <summary>The backdrop of this build - in the editor the editor's setting.</summary>
        public static MenuBackdropKind Current
        {
            get
            {
                if (!s_Read)
                {
                    s_Current = Read();
                    s_Read = true;
                }

                return s_Current;
            }
        }

        /// <summary>The name of a variant, as the command line and the resource spell it.</summary>
        public static string Name(MenuBackdropKind kind)
        {
            return kind == MenuBackdropKind.Live ? "live" : "video";
        }

        /// <summary>"video" or "live" (any case, spaces round it allowed); false for anything else.</summary>
        public static bool TryParse(string text, out MenuBackdropKind kind)
        {
            kind = Default;
            switch (text?.Trim().ToLowerInvariant())
            {
                case "video":
                    kind = MenuBackdropKind.Video;
                    return true;
                case "live":
                    kind = MenuBackdropKind.Live;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The variant a command line asks for. False without -menuBackdrop; with it,
        /// <paramref name="error"/> says what is wrong when its value is missing or unknown.
        /// </summary>
        public static bool TryFromArguments(string[] arguments, out MenuBackdropKind kind, out string error)
        {
            kind = Default;
            error = null;
            int index = arguments != null ? Array.IndexOf(arguments, Argument) : -1;
            if (index < 0)
            {
                return false;
            }

            string value = index + 1 < arguments.Length ? arguments[index + 1] : null;
            if (!TryParse(value, out kind))
            {
                error = $"{Argument} needs video or live, not '{value}'";
                kind = Default;
            }

            return true;
        }

        /// <summary>The variant of a build's resource text; the default for none or anything unknown.</summary>
        public static MenuBackdropKind FromResourceText(string text)
        {
            return TryParse(text, out MenuBackdropKind kind) ? kind : Default;
        }

#if UNITY_EDITOR
        /// <summary>The editor's setting for this checkout.</summary>
        public static MenuBackdropKind EditorSetting
        {
            get => TryParse(UnityEditor.EditorUserSettings.GetConfigValue(EditorKey), out MenuBackdropKind kind) ? kind : Default;
            set
            {
                UnityEditor.EditorUserSettings.SetConfigValue(EditorKey, Name(value));
                s_Current = value;
                s_Read = true;
                Changed?.Invoke(value);
            }
        }
#endif

        private static MenuBackdropKind Read()
        {
#if UNITY_EDITOR
            return EditorSetting;
#else
            var text = Resources.Load<TextAsset>(ResourceName);
            return FromResourceText(text != null ? text.text : null);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Read = false;
        }
    }
}
