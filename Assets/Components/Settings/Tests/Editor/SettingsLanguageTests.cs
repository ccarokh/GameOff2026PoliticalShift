using NUnit.Framework;
using Settings;

/**
 * Which language the settings apply once the localization is ready (#3500): the
 * saved choice wins, without one the locale the localization picked by itself stays.
 * Nothing of this may be asked before the localization is initialized - WebGL does
 * not support the synchronous load that would trigger.
 */
public class SettingsLanguageTests
{
    [Test]
    public void SavedLanguage_Wins()
    {
        Assert.AreEqual("de", SettingsManager.LanguageToApply("de", "en"));
    }

    [Test]
    public void NothingSaved_KeepsTheSelectedLocale()
    {
        Assert.AreEqual("en", SettingsManager.LanguageToApply(string.Empty, "en"));
        Assert.AreEqual("de", SettingsManager.LanguageToApply(null, "de"));
    }

    [Test]
    public void NothingKnown_StaysEmpty()
    {
        Assert.AreEqual(string.Empty, SettingsManager.LanguageToApply(null, null));
        Assert.AreEqual(string.Empty, SettingsManager.LanguageToApply(string.Empty, string.Empty));
    }
}
