using System.Linq;
using NUnit.Framework;
using PoliticalShift.Shop;
using UnityEditor;

/**
 * The dart blaster in the upgrade computer (#3550): a weapon for 50 that puts the blaster
 * in slot 4 (ShopEffect.DartBlaster), listed right after the water pistol, from the same
 * election as the other weapons.
 */
public class DartBlasterShopItemTests
{
    private const string ItemPath = "Assets/Config/Shop/Items/DartBlaster.asset";
    private const string CatalogPath = "Assets/Config/Shop/ShopCatalog.asset";

    [Test]
    public void Item_IsAWeaponFor50()
    {
        var item = AssetDatabase.LoadAssetAtPath<ShopItem>(ItemPath);

        Assert.IsNotNull(item);
        Assert.AreEqual(ShopCategory.Weapon, item.Category);
        Assert.AreEqual(ShopEffect.DartBlaster, item.EffectId);
        Assert.AreEqual(50, item.Price);
        Assert.IsFalse(item.ComingSoon);
    }

    [Test]
    public void Catalog_ListsItAfterTheWaterPistol()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
        var item = AssetDatabase.LoadAssetAtPath<ShopItem>(ItemPath);
        var water = AssetDatabase.LoadAssetAtPath<ShopItem>("Assets/Config/Shop/Items/WaterGun.asset");
        var items = catalog.Items.ToList();

        Assert.AreEqual(items.IndexOf(water) + 1, items.IndexOf(item));
    }

    [Test]
    public void AvailableFrom_TheSameElectionAsTheOtherWeapons()
    {
        var item = AssetDatabase.LoadAssetAtPath<ShopItem>(ItemPath);
        var water = AssetDatabase.LoadAssetAtPath<ShopItem>("Assets/Config/Shop/Items/WaterGun.asset");

        Assert.AreEqual(water.AvailableFromElection, item.AvailableFromElection);
    }
}
