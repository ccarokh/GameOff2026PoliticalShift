using System;
using UnityEngine;
using UnityEngine.AddressableAssets;

/**
 * Keeps the browser from mixing an old Addressables catalog into a new WebGL build
 * (#3544). The server sends no Cache-Control, so the browser keeps settings.json and
 * catalog.bin "fresh" for a while and does not even ask the server for them. After an
 * upload the page then runs the new build with the old catalog, the catalog names
 * string-table bundles that are gone (404), and every text shows its key.
 *
 * The fix: every Addressables request for a file without a content hash in its name
 * (settings.json, catalog.bin, catalog.hash) gets "?v=<build GUID>". Each build asks
 * for its own URLs, so a cached copy can only ever be the right one. Bundles already
 * carry their hash in the name and stay untouched, so unchanged bundles still come
 * from the cache across builds.
 *
 * Only in the WebGL player; it runs before the first scene, before Localization starts
 * Addressables.
 */
public static class AddressablesCacheBusting
{
    public const string VersionParameter = "v";

    private const string BundleExtension = ".bundle";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Install()
    {
        if (Application.platform != RuntimePlatform.WebGLPlayer)
        {
            return;
        }

        string version = Application.buildGUID;
        if (string.IsNullOrEmpty(version))
        {
            Debug.LogWarning($"{nameof(AddressablesCacheBusting)}: the build has no GUID, catalog requests stay without version.");

            return;
        }

        Addressables.WebRequestOverride = request => request.url = WithVersion(request.url, version);
    }

    /// <summary>
    /// The URL with "v=<paramref name="version"/>" added, unless it points to a
    /// .bundle or is empty. Keeps an existing query and the fragment.
    /// </summary>
    public static string WithVersion(string url, string version)
    {
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(version))
        {
            return url;
        }

        int fragmentStart = url.IndexOf('#');
        string fragment = fragmentStart >= 0 ? url.Substring(fragmentStart) : string.Empty;
        string withoutFragment = fragmentStart >= 0 ? url.Substring(0, fragmentStart) : url;

        int queryStart = withoutFragment.IndexOf('?');
        string path = queryStart >= 0 ? withoutFragment.Substring(0, queryStart) : withoutFragment;
        if (path.EndsWith(BundleExtension, StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        string separator = queryStart >= 0 ? "&" : "?";

        return $"{withoutFragment}{separator}{VersionParameter}={Uri.EscapeDataString(version)}{fragment}";
    }
}
