using System.Collections.Generic;
using UnityEngine;

namespace Settings
{
    /**
     * The resolution rules of the video settings as pure functions, testable in
     * EditMode: the list shown in the dropdown (Screen.resolutions without the
     * duplicates that only differ in refresh rate, largest first) and the size to use
     * for a saved one that the monitor may no longer offer.
     */
    public static class DisplayResolutions
    {
        /// <summary>The sizes of <paramref name="resolutions"/>, each once, largest first.</summary>
        public static List<Vector2Int> Distinct(IEnumerable<Vector2Int> resolutions)
        {
            var sizes = new List<Vector2Int>();
            foreach (Vector2Int size in resolutions)
            {
                if (size.x > 0 && size.y > 0 && !sizes.Contains(size))
                {
                    sizes.Add(size);
                }
            }

            sizes.Sort(CompareLargestFirst);
            return sizes;
        }

        /// <summary>The sizes of Unity resolutions, each once, largest first.</summary>
        public static List<Vector2Int> Distinct(Resolution[] resolutions)
        {
            var sizes = new List<Vector2Int>(resolutions.Length);
            foreach (Resolution resolution in resolutions)
            {
                sizes.Add(new Vector2Int(resolution.width, resolution.height));
            }

            return Distinct(sizes);
        }

        /// <summary>
        /// The size to use for <paramref name="saved"/>: itself if the monitor offers it,
        /// otherwise the next smaller one (the largest that fits into it), otherwise the
        /// smallest there is. <paramref name="available"/> must be sorted largest first
        /// (Distinct). Returns <paramref name="saved"/> if nothing is available.
        /// </summary>
        public static Vector2Int Pick(Vector2Int saved, IReadOnlyList<Vector2Int> available)
        {
            if (available == null || available.Count == 0)
            {
                return saved;
            }

            foreach (Vector2Int size in available)
            {
                if (size.x <= saved.x && size.y <= saved.y)
                {
                    return size;
                }
            }

            return available[available.Count - 1];
        }

        /// <summary>The text of a size in the dropdown, e.g. "1920 × 1080".</summary>
        public static string Label(Vector2Int size)
        {
            return $"{size.x} × {size.y}";
        }

        private static int CompareLargestFirst(Vector2Int a, Vector2Int b)
        {
            int byWidth = b.x.CompareTo(a.x);
            return byWidth != 0 ? byWidth : b.y.CompareTo(a.y);
        }
    }
}
