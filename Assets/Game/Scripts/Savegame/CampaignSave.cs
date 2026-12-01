using System;
using System.Collections.Generic;
using PoliticalShift.EndScreen;
using PoliticalShift.Shop;
using Savegames;
using UnityEngine;

namespace PoliticalShift.Savegame
{
    /// <summary>One kind of shop item the player owns: its asset name in the ShopCatalog and how many.</summary>
    [Serializable]
    public class SavedItem
    {
        public string Id = string.Empty;
        public int Count;
    }

    /// <summary>The saved campaign as it goes into the JSON.</summary>
    [Serializable]
    public class CampaignSaveData
    {
        public int Version;
        public string Party = string.Empty;

        /// <summary>The outcome of every finished day (ElectionOutcome names), day 1 first.</summary>
        public string[] Results = new string[0];

        /// <summary>The balance the next day starts with.</summary>
        public int Money;

        public SavedItem[] Items = new SavedItem[0];

        /// <summary>The election the campaign goes on with (1-based). 0 in a savegame from before the ladder (#3520).</summary>
        public int Election;

        /// <summary>The highest election the campaign ever reached - what the election select offers.</summary>
        public int HighestElection;

        /// <summary>What the campaign has done to the opponent's head start so far.</summary>
        public int HeadStartAdjustment;

        /// <summary>The last election of the ladder was won: the campaign is through.</summary>
        public bool Completed;

        /// <summary>The drawn order of the duels (#3512, indices into the GameSettings list). Empty in a savegame from before the duels.</summary>
        public int[] DuelOrder = new int[0];

        /// <summary>The side the player rigs each duel of the order for (Party as a number).</summary>
        public int[] DuelTargets = new int[0];

        /// <summary>The place in the order of the last finished day; -1 without duels.</summary>
        public int DuelPosition = -1;

        /// <summary>Sheets left in the ballot printer's tray (#3631); 0 in a savegame from before the printer.</summary>
        public int PrinterTray;

        /// <summary>Ready-made ballots in the player's pockets (#3631); 0 in a savegame from before the printer.</summary>
        public int Pocket;

        /// <summary>An egg in the player's pocket (#3660); false in a savegame from before the delivery.</summary>
        public bool EggInPocket;

        /// <summary>The player's character from the editor (#3666); not Made in a savegame from before it.</summary>
        public PlayerCharacter Character = new();

        /// <summary>The day the campaign goes on with: the one after the last finished day.</summary>
        public int NextDay => (Results != null ? Results.Length : 0) + 1;

        /// <summary>The election the campaign goes on with; a savegame from before the ladder starts over at election 1.</summary>
        public int NextElection => Election > 0 ? Election : 1;

        /// <summary>The highest election reached, at least the one it goes on with.</summary>
        public int HighestOrNext => Math.Max(NextElection, HighestElection);
    }

    /**
     * The campaign savegame (#3487): one slot, written after every end screen - so it
     * always holds the start of the next day - and read by "Continue" in the main menu.
     * What is kept: the player's party, the outcome of every finished day, the money and
     * the shop items owned (by their asset name in the ShopCatalog, the stable id of an
     * item), the drawn order of the duels with the place in it (#3512) and the ready-made
     * ballots in the printer's tray and the pockets (#3631). Never in the
     * middle of an election. A savegame from before the duels has no order; it draws a new one.
     *
     * The JSON carries a version; a broken savegame, one of another version or one that
     * does not make sense (no finished day, unknown party) counts as none - it is ignored,
     * nothing throws.
     *
     * Storage goes through the Savegame component (SavegameManager): an encrypted file in
     * Application.persistentDataPath on desktop, the PlayerPrefs in WebGL, both written
     * at once.
     */
    public static class CampaignSave
    {
        public const int CurrentVersion = 1;

        /// <summary>The name of the slot for the SavegameManager.</summary>
        public const string FileName = "campaign";

        #region Data

        /// <summary>
        /// The savegame of <paramref name="campaign"/> as its last day ended: its days, its
        /// place on the election ladder (#3520), the money and the purchases.
        /// </summary>
        public static CampaignSaveData Create(Party party, CampaignState campaign, int money,
            IReadOnlyDictionary<ShopItem, int> items)
        {
            CampaignSaveData data = Create(party, campaign != null ? campaign.Results : null, money, items);
            if (campaign != null)
            {
                data.Election = campaign.Election;
                data.HighestElection = campaign.HighestElection;
                data.HeadStartAdjustment = campaign.HeadStartAdjustment;
                data.Completed = campaign.Completed;

                var order = new List<int>(campaign.Duels.Order);
                var targets = new List<int>();
                foreach (Party target in campaign.Duels.Targets)
                {
                    targets.Add((int)target);
                }

                data.DuelOrder = order.ToArray();
                data.DuelTargets = targets.ToArray();
                data.DuelPosition = campaign.Duels.Position;
            }

            return data;
        }

