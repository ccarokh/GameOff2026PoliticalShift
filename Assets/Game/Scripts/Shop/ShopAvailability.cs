using System.Collections.Generic;
using System.Linq;

namespace PoliticalShift.Shop
{
    /// <summary>Why an item can't be bought (yet), apart from money.</summary>
    public enum ShopLock
    {
        /// <summary>Not locked.</summary>
        None,

        /// <summary>The campaign has not reached the election the item is available from.</summary>
        Election,

        /// <summary>The item that has to be owned first (ShopItem.RequiredItem) is not owned.</summary>
        RequiredItem,
    }

    /**
     * Which items of the shop are unlocked and in which order they are listed. Plain C#
     * so the rules can be tested in EditMode.
     *
     * An item is unlocked when the campaign has reached its election
     * (ShopItem.AvailableFromElection) and its required item, if any, is owned. Coming
     * soon beats everything - that is ShopState.Check's business, not decided here.
     */
    public static class ShopAvailability
    {
        /// <summary>
        /// An election number that unlocks every item - for a finished campaign and for
        /// callers that don't care about the ladder.
        /// </summary>
        public const int AllElections = int.MaxValue;

        /// <summary>
        /// Why item is locked, given the highest election reached (AllElections when the
        /// campaign is completed) and what shop owns; None when it is not.
        /// </summary>
        public static ShopLock LockOf(ShopItem item, ShopState shop, int unlockedElection)
        {
            if (item == null)
            {
                return ShopLock.None;
            }

            if (item.AvailableFromElection > unlockedElection)
            {
                return ShopLock.Election;
            }

            ShopItem required = item.RequiredItem;
            if (required != null && required != item && (shop == null || shop.CountOf(required) <= 0))
            {
                return ShopLock.RequiredItem;
            }

            return ShopLock.None;
        }

        /// <summary>
        /// The items in the order of the shop list: those that can be bought now (money
        /// aside) in catalog order, then owned one-time items, then locked ones by election,
        /// then coming soon. Catalog order is kept within a group. Null entries are dropped.
        /// </summary>
        public static List<ShopItem> Sorted(IEnumerable<ShopItem> items, ShopState shop, int unlockedElection)
        {
            return items
                .Where(item => item != null)
                .Select((item, index) => (item, index))
                .OrderBy(entry => Group(entry.item, shop, unlockedElection))
                .ThenBy(entry => ElectionOrder(entry.item, shop, unlockedElection))
                .ThenBy(entry => entry.index)
                .Select(entry => entry.item)
                .ToList();
        }

        private static int Group(ShopItem item, ShopState shop, int unlockedElection)
        {
            if (item.ComingSoon)
            {
                return 3;
            }

            if (shop != null && shop.IsOwned(item))
            {
                return 1;
            }

            return LockOf(item, shop, unlockedElection) == ShopLock.None ? 0 : 2;
        }

        /// <summary>Within the locked group the earlier election comes first; the other groups keep the catalog order.</summary>
        private static int ElectionOrder(ShopItem item, ShopState shop, int unlockedElection)
        {
            return Group(item, shop, unlockedElection) == 2 ? item.AvailableFromElection : 0;
        }

        /// <summary>
        /// The first row of the window of a list that shows <paramref name="visible"/> of its
        /// <paramref name="count"/> rows: never before the first, never past the last full window.
        /// </summary>
        public static int ClampFirstRow(int first, int count, int visible)
        {
            int last = System.Math.Max(0, count - System.Math.Max(1, visible));
            return System.Math.Min(System.Math.Max(0, first), last);
        }

        /// <summary>
        /// How many rows of <paramref name="newHeight"/> fit where <paramref name="visible"/> rows of
        /// <paramref name="oldHeight"/> stood, <paramref name="spacing"/> between them (#3699) - at least one,
        /// never more than before.
        /// </summary>
        public static int RowsThatFit(int visible, float oldHeight, float newHeight, float spacing)
        {
            if (visible < 1 || oldHeight <= 0f || newHeight <= oldHeight)
            {
                return visible;
            }

            float room = visible * oldHeight + (visible - 1) * spacing;
            int fit = (int)System.Math.Floor((room + spacing) / (newHeight + spacing) + 0.0001f);
            return System.Math.Max(1, System.Math.Min(visible, fit));
        }
    }
}
