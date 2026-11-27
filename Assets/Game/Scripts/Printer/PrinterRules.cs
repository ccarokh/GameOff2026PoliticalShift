using System;
using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Printing
{
    /// <summary>One level of the ballot printer (#3631): how fast it prints and how much its tray holds.</summary>
    [Serializable]
    public struct PrinterLevel
    {
        [Tooltip("Sheets printed per game hour while the clock runs.")]
        [Min(0f)]
        public float SheetsPerHour;

        [Tooltip("Sheets the tray holds - once it is full the printer stands still until the player takes them.")]
        [Min(1)]
        public int TrayCapacity;

        public PrinterLevel(float sheetsPerHour, int trayCapacity)
        {
            SheetsPerHour = sheetsPerHour;
            TrayCapacity = trayCapacity;
        }
    }

    /**
     * The numbers of the ballot printer and the pockets (#3631), read from GameSettings (the
     * balancing values) and the shop (which level is owned):
     *
     * - level 0 = no printer; level 1 = 2 sheets a game hour, a tray of 5; level 2 = twice as fast,
     *   a tray of 10. Either way a full tray stands still after 2.5 game hours (75 s);
     * - the pockets hold 3 without an upgrade, Deep Pockets I 6, II 10 - the item's value is the
     *   new size, the biggest one owned wins;
     * - a full tray beeps every 5 real seconds.
     *
     * Plain C#, tested in PrinterRulesTests.
     */
    public static class PrinterRules
    {
        /// <summary>Sheets the player carries without Deep Pockets.</summary>
        public const int DefaultPocket = 3;

        /// <summary>Real seconds between two beeps of a full printer.</summary>
        public const float DefaultBeepSeconds = 5f;

        /// <summary>Level I and II as the user set them (2026-11-28): 2 an hour into 5, then twice as fast into 10.</summary>
        public static PrinterLevel[] DefaultLevels()
        {
            return new[] { new PrinterLevel(2f, 5), new PrinterLevel(4f, 10) };
        }

        /// <summary>
        /// The values of <paramref name="level"/> (1-based) out of <paramref name="levels"/>: a level above
        /// the list is its last entry. Level 0 or no list: nothing printed, an empty tray of 0.
        /// </summary>
        public static PrinterLevel Level(IReadOnlyList<PrinterLevel> levels, int level)
        {
            if (level <= 0 || levels == null || levels.Count == 0)
            {
                return new PrinterLevel(0f, 0);
            }

            return levels[Mathf.Min(level, levels.Count) - 1];
        }

        /// <summary>Game hours from an empty tray to a full one at <paramref name="level"/>; infinity without a printer.</summary>
        public static float HoursToFill(PrinterLevel level)
        {
            return level.SheetsPerHour > 0f ? level.TrayCapacity / level.SheetsPerHour : float.PositiveInfinity;
        }

        /// <summary>
        /// Whether a full printer beeps this frame: every <paramref name="interval"/> seconds of
        /// <paramref name="timer"/> (counted by the caller, only while the game is not paused). Resets
        /// the timer as it beeps; an empty tray keeps it at 0, so the first beep comes
        /// <paramref name="interval"/> after it filled.
        /// </summary>
        public static bool Beep(bool full, ref float timer, float deltaSeconds, float interval)
        {
            if (!full)
            {
                timer = 0f;
                return false;
            }

            timer += Mathf.Max(0f, deltaSeconds);
            if (timer < Mathf.Max(0.1f, interval))
            {
                return false;
            }

            timer = 0f;
            return true;
        }
    }
}
