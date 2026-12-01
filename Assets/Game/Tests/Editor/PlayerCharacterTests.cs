using System;
using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.EndScreen;
using PoliticalShift.Savegame;
using PoliticalShift.Characters;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEngine;

/**
 * The player's own character (#3666): the editor's choices land in the genome, the same
 * character gives the same genome every time, a costume changes only the clothes and the
 * headwear - never the face or the body -, the choices always go together, and the character
 * goes through the savegame; an older savegame without one gets the fixed character.
 */
public class PlayerCharacterTests
{
    private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
    private static readonly int[] CostumeSeeds = { 48213, 90577, 31846, 66120, 12759, 0x55bc, 0x161d1 };

    private CharacterPartCatalog m_Catalog;

    [SetUp]
    public void SetUp()
    {
        m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
        Assert.IsNotNull(m_Catalog, CatalogPath);
    }

    [Test]
    public void TheSameCharacterGivesTheSameGenome()
    {
        PlayerCharacter character = PlayerCharacter.Random(1234, m_Catalog);
        Assert.AreEqual(JsonUtility.ToJson(character.Build(m_Catalog)), JsonUtility.ToJson(character.Build(m_Catalog)));
        Assert.AreEqual(JsonUtility.ToJson(character), JsonUtility.ToJson(PlayerCharacter.Random(1234, m_Catalog)));
    }

    [Test]
    public void EveryChoiceLandsInTheGenome()
    {
        HumanBodySettings human = m_Catalog.Human;
        for (int seed = 1; seed <= 40; seed++)
        {
            PlayerCharacter character = PlayerCharacter.Random(seed, m_Catalog);
            CharacterGenome genome = character.Build(m_Catalog);
            HumanLook look = genome.Human;
            Assert.IsTrue(look.Enabled, $"seed {seed}");
            Assert.AreEqual(Outfit.None, look.Outfit, $"seed {seed}: own clothes wear no outfit");
            Assert.AreEqual(PlayerCharacter.SkinOptions(human)[character.Choice(PlayerFeature.Skin, m_Catalog)].ToUv(), look.Skin.ToUv(), $"seed {seed}");
            Assert.AreEqual((HairStyle)character.Choice(PlayerFeature.Hair, m_Catalog), look.Hair, $"seed {seed}");
            Assert.AreEqual(PlayerCharacter.EyeOptions(m_Catalog)[character.Choice(PlayerFeature.Eyes, m_Catalog)], look.Eyes, $"seed {seed}");
            Assert.AreEqual((BrowStyle)character.Choice(PlayerFeature.Brows, m_Catalog), look.Brows, $"seed {seed}");
            Assert.AreEqual((NoseShape)character.Choice(PlayerFeature.Nose, m_Catalog), look.Nose, $"seed {seed}");
            Assert.IsTrue(look.NoseSize > 0f, $"seed {seed}");

            var mouth = (MouthStyle)character.Choice(PlayerFeature.Mouth, m_Catalog);
            Assert.AreEqual(look.Eyes == EyeStyle.Cyclops && mouth == MouthStyle.Gap ? MouthStyle.Normal : mouth, look.Mouth, $"seed {seed}");

            float height = Mathf.Lerp(m_Catalog.HeightRange.x, m_Catalog.HeightRange.y, character.Choice(PlayerFeature.Height, m_Catalog) / (float)(PlayerCharacter.SizeSteps - 1));
            Assert.AreEqual(height, genome.BodyScale.y, 1e-5f, $"seed {seed}");

            // The kit eye part the face's eyes come from matches the chosen eyes.
            Assert.AreEqual(look.Eyes, CharacterGenome.FaceEyeStyle(CharacterGenome.PartName(m_Catalog, genome, CharacterSlot.Eyes), look.Eyes), $"seed {seed}");
            Assert.IsTrue(OwnClothesLook.IsPlain(genome, m_Catalog), $"seed {seed}: the own hat is a plain one");
        }
    }

