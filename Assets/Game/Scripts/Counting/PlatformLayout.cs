using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * Where the ballot boxes stand on a delivery platform (pure rules): side by side in
     * columns and rows, layer on layer - the newest last. The platform grows in depth (more rows)
     * when its boxes would otherwise stack higher than MaxLayers.
     */
    public static class PlatformLayout
    {
        /// <summary>
        /// The rows of the floor plan for up to <paramref name="peak"/> boxes: at least <paramref name="baseRows"/>,
        /// more when <paramref name="peak"/> needs more than <paramref name="maxLayers"/> layers.
        /// </summary>
        public static int Rows(int peak, int columns, int baseRows, int maxLayers)
        {
            columns = Mathf.Max(1, columns);
            baseRows = Mathf.Max(1, baseRows);
            maxLayers = Mathf.Max(1, maxLayers);
            int needed = Mathf.CeilToInt(Mathf.Max(0, peak) / (float)(columns * maxLayers));
            return Mathf.Max(baseRows, needed);
        }

        /// <summary>The place of box number <paramref name="index"/> (0 = the bottom first), relative to the foot of the platform, centred on both floor axes.</summary>
        public static Vector3 Position(int index, int columns, int rows, float columnSpacing, float rowSpacing, float layerHeight)
        {
            columns = Mathf.Max(1, columns);
            rows = Mathf.Max(1, rows);
            int perLayer = columns * rows;
            int column = index % columns;
            int row = index / columns % rows;
            int layer = index / perLayer;
            return new Vector3((column - (columns - 1) * 0.5f) * columnSpacing, layer * layerHeight, (row - (rows - 1) * 0.5f) * rowSpacing);
        }
    }
}
