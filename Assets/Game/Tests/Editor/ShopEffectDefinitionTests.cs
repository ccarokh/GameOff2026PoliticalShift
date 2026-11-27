using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Shop;
using UnityEditor;

/**
 * The shop's effects as assets (#3560): one ShopEffectDefinition per ShopEffect id, every item
 * that can be bought points to one, and every item still does what its old enum number said.
 */
public class ShopEffectDefinitionTests
{
    [Test]
    public void EveryId_HasExactlyOneAsset_NamedAfterIt()
    {
        var byId = new Dictionary<string, string>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShopEffectDefinition)))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var definition = AssetDatabase.LoadAssetAtPath<ShopEffectDefinition>(path);
            Assert.IsNotNull(definition, path);
            Assert.IsFalse(string.IsNullOrEmpty(definition.Id), path + " has no id");
            Assert.IsFalse(byId.ContainsKey(definition.Id),
                $"{definition.Id} twice: {path} and {(byId.TryGetValue(definition.Id, out string other) ? other : "")}");
            Assert.AreEqual(definition.Id, definition.name, path + ": the asset is named after its id");
            byId.Add(definition.Id, path);
        }

        List<string> ids = ShopEffectMigration.AllIds();
        CollectionAssert.AllItemsAreUnique(ids);
        foreach (string id in ids)
        {
            Assert.IsTrue(byId.ContainsKey(id), $"no asset for {id} in {ShopEffectMigration.EffectsFolder}");
        }

        foreach (string id in byId.Keys)
        {
            Assert.Contains(id, ids, $"{byId[id]}: {id} is no ShopEffect id - nothing would read it");
        }
    }

    [Test]
    public void EveryItemThatCanBeBought_HasAnEffect()
    {
        foreach ((string path, ShopItem item) in AllItems())
        {
            if (item.ComingSoon)
            {
                continue;
            }

            Assert.IsNotNull(item.Effect, path + " has no effect (run Tools > Political Shift > Migrate Shop Effects)");
            Assert.IsTrue(AssetDatabase.Contains(item.Effect), path + ": its effect is no asset");
        }
    }

    [Test]
    public void EveryItem_DoesWhatItsOldNumberSaid()
    {
        int compared = 0;
        foreach ((string path, ShopItem item) in AllItems())
        {
            int number = new SerializedObject(item).FindProperty("m_Effect").intValue;
            if (number < 0)
            {
                continue;
            }

            Assert.LessOrEqual(number, ShopEffectMigration.HighestLegacyNumber, path + ": a number the old enum never had");
            Assert.AreEqual(ShopEffectMigration.IdOfLegacyNumber(number), item.EffectId,
                $"{path}: old number {number}, the effect asset must say the same");
            compared++;
        }

        Assert.Greater(compared, 0, "the shop items still carry their old number");
    }

    [Test]
    public void LegacyTable_NamesEveryOldEffectOnce()
    {
        List<string> ids = ShopEffectMigration.AllIds();
        var seen = new HashSet<string>();
        Assert.IsNull(ShopEffectMigration.IdOfLegacyNumber(0), "0 was None");
        for (int number = 1; number <= ShopEffectMigration.HighestLegacyNumber; number++)
        {
            string id = ShopEffectMigration.IdOfLegacyNumber(number);
            Assert.IsNotNull(id, "number " + number);
            Assert.Contains(id, ids, "number " + number);
            Assert.IsTrue(seen.Add(id), $"{id} stands for two numbers");
        }

        Assert.IsNull(ShopEffectMigration.IdOfLegacyNumber(-1));
        Assert.IsNull(ShopEffectMigration.IdOfLegacyNumber(ShopEffectMigration.HighestLegacyNumber + 1));
    }

    [Test]
    public void ItemsAreCompared_ById()
    {
        var shop = new ShopState();
        var wallet = new Wallet();
        wallet.Add(10);
        ShopItem item = UnityEngine.ScriptableObject.CreateInstance<ShopItem>();
        try
        {
            var serialized = new SerializedObject(item);
            serialized.FindProperty("m_EffectDefinition").objectReferenceValue = TestShopEffects.Of(ShopEffect.Bat);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(PurchaseResult.Bought, shop.TryBuy(item, wallet));

            Assert.IsTrue(UpgradeEffects.Has(shop, ShopEffect.Bat));
            Assert.IsFalse(UpgradeEffects.Has(shop, ShopEffect.WaterGun));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(item);
        }
    }

    private static List<(string Path, ShopItem Item)> AllItems()
    {
        var items = new List<(string, ShopItem)>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShopItem)))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var item = AssetDatabase.LoadAssetAtPath<ShopItem>(path);
            if (item != null)
            {
                items.Add((path, item));
            }
        }

        Assert.Greater(items.Count, 0, "no shop items found");
        return items;
    }
}
