using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.EndScreen;
using PoliticalShift.GuardRoom;
using PoliticalShift.Savegame;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * #3660: the eggs are delivered to the management office. Bought at the upgrade computer they
 * stand in a carton on the pallet by the roller door; one at a time goes into the pocket - a
 * second one is refused with a hint - and stays there whatever the player does, until the
 * microwave takes it. Without an egg in the pocket the microwave sends the player to fetch one.
 * Carton and pocket are kept like the ballots: savegame, restarted day, new campaign.
 */
public class EggDeliveryTests
{
    private const string RoomPath = "Assets/Game/Prefabs/Rooms/Room_Management.prefab";

    private static ShopItem EggPack()
    {
        var item = ScriptableObject.CreateInstance<ShopItem>();
        var so = new SerializedObject(item);
        so.FindProperty("m_Price").intValue = 40;
        so.FindProperty("m_EffectDefinition").objectReferenceValue = TestShopEffects.Of(ShopEffect.Eggs);
        so.FindProperty("m_Repeatable").boolValue = true;
        so.FindProperty("m_UnitsPerPurchase").intValue = 3;
        so.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    [Test]
    public void Take_OneAtATime_FromACartonWithEggs()
    {
        Assert.AreEqual(EggTake.Ok, EggRules.CanTake(3, false));
        Assert.AreEqual(EggTake.PocketFull, EggRules.CanTake(3, true), "a second egg: refused");
        Assert.AreEqual(EggTake.NoneLeft, EggRules.CanTake(0, false), "nothing bought, or all used");
        Assert.AreEqual(EggTake.PocketFull, EggRules.CanTake(0, true));
        Assert.AreEqual(1, EggRules.PocketSize);
    }

    [Test]
    public void TheCarton_StandsThereWhileThereAreEggs_ADozenInItsCups()
    {
        Assert.IsFalse(EggRules.CartonShown(0));
        Assert.IsTrue(EggRules.CartonShown(1));
        Assert.AreEqual(0, EggRules.EggsShown(-1));
        Assert.AreEqual(3, EggRules.EggsShown(3));
        Assert.AreEqual(12, EggRules.EggsShown(12));
        Assert.AreEqual(12, EggRules.EggsShown(15), "more than a dozen: the carton shows a dozen");
    }

    [Test]
    public void TheMicrowave_SendsThePlayerForAnEgg_OnlyIfThereAreSome()
    {
        Assert.IsTrue(EggRules.AsksForEgg(false, 2), "none in the pocket, some in the carton");
        Assert.IsFalse(EggRules.AsksForEgg(true, 2), "one in the pocket: it goes in");
        Assert.IsFalse(EggRules.AsksForEgg(false, 0), "none bought: it is only a microwave");

        // Busy and NotNow stay as they were, now for the egg in the pocket.
        Assert.AreEqual(MicrowaveBlock.None, MicrowaveRules.BlockOf(1, MicrowaveState.Idle, true));
        Assert.AreEqual(MicrowaveBlock.NoEggs, MicrowaveRules.BlockOf(0, MicrowaveState.Idle, true));
        Assert.AreEqual(MicrowaveBlock.Busy, MicrowaveRules.BlockOf(1, MicrowaveState.Popped, true));
        Assert.AreEqual(MicrowaveBlock.NotNow, MicrowaveRules.BlockOf(1, MicrowaveState.Idle, false));

        // What it says without an egg in the pocket: why none could go in anyway comes first.
        Assert.AreEqual(MicrowaveBlock.NoEggs, MicrowaveRules.ReasonOf(false, 2, MicrowaveState.Idle, true), "ready for one: fetch it");
        Assert.AreEqual(MicrowaveBlock.Busy, MicrowaveRules.ReasonOf(false, 2, MicrowaveState.Cooking, true), "it cooks: not now, not 'fetch one'");
        Assert.AreEqual(MicrowaveBlock.Busy, MicrowaveRules.ReasonOf(false, 2, MicrowaveState.Popped, true));
        Assert.AreEqual(MicrowaveBlock.NotNow, MicrowaveRules.ReasonOf(false, 2, MicrowaveState.Idle, false), "at night");
        Assert.AreEqual(MicrowaveBlock.NoEggs, MicrowaveRules.ReasonOf(false, 0, MicrowaveState.Cooking, true), "none bought: silent as before");
        Assert.AreEqual(MicrowaveBlock.None, MicrowaveRules.ReasonOf(true, 0, MicrowaveState.Idle, true), "the last egg in the pocket goes in");
        Assert.AreEqual(MicrowaveBlock.Busy, MicrowaveRules.ReasonOf(true, 2, MicrowaveState.Popped, true));
    }

    [Test]
    public void APackOfThree_GoesThroughThePocket_OneByOne()
    {
        ShopItem pack = EggPack();
        var shop = new ShopState();
        var wallet = new Wallet();
        wallet.Add(100);
        var pocket = new EggPocket();

        Assert.IsFalse(pocket.TryTake(shop), "no carton before the purchase");
        Assert.AreEqual(PurchaseResult.Bought, shop.TryBuy(pack, wallet));
        Assert.AreEqual(3, UpgradeEffects.Eggs(shop), "the carton holds 3");

        Assert.IsTrue(pocket.TryTake(shop));
        Assert.IsTrue(pocket.HasEgg);
        Assert.AreEqual(2, UpgradeEffects.Eggs(shop));
        Assert.IsFalse(pocket.TryTake(shop), "a second egg is refused");
        Assert.AreEqual(2, UpgradeEffects.Eggs(shop), "and stays in the carton");

        Assert.IsTrue(pocket.TryUse(), "the microwave takes it");
        Assert.IsFalse(pocket.HasEgg, "the pocket is empty after");
        Assert.IsFalse(pocket.TryUse(), "no second one from an empty pocket");

        Assert.IsTrue(pocket.TryTake(shop));
        Assert.IsTrue(pocket.TryUse());
        Assert.IsTrue(pocket.TryTake(shop));
        Assert.AreEqual(0, UpgradeEffects.Eggs(shop), "the carton is empty");
        Assert.IsTrue(pocket.HasEgg, "the last egg is in the pocket");
        Assert.IsFalse(shop.IsOwned(pack));
        Object.DestroyImmediate(pack);
    }

    [Test]
    public void OnlyTheCartonAndTheMicrowave_MoveTheEgg_NotTheWeaponTheBoothOrTheTable()
    {
        // The egg stays in the pocket whatever else the player does: only the carton puts it in,
        // only the microwave takes it out; the GameManager keeps it across days.
        var allowed = new Dictionary<string, string[]>
        {
            { "Egg.TryTake(", new[] { "EggCarton.cs" } },
            { "Egg.TryUse(", new[] { "Microwave.cs" } },
            { "Egg.Restore(", new[] { "GameManager.cs" } },
            { "Egg.Reset(", new[] { "GameManager.cs" } },
        };

        var problems = new List<string>();
        foreach (string file in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Tests/"))
                continue;

            string text = File.ReadAllText(file);
            foreach (KeyValuePair<string, string[]> call in allowed)
            {
                if (text.Contains(call.Key) && !call.Value.Contains(Path.GetFileName(file)))
                    problems.Add($"{file} calls {call.Key}");
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
        StringAssert.Contains("manager.Egg.TryUse()", File.ReadAllText("Assets/Game/Scripts/GuardRoom/Microwave.cs"), "the microwave uses the egg from the pocket");
        StringAssert.DoesNotContain("TryUseEgg", File.ReadAllText("Assets/Game/Scripts/GuardRoom/Microwave.cs"), "not straight from the carton");
    }

    [Test]
    public void TheEggInThePocket_IsSaved_AnOldSavegameHasNone()
    {
        CampaignSaveData data = CampaignSave.Create(Party.Red, new[] { ElectionOutcome.Won }, 50, null);
        data.EggInPocket = true;
        Assert.IsTrue(CampaignSave.TryParse(CampaignSave.ToJson(data), out CampaignSaveData read, out _, out _));
        Assert.IsTrue(read.EggInPocket);

        data.EggInPocket = false;
        string json = CampaignSave.ToJson(data);
        StringAssert.Contains(",\"EggInPocket\":false", json);
        Assert.IsTrue(CampaignSave.TryParse(json.Replace(",\"EggInPocket\":false", string.Empty), out read, out _, out _));
        Assert.IsFalse(read.EggInPocket, "a savegame from before the delivery");
    }

    [Test]
    public void ARestartedDay_GivesBackTheEggItStartedWith_ANewCampaignNone()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.MarkDayStartEgg(true);
        Assert.IsTrue(campaign.DayStartEgg);

        var pocket = new EggPocket();
        pocket.Restore(campaign.DayStartEgg);
        Assert.IsTrue(pocket.HasEgg);
        pocket.TryUse();
        pocket.Restore(campaign.DayStartEgg);
        Assert.IsTrue(pocket.HasEgg, "the day starts over with its egg");

        campaign.Begin();
        Assert.IsFalse(campaign.DayStartEgg, "a new campaign starts without one");
        pocket.Reset();
        Assert.IsFalse(pocket.HasEgg);
    }

    [Test]
    public void TheCarton_StandsOnThePalletInTheManagementOffice()
    {
        var room = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath);
        Transform pallet = room.transform.Find("Interactables/DeliveryPallet");
        Assert.IsNotNull(pallet, "the delivery pallet");
        EggCarton carton = pallet.GetComponentInChildren<EggCarton>(true);
        Assert.IsNotNull(carton, "the egg carton on it");

        Bounds top = new Bounds(pallet.position, Vector3.zero);
        foreach (Renderer r in pallet.GetComponentsInChildren<Renderer>(true))
            top.Encapsulate(r.bounds);
        Vector3 at = carton.transform.position;
        Assert.AreEqual(top.max.y, at.y, 0.01f, "on the top of the pallet");
        Assert.IsTrue(at.x > top.min.x + 0.2f && at.x < top.max.x - 0.2f && at.z > top.min.z + 0.2f && at.z < top.max.z - 0.2f, "well on it");
    }

    [Test]
    public void TheCarton_IsDrawnWithURP_NotTheStandardMaterial()
    {
        // In the player the carton stood on the pallet - its eggs could be taken - but nothing of it
        // was drawn: GameObject.CreatePrimitive's Standard material doesn't draw under URP (#3660).
        var go = new GameObject("carton");
        try
        {
            EggCarton carton = go.AddComponent<EggCarton>();
            typeof(EggCarton).GetMethod("Build", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(carton, null);
            Renderer[] parts = go.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(parts.Length, 12, "tray, lid, cups and eggs");
            foreach (Renderer part in parts)
            {
                Assert.IsNotNull(part.sharedMaterial, part.name);
                Assert.AreEqual(LitPaint.ShaderName, part.sharedMaterial.shader.name, $"{part.name}: URP's Lit");
            }
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void URPsLit_GoesIntoTheBuild_WithTheGameScene()
    {
        // Shader.Find finds a shader in the player only if a material of the build uses it.
        Shader lit = Shader.Find(LitPaint.ShaderName);
        Assert.IsNotNull(lit);
        bool used = AssetDatabase.GetDependencies("Assets/Game/Scenes/GameScene.unity", true)
            .Where(path => path.EndsWith(".mat"))
            .Select(AssetDatabase.LoadAssetAtPath<Material>)
            .Any(material => material != null && material.shader == lit);
        Assert.IsTrue(used, "a material of the game scene uses URP's Lit");
    }

    [Test]
    public void TheGuardRoomsRuntimeParts_AreNotPaintedOnTheStandardMaterial()
    {
        // The microwave's plate, egg and splatter were made the same way (#3660).
        foreach (string file in Directory.GetFiles("Assets/Game/Scripts/GuardRoom", "*.cs"))
        {
            string text = File.ReadAllText(file);
            if (!text.Contains("CreatePrimitive("))
                continue;
            StringAssert.Contains("LitPaint.Paint(", text, file);
            StringAssert.DoesNotContain(".material.color", text, $"{file}: a copy of the primitive's Standard material");
        }
    }

    [Test]
    public void TheTexts_SendThePlayerToTheManagementOffice()
    {
        StringTable Table(string collection, string code) =>
            LocalizationEditorSettings.GetStringTableCollection(collection).StringTables.First(t => t.LocaleIdentifier.Code == code);

        Assert.AreEqual("Hol ein Ei aus der Verwaltung", Table("Hud", "de").GetEntry("microwave_get_egg").Value);
        StringAssert.DoesNotContain("{0}", Table("Hud", "en").GetEntry("microwave_put").Value, "one egg: no count");
        StringAssert.Contains("Verwaltung", Table("Menu", "de").GetEntry("ShopItemEggsDescription").Value);
        StringAssert.Contains("management office", Table("Menu", "en").GetEntry("ShopItemEggsDescription").Value);
    }
}
