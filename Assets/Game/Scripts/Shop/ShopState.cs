using System;
using System.Collections.Generic;

namespace PoliticalShift.Shop
{
    public enum PurchaseResult
    {
        Bought,

        /// <summary>The balance is too low for the price, or the player is in debt.</summary>
        NotEnoughMoney,

        /// <summary>A one-time item that was bought already.</summary>
        AlreadyOwned,

        /// <summary>Listed as coming soon - not for sale yet.</summary>
        ComingSoon,

        /// <summary>Not unlocked yet: the campaign has not reached the item's election, or the item it requires is not owned (see ShopAvailability).</summary>
        Locked,

        /// <summary>No item, or no wallet to pay with.</summary>
        Invalid,
    }

    /**
     * The buying side of the shop: pays with the wallet and remembers what was bought
     * how often. Purchased is the hook for the effects - upgrades react to it (and read Owned when a day starts), objects
     * will be delivered from it (building system). Nothing here knows what an item does.
     *
     * Plain C# state, owned by the GameManager (GameManager.Instance.Shop). It is kept
     * from day to day of a campaign (#3485) and only starts empty with a new one.
     */
    public class ShopState
    {
        private readonly Dictionary<ShopItem, int> m_Bought = new();

        /// <summary>An item was bought: the item and how often it is owned now.</summary>
        public event Action<ShopItem, int> Purchased;

        /// <summary>Raised when what was bought changes (a purchase or the reset).</summary>
        public event Action Changed;

        #region Public Methods

        /// <summary>How often item was bought in this campaign.</summary>
        public int CountOf(ShopItem item)
        {
            return item != null && m_Bought.TryGetValue(item, out int count) ? count : 0;
        }

        /// <summary>A one-time item that was bought already.</summary>
        public bool IsOwned(ShopItem item)
        {
            return item != null && !item.Repeatable && CountOf(item) > 0;
        }

        /// <summary>
        /// What TryBuy would answer now - without buying. unlockedElection is the highest
        /// election of the campaign reached (ShopAvailability.AllElections: no limit).
        /// </summary>
        public PurchaseResult Check(ShopItem item, Wallet wallet, int unlockedElection = ShopAvailability.AllElections)
        {
            if (item == null || wallet == null)
            {
                return PurchaseResult.Invalid;
            }

            if (item.ComingSoon)
            {
                return PurchaseResult.ComingSoon;
            }

            if (IsOwned(item))
            {
                return PurchaseResult.AlreadyOwned;
            }

            if (ShopAvailability.LockOf(item, this, unlockedElection) != ShopLock.None)
            {
                return PurchaseResult.Locked;
            }

            // TrySpend never pays an amount of 0; a free item only needs no debt.
            bool affordable = item.Price > 0 ? wallet.Balance >= item.Price : wallet.Balance >= 0;
            return affordable ? PurchaseResult.Bought : PurchaseResult.NotEnoughMoney;
        }

        /// <summary>
        /// Buys item with money from wallet if it can be bought (see Check), and says how
        /// it went. Only a purchase changes anything. A locked item is not sold (see Check).
        /// </summary>
        public PurchaseResult TryBuy(ShopItem item, Wallet wallet, int unlockedElection = ShopAvailability.AllElections)
        {
            PurchaseResult result = Check(item, wallet, unlockedElection);
            if (result != PurchaseResult.Bought)
            {
                return result;
            }

            if (item.Price > 0 && !wallet.TrySpend(item.Price))
            {
                return PurchaseResult.NotEnoughMoney;
            }

            // A pack adds all its units (3 eggs, #3567); a plain item counts one more purchase.
            int count = CountOf(item) + item.UnitsPerPurchase;
            m_Bought[item] = count;

            Purchased?.Invoke(item, count);
            Changed?.Invoke();
            return PurchaseResult.Bought;
        }

        /// <summary>
        /// Uses up one unit of a supply (an egg, #3567): what is owned goes down by one, and is
        /// gone at 0. False if there is none left. Snapshot and Restore carry what is left, so a
        /// repeated day gives back what it used.
        /// </summary>
        public bool TryConsume(ShopItem item)
        {
            int count = CountOf(item);
            if (count <= 0)
            {
                return false;
            }

            if (count == 1)
            {
                m_Bought.Remove(item);
            }
            else
            {
                m_Bought[item] = count - 1;
            }

            Changed?.Invoke();
            return true;
        }

        /// <summary>Everything bought so far and how often (item, count).</summary>
        public IReadOnlyDictionary<ShopItem, int> Owned => m_Bought;

        /// <summary>A copy of what is owned now - for Restore (restarting a day of the campaign).</summary>
        public Dictionary<ShopItem, int> Snapshot()
        {
            return new Dictionary<ShopItem, int>(m_Bought);
        }

        /// <summary>
        /// Owns exactly what snapshot lists (a Snapshot taken earlier). Raises no Purchased -
        /// nothing is bought, effects read Owned at the start of a day.
        /// </summary>
        public void Restore(IReadOnlyDictionary<ShopItem, int> snapshot)
        {
            m_Bought.Clear();
            if (snapshot != null)
            {
                foreach (KeyValuePair<ShopItem, int> pair in snapshot)
                {
                    if (pair.Key != null && pair.Value > 0)
                    {
                        m_Bought[pair.Key] = pair.Value;
                    }
                }
            }

            Changed?.Invoke();
        }

        /// <summary>Nothing bought - the start of a new campaign.</summary>
        public void Reset()
        {
            if (m_Bought.Count == 0)
            {
                return;
            }

            m_Bought.Clear();
            Changed?.Invoke();
        }

        #endregion
    }
}
