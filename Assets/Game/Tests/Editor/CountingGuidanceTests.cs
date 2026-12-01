using NUnit.Framework;
using PoliticalShift.Counting;
using PoliticalShift.Hud;
using PoliticalShift.Shifts;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * #3691: the player is shown the way - yellow arrows in the counting room, the first upgrade at
 * the start of the second election, the forger's card at night - and the ballot boxes lost their
 * numbers.
 */
public class CountingGuidanceTests
{
    [Test]
    public void ArrowOverTheBin_WhileASignedBoxIsInTheHands()
    {
        Assert.IsTrue(CountingArrows.AtBin(true));
        Assert.IsFalse(CountingArrows.AtBin(false), "empty hands or an unsigned box: not the bin");
    }

    [Test]
    public void ArrowsOverThePlatforms_OnlyWithEmptyHandsAndAnEmptyTable()
    {
        Assert.IsTrue(CountingArrows.AtPlatform(true, false, 3), "go and get a box");
        Assert.IsFalse(CountingArrows.AtPlatform(true, true, 3), "a box on the table: he only walked away from it");
        Assert.IsFalse(CountingArrows.AtPlatform(false, false, 3), "hands full");
        Assert.IsFalse(CountingArrows.AtPlatform(true, false, 0), "nothing to fetch here");
    }

    [Test]
    public void FirstUpgrade_OnlyAtTheSecondElection_WhileNothingIsOwned()
    {
        Assert.IsTrue(ShiftRules.NeedsFirstUpgrade(2, false, true));
        Assert.IsFalse(ShiftRules.NeedsFirstUpgrade(2, true, true), "bought on day 1 already: the tutorial lapses");
        Assert.IsFalse(ShiftRules.NeedsFirstUpgrade(1, false, true), "not in the first election");
        Assert.IsFalse(ShiftRules.NeedsFirstUpgrade(3, false, true), "only once, at the start of the second");
    }

    [Test]
    public void FirstUpgrade_NeverShutsTheDay_WhenNothingCanBeBought()
    {
        Assert.IsFalse(ShiftRules.NeedsFirstUpgrade(2, false, false));
    }

    [Test]
    public void CardSlot_BusyWhileACardIsOpen_AndInTheFrameItCloses()
    {
        var slot = new CardSlotState();
        var host = new GameObject("CountingGuidanceTests Host");
        try
        {
            Assert.IsFalse(slot.IsBusy(1));
            Assert.IsTrue(slot.TryTake(host, "forger_card", 2, false));
            Assert.IsTrue(slot.IsBusy(3), "open: the table takes no Space");
            slot.Release(host, "forger_card", 4);
            Assert.IsTrue(slot.IsBusy(4), "the press that closed it is the card's");
            Assert.IsFalse(slot.IsBusy(5));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [TestCase("forger_card_title", "Somebody is faking the count", "Jemand fälscht die Auszählung")]
    [TestCase("forger_card_1_head", "The yellow ? over a poll worker", "Das gelbe ? über einem Wahlhelfer")]
    [TestCase("forger_card_2_head", "[E] at his table reports him", "[E] an seinem Tisch meldet ihn")]
    [TestCase("shift_objective_upgrade", "Buy an upgrade at the computer", "Kaufe ein Upgrade am Computer")]
    [TestCase("ct_title", "RECORD · BALLOT BOX", "PROTOKOLL · URNE")]
    [TestCase("ct_urn_label", "Ballot box · {0} left", "Urne · noch {0}")]
    [TestCase("prompt_urn_take", "Take a ballot box ({0} waiting)", "Urne nehmen ({0} warten)")]
    [TestCase("prompt_table_open", "Count the ballot box", "Urne auszählen")]
    [TestCase("prompt_submit", "Hand in the ballot box – it counts", "Urne abgeben – sie zählt")]
    public void Texts_InBothLanguages(string key, string english, string german)
    {
        AssertEntry("Hud", key, english, german);
    }

    [Test]
    public void ClockSaysWhatIsMissing_InBothLanguages()
    {
        AssertEntry("Interaction", "punch_needs_upgrade", "Buy an upgrade at the computer first", "Kaufe zuerst ein Upgrade am Computer");
    }

    private static void AssertEntry(string tableName, string key, string english, string german)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
        Assert.IsNotNull(collection, tableName);
        foreach (StringTable table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            StringTableEntry entry = table.GetEntry(key);
            Assert.IsNotNull(entry, $"{key} in {tableName}/{code}");
            Assert.AreEqual(code.StartsWith("de") ? german : english, entry.Value, $"{key} in {tableName}/{code}");
        }
    }
}
