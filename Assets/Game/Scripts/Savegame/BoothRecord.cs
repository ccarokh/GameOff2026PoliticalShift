using System;
using Savegames;
using UnityEngine;

namespace PoliticalShift.Savegame
{
    /// <summary>The saved records of the player (version and the best booth visit).</summary>
    [Serializable]
    public class RecordData
    {
        public int Version = BoothRecord.CurrentVersion;

        /// <summary>Most correctly filled votes for the own party in one booth visit that was counted.</summary>
        public int BestBoothVotes;
    }

    /**
     * The booth record: the most correctly filled votes for the own party in one booth visit
     * that counted (left in time) - no matter the streak, wrong or invalid ballots. It is
     * kept in an own slot of the player's profile, not in the campaign, so a new campaign
     * keeps it. Beating it is only celebrated - it brings nothing, so there is nothing to farm.
     */
    public static class BoothRecord
    {
        public const int CurrentVersion = 1;

        /// <summary>The slot of the records (next to the campaign's).</summary>
        public const string FileName = "records";

        private static RecordData s_Data;

        /// <summary>The record so far (0 = none yet).</summary>
        public static int Best => Data.BestBoothVotes;

        private static RecordData Data => s_Data ??= Read();

        /// <summary>
        /// A counted visit with <paramref name="votes"/> correct votes: true (and saved) if it
        /// beats the record; <paramref name="previous"/> is the record before.
        /// </summary>
        public static bool Submit(int votes, out int previous)
        {
            previous = Best;
            if (!Beats(votes, previous))
            {
                return false;
            }

            Data.BestBoothVotes = votes;
            Write(Data);
            return true;
        }

        /// <summary>Does a visit with <paramref name="votes"/> beat <paramref name="best"/>? (Pure rule.)</summary>
        public static bool Beats(int votes, int best) => votes > 0 && votes > best;

        public static string ToJson(RecordData data) => JsonUtility.ToJson(data ?? new RecordData());

        /// <summary>Reads records from <paramref name="json"/>; empty or unknown data gives no record.</summary>
        public static RecordData Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return new RecordData();
            }

            try
            {
                RecordData data = JsonUtility.FromJson<RecordData>(json);
                if (data == null || data.Version < 1 || data.Version > CurrentVersion)
                {
                    return new RecordData();
                }

                data.BestBoothVotes = Mathf.Max(0, data.BestBoothVotes);
                return data;
            }
            catch (Exception)
            {
                return new RecordData();
            }
        }

        private static RecordData Read()
        {
            try
            {
                return Parse(SavegameManager.Instance.LoadGame(FileName));
            }
            catch (Exception)
            {
                // No slot yet, or one that can't be read: no record.
                return new RecordData();
            }
        }

        private static void Write(RecordData data)
        {
            try
            {
                SavegameManager.Instance.SaveGame(ToJson(data), FileName);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{nameof(BoothRecord)}: the record could not be saved: {exception.Message}");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Data = null;
        }
    }
}
