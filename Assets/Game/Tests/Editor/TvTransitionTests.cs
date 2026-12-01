using NUnit.Framework;
using PoliticalShift.ShiftScreens;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

/**
 * #3688: the game's screens switched like a TV - what the game decides around TvSwitch: the
 * title screen waits black for its picture, the day's end stamps for two seconds, and its
 * words are in both languages.
 */
public class TvTransitionTests
{
    [Test]
    public void TitleScreen_StaysBlack_UntilThePictureMoves()
    {
        Assert.IsTrue(MainMenuController.KeepsWaiting(false, true, 1f, 12f), "a video or the live scene is coming");
        Assert.IsFalse(MainMenuController.KeepsWaiting(true, true, 1f, 12f), "it moves: switch on");
    }

    [Test]
    public void TitleScreen_DoesNotWaitForNothing_OrForever()
    {
        Assert.IsFalse(MainMenuController.KeepsWaiting(false, false, 0f, 12f), "a video that failed, stills only: switch on at once");
        Assert.IsFalse(MainMenuController.KeepsWaiting(false, true, 12f, 12f), "never moved: switch on with the still after all");
    }

    [Test]
    public void BackFromALevel_BlackHalfASecond_EvenWhenThePictureMovesAtOnce()
    {
        Assert.IsTrue(MainMenuController.KeepsWaiting(true, false, 0.2f, 12f, 0.5f), "the picture moves, but the black is not over");
        Assert.IsFalse(MainMenuController.KeepsWaiting(true, false, 0.5f, 12f, 0.5f), "half a second: on");
        Assert.IsTrue(MainMenuController.KeepsWaiting(false, true, 0.6f, 12f, 0.5f), "and on waiting for the picture after it");
    }

    [Test]
    public void DayEnd_StampStandsTwoSeconds()
    {
        Assert.AreEqual(2f, ShiftScreenCue.StampSeconds, 1e-5f);
    }

    [TestCase("shift_over_title", "DAY SHIFT OVER", "TAGSCHICHT VORBEI")]
    [TestCase("shift_over_sub", "Polls closed at {0}", "Wahllokal um {0} geschlossen")]
    public void DayEnd_Stamp_InBothLanguages(string key, string english, string german)
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        Assert.IsNotNull(collection, "the Hud table");
        foreach (StringTable table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            StringTableEntry entry = table.GetEntry(key);
            Assert.IsNotNull(entry, $"{key} in {code}");
            Assert.AreEqual(code.StartsWith("de") ? german : english, entry.Value, $"{key} in {code}");
        }
    }
}
