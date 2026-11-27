using System;
using System.Collections.Generic;
using Savegames;
using UnityEngine;

namespace PoliticalShift.Savegame
{
    /// <summary>The saved list of the info cards the player has seen.</summary>
    [Serializable]
    public class SeenCardsData
    {
        public int Version = SeenCards.CurrentVersion;

        /// <summary>The keys of the cards (or other one-time hints) that were shown.</summary>
        public List<string> Keys = new();
    }

    /**
     * Which info cards (tutorial cards, one-time hints) the player has seen already, by a string
     * key. It is kept in an own slot of the player's profile, not in the campaign, so a new
     * level, day or campaign does not bring the cards back - they show once per player.
     *
     * Use: if (!SeenCards.IsSeen(SeenCards.Booth)) { show the card; SeenCards.MarkSeen(SeenCards.Booth); }
     * Any other string works as a key, e.g. for a new card.
     */
    public static class SeenCards
    {
        public const int CurrentVersion = 1;

        /// <summary>The slot of the seen cards (next to the campaign's).</summary>
        public const string FileName = "seencards";

        public const string Booth = "card_booth";
        public const string CountingNight = "card_counting_night";
        public const string CountingTable = "card_counting_table";

        private static SeenCardsData s_Data;

        /// <summary>Raised after ClearAll: a HUD that remembered a card for the level forgets it too.</summary>
        public static event Action Cleared;

        /// <summary>Was any card shown at all? (Nothing to forget while this is false.)</summary>
        public static bool HasAny => Data.Keys.Count > 0;

        /// <summary>Was the card with <paramref name="key"/> shown to the player before?</summary>
        public static bool IsSeen(string key) => IsIn(Data, key);

        /// <summary>The card with <paramref name="key"/> was shown: remembered for good (saved at once).</summary>
        public static void MarkSeen(string key)
        {
            if (Add(Data, key))
            {
                Write(Data);
            }
        }

        /// <summary>
        /// Forgets every card: from now on each one opens again, the first time its situation
        /// comes up. Saved at once, and Cleared tells the HUDs of the running level.
        /// </summary>
        public static void ClearAll()
        {
            if (!Clear(Data))
            {
                return;
            }

            Write(Data);
            Cleared?.Invoke();
        }

        /// <summary>Is <paramref name="key"/> in <paramref name="data"/>? (Pure rule.)</summary>
        public static bool IsIn(SeenCardsData data, string key)
        {
            return data != null && !string.IsNullOrEmpty(key) && data.Keys.Contains(key);
        }

        /// <summary>Adds <paramref name="key"/> to <paramref name="data"/>; false if it was in already or empty. (Pure rule.)</summary>
        public static bool Add(SeenCardsData data, string key)
        {
            if (data == null || string.IsNullOrEmpty(key) || data.Keys.Contains(key))
            {
                return false;
            }

            data.Keys.Add(key);
            return true;
        }

        /// <summary>Empties <paramref name="data"/>; false if there was nothing in it. (Pure rule.)</summary>
        public static bool Clear(SeenCardsData data)
        {
            if (data == null || data.Keys == null || data.Keys.Count == 0)
            {
                return false;
            }

            data.Keys.Clear();
            return true;
        }

        public static string ToJson(SeenCardsData data) => JsonUtility.ToJson(data ?? new SeenCardsData());

        /// <summary>Reads the seen cards from <paramref name="json"/>; empty or unknown data gives none.</summary>
        public static SeenCardsData Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return new SeenCardsData();
            }

            try
            {
                SeenCardsData data = JsonUtility.FromJson<SeenCardsData>(json);
                if (data == null || data.Version < 1 || data.Version > CurrentVersion)
                {
                    return new SeenCardsData();
                }

                data.Keys ??= new List<string>();
                return data;
            }
            catch (Exception)
            {
                return new SeenCardsData();
            }
        }

        private static SeenCardsData Data => s_Data ??= Read();

        private static SeenCardsData Read()
        {
            try
            {
                return Parse(SavegameManager.Instance.LoadGame(FileName));
            }
            catch (Exception)
            {
                // No slot yet, or one that can't be read: nothing seen.
                return new SeenCardsData();
            }
        }

        private static void Write(SeenCardsData data)
        {
            try
            {
                SavegameManager.Instance.SaveGame(ToJson(data), FileName);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{nameof(SeenCards)}: the seen cards could not be saved: {exception.Message}");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Data = null;
            Cleared = null;
        }
    }
}
