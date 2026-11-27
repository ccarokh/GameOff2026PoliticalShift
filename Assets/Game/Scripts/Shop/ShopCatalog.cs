using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Shop
{
    /**
     * What the upgrade computer sells: a list of ShopItem assets, shown in this order
     * (grouped by kind). Adding an entry = creating a ShopItem asset and dragging it
     * into the list.
     */
    [CreateAssetMenu(fileName = "ShopCatalog", menuName = "Political Shift/Shop Catalog")]
    public class ShopCatalog : ScriptableObject
    {
        [SerializeField]
        private List<ShopItem> m_Items = new();

        public IReadOnlyList<ShopItem> Items => m_Items;
    }
}