    [Test]
    public void StepsWalkThroughEveryOptionAndAlwaysFit()
    {
        PlayerCharacter character = PlayerCharacter.Random(77, m_Catalog);
        foreach (PlayerFeature feature in Enum.GetValues(typeof(PlayerFeature)))
        {
            int count = PlayerCharacter.OptionCount(m_Catalog, feature);
            Assert.Greater(count, 1, $"{feature} offers a choice");
            var seen = new HashSet<int>();
            for (int i = 0; i < count * 2; i++)
            {
                character.Step(feature, i % 3 == 2 ? -1 : 1, m_Catalog);
                seen.Add(character.Choice(feature, m_Catalog));
                Assert.IsTrue(character.Fits(m_Catalog), $"{feature} step {i}");
                Assert.IsNotNull(character.Build(m_Catalog));
            }

            Assert.Greater(seen.Count, 1, $"{feature} changes");
        }
    }

    [Test]
    public void RandomCharactersAlwaysFit()
    {
        for (int seed = 1; seed <= 200; seed++)
        {
            PlayerCharacter character = PlayerCharacter.Random(seed, m_Catalog);
            Assert.IsTrue(character.Made);
            Assert.IsTrue(character.Fits(m_Catalog), $"seed {seed}");
            CharacterGenome genome = character.Build(m_Catalog);
            if (genome.Human.Eyes == EyeStyle.Cyclops)
                Assert.IsTrue(genome[CharacterSlot.Eyewear].IsEmpty, $"seed {seed}: no glasses on the cyclops");
        }
    }

    [Test]
    public void ACostumeChangesOnlyClothesAndHeadwear()
    {
        for (int seed = 1; seed <= 25; seed++)
        {
            CharacterGenome own = PlayerCharacter.Random(seed, m_Catalog).Build(m_Catalog);
            string before = JsonUtility.ToJson(own);
            foreach (int costumeSeed in CostumeSeeds)
            {
                CharacterGenome costume = CharacterGenome.Generate(m_Catalog, costumeSeed);
                CharacterGenome worn = PlayerCharacter.Dress(own, costume, m_Catalog);
                string where = $"seed {seed}, costume {costumeSeed}";

                Assert.AreEqual(own.BodyScale, worn.BodyScale, where);
                Assert.AreEqual(own.Human.Skin.ToUv(), worn.Human.Skin.ToUv(), where);
                Assert.AreEqual(own.Human.HairColor.ToUv(), worn.Human.HairColor.ToUv(), where);
                Assert.AreEqual(own.Human.Hair, worn.Human.Hair, where);
                Assert.AreEqual(own.Human.Eyes, worn.Human.Eyes, where);
                Assert.AreEqual(own.Human.Brows, worn.Human.Brows, where);
                Assert.AreEqual(own.Human.Nose, worn.Human.Nose, where);
                Assert.AreEqual(own.Human.Mouth, worn.Human.Mouth, where);
                Assert.AreEqual(own.Human.Ears, worn.Human.Ears, where);
                Assert.AreEqual(own[CharacterSlot.Eyes].Part, worn[CharacterSlot.Eyes].Part, where);
                Assert.AreEqual(own[CharacterSlot.Mouth].Part, worn[CharacterSlot.Mouth].Part, where);

                Assert.AreEqual(costume.Human.Outfit, worn.Human.Outfit, where);
                Assert.AreEqual(costume.Human.Shirt.ToUv(), worn.Human.Shirt.ToUv(), where);
                Assert.AreEqual(costume.Human.Pants.ToUv(), worn.Human.Pants.ToUv(), where);
                if (!worn[CharacterSlot.Headwear].IsEmpty)
                    Assert.AreEqual(costume[CharacterSlot.Headwear].Part, worn[CharacterSlot.Headwear].Part, where);
            }

            Assert.AreEqual(before, JsonUtility.ToJson(own), $"seed {seed}: dressing leaves the own look alone");
        }
    }

