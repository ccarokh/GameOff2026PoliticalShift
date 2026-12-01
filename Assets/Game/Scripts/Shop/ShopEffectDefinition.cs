using UnityEngine;

namespace PoliticalShift.Shop
{
    /**
     * One thing owning a shop item can do (#3560): an asset per id of ShopEffect, under
     * Assets/Config/Shop/Effects. A ShopItem points to its effect by reference, the game asks
     * for the id (UpgradeEffects.Has(shop, ShopEffect.Bat)). Neither is a number, so no merge
     * can make an item silently do something else.
     */
    [CreateAssetMenu(fileName = "ShopEffect", menuName = "Political Shift/Shop Effect")]
    public class ShopEffectDefinition : ScriptableObject
    {
        [Tooltip("The id the game asks for: one of the names in ShopEffect, the same as the asset's name. Never change it - code finds the effect by it.")]
        [SerializeField]
        private string m_Id = string.Empty;

        public string Id => m_Id;
    }
}
