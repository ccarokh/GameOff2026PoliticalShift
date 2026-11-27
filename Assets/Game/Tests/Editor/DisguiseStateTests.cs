using NUnit.Framework;

public class DisguiseStateTests
{
    [Test]
    public void StartsInOwnClothesUnrecognized()
    {
        var state = new DisguiseState(3);

        Assert.IsFalse(state.IsRecognized);
        Assert.AreEqual(DisguiseState.OwnClothes, state.CurrentOutfit);
        Assert.AreEqual(0, state.CostumesUsed);
        Assert.AreEqual(3, state.CostumesLeft);
    }

    [Test]
    public void CostumeCount_ComesFromConstructor()
    {
        Assert.AreEqual(3, new DisguiseState(3).CostumeCount);
        Assert.AreEqual(5, new DisguiseState(5).CostumeCount);
        Assert.AreEqual(0, new DisguiseState(-1).CostumeCount);
    }

    [Test]
    public void MarkRecognized_MakesRecognized()
    {
        var state = new DisguiseState(3);

        state.MarkRecognized();

        Assert.IsTrue(state.IsRecognized);
    }

    [Test]
    public void TryWearNext_WhenUnrecognized_ReturnsFalse()
    {
        var state = new DisguiseState(3);

        Assert.IsFalse(state.TryWearNext());
        Assert.AreEqual(DisguiseState.OwnClothes, state.CurrentOutfit);
        Assert.AreEqual(0, state.CostumesUsed);
    }

    [Test]
    public void TryWearNext_WhenRecognized_PutsOnCostumeAndUnrecognizes()
    {
        var state = new DisguiseState(3);
        state.MarkRecognized();

        Assert.IsTrue(state.TryWearNext());
        Assert.IsFalse(state.IsRecognized);
        Assert.AreEqual(0, state.CurrentOutfit);
        Assert.AreEqual(1, state.CostumesUsed);
        Assert.AreEqual(2, state.CostumesLeft);
    }

    [Test]
    public void TryWearNext_GoesThroughCostumesInFixedOrder()
    {
        var state = new DisguiseState(3);

        for (int expected = 0; expected < 3; expected++)
        {
            state.MarkRecognized();
            Assert.IsTrue(state.TryWearNext());
            Assert.AreEqual(expected, state.CurrentOutfit);
            Assert.AreEqual(expected + 1, state.CostumesUsed);
        }
    }

    [Test]
    public void TryWearNext_AfterLastCostume_ReturnsFalse()
    {
        var state = new DisguiseState(3);
        for (int i = 0; i < 3; i++)
        {
            state.MarkRecognized();
            state.TryWearNext();
        }

        state.MarkRecognized();

        Assert.AreEqual(0, state.CostumesLeft);
        Assert.IsTrue(state.IsOutOfOutfits);
        Assert.IsFalse(state.TryWearNext());
        Assert.IsTrue(state.IsRecognized);
        Assert.AreEqual(2, state.CurrentOutfit);
        Assert.AreEqual(3, state.CostumesUsed);
    }

    [Test]
    public void IsOutOfOutfits_OnlyWhenRecognized()
    {
        var state = new DisguiseState(0);
        Assert.IsFalse(state.IsOutOfOutfits);

        state.MarkRecognized();
        Assert.IsTrue(state.IsOutOfOutfits);
    }

    [Test]
    public void Reset_RestoresStart()
    {
        var state = new DisguiseState(3);
        for (int i = 0; i < 3; i++)
        {
            state.MarkRecognized();
            state.TryWearNext();
        }
        state.MarkRecognized();
        int count = 0;
        state.Changed += () => count++;

        state.Reset();

        Assert.IsFalse(state.IsRecognized);
        Assert.AreEqual(DisguiseState.OwnClothes, state.CurrentOutfit);
        Assert.AreEqual(0, state.CostumesUsed);
        Assert.AreEqual(3, state.CostumesLeft);
        Assert.AreEqual(3, state.CostumeCount);
        Assert.AreEqual(1, count);

        // A fresh run works like the first one.
        state.MarkRecognized();
        Assert.IsTrue(state.TryWearNext());
        Assert.AreEqual(0, state.CurrentOutfit);
    }

    [Test]
    public void Reset_AtStart_DoesNotFireChanged()
    {
        var state = new DisguiseState(3);
        int count = 0;
        state.Changed += () => count++;

        state.Reset();

        Assert.AreEqual(0, count);
    }

    [Test]
    public void Changed_FiresOnEveryChange()
    {
        var state = new DisguiseState(3);
        int count = 0;
        state.Changed += () => count++;

        state.MarkRecognized();
        Assert.AreEqual(1, count);

        state.TryWearNext();
        Assert.AreEqual(2, count);

        state.MarkRecognized();
        Assert.AreEqual(3, count);
    }

    [Test]
    public void Changed_DoesNotFireWithoutChange()
    {
        var state = new DisguiseState(1);
        int count = 0;
        state.Changed += () => count++;

        state.TryWearNext();
        state.MarkRecognized();
        state.MarkRecognized();
        state.TryWearNext();
        state.MarkRecognized();
        state.TryWearNext();

        // MarkRecognized, TryWearNext, MarkRecognized - the rest changed nothing.
        Assert.AreEqual(3, count);
    }
}