    [Test]
    public void EveryCostumeIsClearlyACostume_OtherThanTheOwnClothesAndTheOneBefore()
    {
        var managerObject = new GameObject("PlayerCharacterTests");
        try
        {
            GameManager manager = managerObject.AddComponent<GameManager>();
            for (int seed = 1; seed <= 60; seed++)
            {
                CharacterGenome own = PlayerCharacter.Random(seed, m_Catalog).Build(m_Catalog);
                var before = PlayerCharacter.CostumeKey(own);
                var ownKey = before;
                for (int outfit = 0; outfit < 8; outfit++)
                {
                    CharacterGenome costume = PlayerCharacter.CostumeOf(m_Catalog, outfit, own, manager.GetOutfitSeed);
                    CharacterGenome worn = PlayerCharacter.Dress(own, costume, m_Catalog);
                    var key = PlayerCharacter.CostumeKey(worn);
                    string where = $"seed {seed}, costume {outfit}: {key}";
                    Assert.IsTrue(PlayerCharacter.IsCostume(worn), $"{where} - an outfit or a headwear");
                    Assert.AreNotEqual(ownKey, key, $"{where} - other than the own clothes");
                    Assert.AreNotEqual(before, key, $"{where} - other than the costume before");
                    Assert.AreEqual(own.Human.Skin.ToUv(), worn.Human.Skin.ToUv(), where);
                    Assert.AreEqual(own.BodyScale, worn.BodyScale, where);
                    Assert.AreEqual(JsonUtility.ToJson(costume), JsonUtility.ToJson(PlayerCharacter.CostumeOf(m_Catalog, outfit, own, manager.GetOutfitSeed)),
                        $"{where} - the same every time");
                    before = key;
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(managerObject);
        }
    }

    [Test]
    public void TheCharacterGoesThroughTheSavegame()
    {
        PlayerCharacter character = PlayerCharacter.Random(4711, m_Catalog);
        character.Step(PlayerFeature.Hair, 1, m_Catalog);
        CampaignSaveData data = CampaignSave.Create(Party.Red, new[] { ElectionOutcome.Won }, 12, new Dictionary<ShopItem, int>());
        data.Character = character.Clone();

        Assert.IsTrue(CampaignSave.TryParse(CampaignSave.ToJson(data), out CampaignSaveData read, out _, out _));
        Assert.IsTrue(read.Character.Made);
        Assert.AreEqual(JsonUtility.ToJson(character), JsonUtility.ToJson(read.Character));
        Assert.AreEqual(JsonUtility.ToJson(character.Build(m_Catalog)), JsonUtility.ToJson(read.Character.Build(m_Catalog)));
    }

    [Test]
    public void AnOlderSavegameHasNoCharacterAndGetsTheFixedOne()
    {
        CampaignSaveData data = CampaignSave.Create(Party.Red, new[] { ElectionOutcome.Won }, 12, new Dictionary<ShopItem, int>());
        string json = CampaignSave.ToJson(data);
        int start = json.IndexOf(",\"Character\"", StringComparison.Ordinal);
        Assert.Greater(start, 0, json);
        int end = json.IndexOf('}', start);
        string old = json.Remove(start, end - start + 1);
        Assert.IsFalse(old.Contains("Character"), old);

        Assert.IsTrue(CampaignSave.TryParse(old, out CampaignSaveData read, out _, out _), "an older savegame still loads");
        Assert.IsTrue(read.Character == null || !read.Character.Made);
        Assert.AreEqual(JsonUtility.ToJson(PlayerCharacter.Legacy(m_Catalog).Build(m_Catalog)),
            JsonUtility.ToJson(PlayerCharacter.Legacy(m_Catalog).Build(m_Catalog)), "the fixed character is the same every time");
    }

    [Test]
    public void ABrokenChoiceListStillBuilds()
    {
        var character = new PlayerCharacter { Made = true, Seed = 99, Choices = new[] { 500, -3 } };
        Assert.IsNotNull(character.Build(m_Catalog));
        foreach (PlayerFeature feature in Enum.GetValues(typeof(PlayerFeature)))
        {
            int choice = character.Choice(feature, m_Catalog);
            Assert.IsTrue(choice >= 0 && choice < PlayerCharacter.OptionCount(m_Catalog, feature), $"{feature}: {choice}");
        }
    }

    // ---- The camera's eye height follows the chosen size (#3698) ----

    private const float CapsuleHeight = 1.8f;
    private static readonly Vector2 Sizes = new(0.95f, 1.15f);

    private float EyeHeightWithSize(int seed, int size)
    {
        PlayerCharacter character = PlayerCharacter.Random(seed, m_Catalog);
        character.Choices[(int)PlayerFeature.Height] = size;
        return PlayerCharacter.EyeHeight(m_Catalog, character, CapsuleHeight);
    }

    [Test]
    public void TheEyeHeight_RunsFromTheSmallestToTheTallestSize()
    {
        const float roomy = 2.5f; // a capsule that caps nothing
        Assert.AreEqual(PlayerCharacter.SmallestEyeHeight, PlayerCharacter.EyeHeightOf(0.95f, Sizes, roomy), 1e-5f);
        Assert.AreEqual(PlayerCharacter.TallestEyeHeight, PlayerCharacter.EyeHeightOf(1.15f, Sizes, roomy), 1e-5f);
        float half = (PlayerCharacter.SmallestEyeHeight + PlayerCharacter.TallestEyeHeight) * 0.5f;
        Assert.AreEqual(half, PlayerCharacter.EyeHeightOf(1.05f, Sizes, roomy), 1e-5f, "a straight line");
        Assert.AreEqual(PlayerCharacter.TallestEyeHeight, PlayerCharacter.EyeHeightOf(1.3f, Sizes, roomy), 1e-5f, "never past the tallest");
    }

    [Test]
    public void TheEyeHeight_StaysInsideTheCapsule()
    {
        Assert.AreEqual(1.5f - PlayerCharacter.EyeBelowCapsuleTop, PlayerCharacter.EyeHeightOf(1.15f, Sizes, 1.5f), 1e-5f, "under the top");
        Assert.AreEqual(3f * 0.5f, PlayerCharacter.EyeHeightOf(0.95f, Sizes, 3f), 1e-5f, "not below the middle");
    }

    [Test]
    public void TheMiddleSize_LooksFromHalfwayBetweenTheSmallestAndTheTallest()
    {
        int middle = PlayerCharacter.SizeSteps / 2;
        float half = Mathf.Min((PlayerCharacter.SmallestEyeHeight + PlayerCharacter.TallestEyeHeight) * 0.5f, CapsuleHeight - PlayerCharacter.EyeBelowCapsuleTop);
        for (int seed = 1; seed <= 20; seed++)
        {
            Assert.AreEqual(half, EyeHeightWithSize(seed, middle), 0.01f, $"seed {seed}");
        }
    }

    [Test]
    public void ASmallFigure_LooksFromLowerDown_ATallOneFromHigherUp()
    {
        for (int seed = 1; seed <= 20; seed++)
        {
            float low = EyeHeightWithSize(seed, 0);
            float middle = EyeHeightWithSize(seed, PlayerCharacter.SizeSteps / 2);
            float high = EyeHeightWithSize(seed, PlayerCharacter.SizeSteps - 1);
            Assert.Less(low, middle, $"seed {seed}");
            Assert.Less(middle, high, $"seed {seed}");
            Assert.Greater(high - low, 0.2f, $"seed {seed}: {low:F3} .. {high:F3}");
            Assert.AreEqual(PlayerCharacter.SmallestEyeHeight, low, 0.01f, $"seed {seed}");
            Assert.AreEqual(Mathf.Min(PlayerCharacter.TallestEyeHeight, CapsuleHeight - PlayerCharacter.EyeBelowCapsuleTop), high, 0.01f, $"seed {seed}");
            Assert.LessOrEqual(high, CapsuleHeight - PlayerCharacter.EyeBelowCapsuleTop + 1e-5f, $"seed {seed}");
        }
    }
}
