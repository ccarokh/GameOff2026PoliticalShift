using System.Linq;
using NUnit.Framework;
using PoliticalShift.Shop;
using UnityEditor;

/**
 * The water pistol in the upgrade computer (#3548): a weapon for 25 that puts the pistol in
 * its slot (ShopEffect.WaterGun), in the catalog in place of the old "more weapons - coming
 * soon" row.
 */
public class WaterGunShopItemTests
{
    private const string ItemPath = "Assets/Config/Shop/Items/WaterGun.asset";
    private const string CatalogPath = "Assets/Config/Shop/ShopCatalog.asset";

    [Test]
    public void Item_IsAWeaponFor25()
    {
        var item = AssetDatabase.LoadAssetAtPath<ShopItem>(ItemPath);

        Assert.IsNotNull(item);
        Assert.AreEqual(ShopCategory.Weapon, item.Category);
        Assert.AreEqual(ShopEffect.WaterGun, item.EffectId);
        Assert.AreEqual(25, item.Price);
        Assert.IsFalse(item.ComingSoon);
    }

    [Test]
    public void Catalog_ListsIt_AndNoWeaponIsComingSoon()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
        var item = AssetDatabase.LoadAssetAtPath<ShopItem>(ItemPath);

        Assert.That(catalog.Items, Does.Contain(item));
        Assert.IsFalse(catalog.Items.Any(i => i != null && i.Category == ShopCategory.Weapon && i.ComingSoon));
    }
}