        /// <summary>The savegame of a campaign whose last day ended with <paramref name="results"/>, at election 1.</summary>
        public static CampaignSaveData Create(Party party, IReadOnlyList<ElectionOutcome> results, int money,
            IReadOnlyDictionary<ShopItem, int> items)
        {
            var data = new CampaignSaveData
            {
                Version = CurrentVersion,
                Party = party.ToString(),
                Money = money,
                Election = 1,
                HighestElection = 1,
            };

            var resultNames = new List<string>();
            if (results != null)
            {
                foreach (ElectionOutcome outcome in results)
                {
                    resultNames.Add(outcome.ToString());
                }
            }

            data.Results = resultNames.ToArray();

            var saved = new List<SavedItem>();
            if (items != null)
            {
                foreach (KeyValuePair<ShopItem, int> pair in items)
                {
                    if (pair.Key != null && pair.Value > 0)
                    {
                        saved.Add(new SavedItem { Id = pair.Key.name, Count = pair.Value });
                    }
                }
            }

            data.Items = saved.ToArray();
            return data;
        }

        public static string ToJson(CampaignSaveData data)
        {
            return JsonUtility.ToJson(data);
        }

        /// <summary>
        /// Reads a savegame. False - and nothing - for null, broken JSON, another version,
        /// an unknown party or result, or one without a finished day.
        /// </summary>
        public static bool TryParse(string json, out CampaignSaveData data, out Party party, out List<ElectionOutcome> results)
        {
            data = null;
            party = default;
            results = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            CampaignSaveData parsed;
            try
            {
                // The encrypted service pads with zero bytes.
                parsed = JsonUtility.FromJson<CampaignSaveData>(json.TrimEnd('\0', ' ', '\r', '\n', '\t'));
            }
            catch (Exception)
            {
                return false;
            }

            if (parsed == null || parsed.Version != CurrentVersion || parsed.Results == null || parsed.Results.Length == 0)
            {
                return false;
            }

            if (!Enum.TryParse(parsed.Party, out party) || !Enum.IsDefined(typeof(Party), party))
            {
                return false;
            }

            var outcomes = new List<ElectionOutcome>();
            foreach (string name in parsed.Results)
            {
                if (!Enum.TryParse(name, out ElectionOutcome outcome) || !Enum.IsDefined(typeof(ElectionOutcome), outcome))
                {
                    return false;
                }

                outcomes.Add(outcome);
            }

            data = parsed;
            results = outcomes;
            return true;
        }

        /// <summary>
        /// The saved items as items of <paramref name="catalog"/>. An item the catalog does not
        /// have (any more) is left out.
        /// </summary>
        public static Dictionary<ShopItem, int> ResolveItems(CampaignSaveData data, IEnumerable<ShopItem> catalog)
        {
            var owned = new Dictionary<ShopItem, int>();
            if (data == null || data.Items == null || catalog == null)
            {
                return owned;
            }

            var byId = new Dictionary<string, ShopItem>();
            foreach (ShopItem item in catalog)
            {
                if (item != null && !byId.ContainsKey(item.name))
                {
                    byId.Add(item.name, item);
                }
            }

            foreach (SavedItem saved in data.Items)
            {
                if (saved != null && saved.Count > 0 && byId.TryGetValue(saved.Id ?? string.Empty, out ShopItem item))
                {
                    owned[item] = saved.Count;
                }
            }

            return owned;
        }

        #endregion

        #region Storage

        /// <summary>Writes the slot (at once - also in WebGL). False if it could not be written.</summary>
        public static bool Write(CampaignSaveData data)
        {
            try
            {
                SavegameManager.Instance.SaveGame(ToJson(data), FileName);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"{nameof(CampaignSave)}: the campaign could not be saved: {exception.Message}");
                return false;
            }
        }

        /// <summary>Reads the slot. False if there is none or it can't be used (see TryParse).</summary>
        public static bool TryRead(out CampaignSaveData data, out Party party, out List<ElectionOutcome> results)
        {
            string json = null;
            try
            {
                json = SavegameManager.Instance.LoadGame(FileName);
            }
            catch (Exception)
            {
                // No file (plain text service) or one that can't be decrypted: no savegame.
            }

            return TryParse(json, out data, out party, out results);
        }

        /// <summary>Empties the slot (a new campaign). Nothing happens if there is none.</summary>
        public static void Delete()
        {
            try
            {
                SavegameManager.Instance.DeleteGame(FileName);
            }
            catch (Exception)
            {
                // Nothing to delete.
            }
        }

        #endregion
    }
}
