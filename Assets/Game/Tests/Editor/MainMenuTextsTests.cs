using NUnit.Framework;
using PoliticalShift.Menus;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

/**
 * The texts of the main menu (#3629): placeholders are filled by position, and every key the
 * menu, its pages and its camera captions ask for exists in English and German.
 */
public class MainMenuTextsTests
{
    private static readonly string[] s_Keys =
    {
        "MenuLive", "MenuTagline", "TitlePrompt", "MenuContinue", "MenuContinueDetail", "MenuNewCampaign", "MenuAsksFirst",
        "MenuElectionsReached", "MenuLockedAfter", "MenuCredits", "MenuNextUp", "MenuFirstElection", "MenuPrize", "MenuOpen",
        "MenuHeadStart", "MenuCampaign", "MenuCash", "MenuElectionDetail", "MenuHintSelect", "MenuHintConfirm", "MenuHintBack",
        "MenuTickerLabel", "MenuTicker01", "MenuTicker02", "MenuTicker03", "MenuTicker04", "MenuTicker05", "MenuTicker06",
        "ConfirmWarning", "ConfirmNewTitle", "ConfirmNewPoint1", "ConfirmNewPoint2", "ControlsKeyboardTab", "ControlsGamepadTab",
        "ControlsNote", "CreditsTitle", "CreditsIntro", "CreditsTeamHead", "CreditsTeam01", "CreditsTeam02", "CreditsMusicHead", "CreditsMusic01", "CreditsModelsHead", "CreditsModels01",
        "CreditsModels02", "CreditsAnimationsHead", "CreditsAnimations01", "CreditsAnimations02", "CreditsAnimations03",
        "CreditsFontsHead", "CreditsFonts01", "CreditsFonts02", "CreditsArtHead", "CreditsArt01", "CreditsSoundsHead",
        "CreditsSounds01", "CreditsToolsHead", "CreditsTools01", "FeedOutside", "FeedEntrance", "FeedCorridor", "FeedBooths",
        "FeedCounting", "FeedStreet",
    };

    [Test]
    public void Fill_ReplacesPlaceholdersByPosition()
    {
        Assert.That(MenuText.Fill("{0} · Day {1} · {2}", "County", 4, "€1,255"), Is.EqualTo("County · Day 4 · €1,255"));
    }

    [Test]
    public void Fill_LeavesTextWithoutPlaceholdersAlone()
    {
        Assert.That(MenuText.Fill("Continue", 3), Is.EqualTo("Continue"));
        Assert.That(MenuText.Fill(null, 3), Is.EqualTo(string.Empty));
    }

    [Test]
    public void EveryMenuKey_HasEnglishAndGerman()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(MenuText.Table);
        Assert.That(collection, Is.Not.Null);
        var en = (StringTable)collection.GetTable(new LocaleIdentifier("en"));
        var de = (StringTable)collection.GetTable(new LocaleIdentifier("de"));

        foreach (string key in s_Keys)
        {
            Assert.That(en.GetEntry(key)?.Value, Is.Not.Null.And.Not.Empty, "en: " + key);
            Assert.That(de.GetEntry(key)?.Value, Is.Not.Null.And.Not.Empty, "de: " + key);
        }
    }
}
