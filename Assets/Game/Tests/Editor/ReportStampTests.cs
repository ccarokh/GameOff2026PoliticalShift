using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.Hud;
using PoliticalShift.Sounds;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * #3641: reporting a voter (#3581) or a poll worker (#3543) is answered with a stamp - CAUGHT
 * in green or INNOCENT in red, with what it brought or cost - and a sound, instead of the
 * verdict card. What the stamp says (ReportVerdict), its texts in both languages, its sounds,
 * and that both reports use it.
 */
public class ReportStampTests
{
    private const string Scripts = "Assets/Game/Scripts/";

    [Test]
    public void ASmuggler_IsCaught_WithTheVotesStoppedAndTheReward()
    {
        ReportVerdict verdict = ReportVerdict.Smuggler(3, 10);
        Assert.IsTrue(verdict.Hit);
        Assert.AreEqual("stamp_caught", verdict.TitleKey);
        Assert.AreEqual("stamp_smuggler_sub", verdict.SubKey);
        CollectionAssert.AreEqual(new object[] { 3, 10 }, verdict.Args);
        Assert.AreEqual(SfxSound.ReportCaught, verdict.Sound);
    }

    [Test]
    public void APollWorker_Forging_IsCaught_WithTheRewardAndTheSuspicionOff()
    {
        CountingSettings settings = CountingSettings.CreateDefault();
        Assert.IsTrue(ReportVerdict.ForHelper(HelperReportResult.Forger, settings, out ReportVerdict verdict));
        Assert.IsTrue(verdict.Hit);
        Assert.AreEqual("stamp_caught", verdict.TitleKey);
        Assert.AreEqual("stamp_forger_sub", verdict.SubKey);
        CollectionAssert.AreEqual(new object[] { settings.ForgerReportReward, settings.ForgerReportSuspicion }, verdict.Args);
        Assert.AreEqual(SfxSound.ReportCaught, verdict.Sound);
    }

    [Test]
    public void AnHonestOne_IsInnocent_WithTheSuspicionItAdds()
    {
        CountingSettings settings = CountingSettings.CreateDefault();

        // A poll worker counting honestly, or a bought one of the player's own: both a miss.
        Assert.IsTrue(ReportVerdict.ForHelper(HelperReportResult.False, settings, out ReportVerdict helper));
        Assert.IsFalse(helper.Hit);
        Assert.AreEqual("stamp_innocent", helper.TitleKey);
        Assert.AreEqual("stamp_false_sub", helper.SubKey);
        CollectionAssert.AreEqual(new object[] { settings.FalseReportSuspicion }, helper.Args);
        Assert.AreEqual(SfxSound.ReportFalse, helper.Sound);

        // An honest voter in the booth: the same stamp, day or night.
        ReportVerdict voter = ReportVerdict.Innocent(settings.FalseReportSuspicion);
        Assert.IsFalse(voter.Hit);
        Assert.AreEqual(helper.SubKey, voter.SubKey);
        Assert.AreEqual(SfxSound.ReportFalse, voter.Sound);
    }

    [Test]
    public void NothingHappened_NothingIsShown()
    {
        Assert.IsFalse(ReportVerdict.ForHelper(HelperReportResult.None, CountingSettings.CreateDefault(), out _));
    }

    [TestCase("en", "stamp_caught", "CAUGHT")]
    [TestCase("de", "stamp_caught", "ERWISCHT")]
    [TestCase("en", "stamp_innocent", "INNOCENT")]
    [TestCase("de", "stamp_innocent", "UNSCHULDIG")]
    [TestCase("en", "stamp_smuggler_sub", "3 votes stopped · +€10", 3, 10)]
    [TestCase("de", "stamp_smuggler_sub", "3 Stimmen verhindert · +10 €", 3, 10)]
    [TestCase("en", "stamp_forger_sub", "box recounted honestly · +€25 · −15 suspicion", 25, 15)]
    [TestCase("de", "stamp_forger_sub", "Box ehrlich nachgezählt · +25 € · −15 Misstrauen", 25, 15)]
    [TestCase("en", "stamp_false_sub", "+10 suspicion", 10)]
    [TestCase("de", "stamp_false_sub", "+10 Misstrauen", 10)]
    public void TheTexts_InBothLanguages(string language, string key, string expected, params object[] args)
    {
        string text = Hud(language).GetEntry(key)?.Value;
        Assert.IsNotNull(text, $"{language}/{key}");
        Assert.AreEqual(expected, args.Length > 0 ? string.Format(text, args) : text);
    }

    [Test]
    public void TheVerdictCardsTexts_AreGone()
    {
        var shared = LocalizationEditorSettings.GetStringTableCollection("Hud").SharedData;
        Assert.IsNull(shared.GetEntry("msg_smuggler_caught"));
        Assert.IsNull(shared.GetEntry("msg_smuggler_false"));
    }

    [Test]
    public void TheSounds_TheThumpOfAStamp_WithTheTillOrANope()
    {
        var library = AssetDatabase.LoadAssetAtPath<SfxLibrary>("Assets/Config/Audio/Resources/SfxLibrary.asset");
        SfxEntry stamp = library.Get(SfxSound.ReportStamp);
        SfxEntry caught = library.Get(SfxSound.ReportCaught);
        SfxEntry wrong = library.Get(SfxSound.ReportFalse);
        Assert.IsTrue(stamp.Ui && caught.Ui && wrong.Ui, "UI sounds, 2D");

        // Stand-ins from the clips there are; an own recording can simply replace the files.
        Assert.IsTrue(stamp.Clips.All(c => AssetDatabase.GetAssetPath(c).StartsWith("Assets/Game/Audio/SFX/UI/Report_Stamp_")));
        CollectionAssert.AreEqual(library.Get(SfxSound.Purchase).Clips, caught.Clips, "the till");
        CollectionAssert.AreEqual(library.Get(SfxSound.PurchaseDenied).Clips, wrong.Clips, "the nope");
        for (int i = 1; i <= 3; i++)
        {
            FileAssert.AreEqual($"Assets/Game/Audio/SFX/Clock/Clock_PunchOut_{i}.wav", $"Assets/Game/Audio/SFX/UI/Report_Stamp_{i}.wav",
                "the stamp is the punch clock's, imported for the UI");
        }

        // In the range of the menu sounds; the nope as quiet as the shop's.
        foreach (SfxEntry entry in new[] { stamp, caught, wrong })
        {
            Assert.That(entry.Volume, Is.InRange(0.08f, 0.35f), entry.Sound.ToString());
        }
    }

    [Test]
    public void BothReports_AnswerWithTheStamp_NotTheCard()
    {
        foreach (string file in new[] { "Voters/VoterReport.cs", "Counting/HelperReport.cs" })
        {
            string code = Code(Scripts + file);
            StringAssert.Contains(".ReportStamp(", code, file);
            Assert.IsFalse(Regex.IsMatch(code, @"\.Report\("), $"{file}: no verdict card any more");
        }

        StringAssert.Contains("ReportVerdict.ForHelper(result", Code(Scripts + "Counting/HelperReport.cs"), "the poll worker's result is read");
        StringAssert.Contains("m_Helper.Annoy()", Code(Scripts + "Counting/HelperReport.cs"), "and the wrong one is annoyed");
        StringAssert.Contains("mood.Annoy()", Code(Scripts + "Voters/VoterReport.cs"), "like the voter");
    }

    [Test]
    public void TheStamps_AreOneComponent_AtTheTableAndInTheHall()
    {
        string table = Code(Scripts + "Hud/CountingHud.cs");
        StringAssert.Contains("HudStamp.Create(\"Signed\", root, Heavy, Bold, new Vector2(0f, 40f))", table, "SIGNED where it always stood");
        StringAssert.DoesNotContain("BuildSigned", table);

        string hall = Code(Scripts + "Hud/ElectionHud.cs");
        StringAssert.Contains("HudStamp.Create(\"Report Stamp\", root, Heavy, Bold, new Vector2(0f, ReportStampY))", hall);
        Assert.AreEqual(150f, ElectionHud.ReportStampY, "over the crosshair, the prompt and the face");
        Assert.That(ElectionHud.ReportStampSeconds - 0.22f - ElectionHud.ReportStampFade, Is.InRange(1.7f, 1.9f), "about 1.8 s standing");
    }

    [Test]
    public void APollWorker_ReportedForNothing_LooksAnnoyed_ForAWhile()
    {
        var figure = new GameObject("Poll Worker");
        try
        {
            var tell = figure.AddComponent<CharacterTell>();
            Assert.IsNull(tell.Reaction);
            tell.React(Expression.Annoyed, 3f);
            Assert.AreEqual(Expression.Annoyed, tell.Reaction);

            tell.Clear();
            Assert.IsNull(tell.Reaction, "a new night clears it");
            tell.React(Expression.Annoyed, 0f);
            Assert.IsNull(tell.Reaction, "over at once");
        }
        finally
        {
            Object.DestroyImmediate(figure);
        }
    }

    private static StringTable Hud(string language)
    {
        return LocalizationEditorSettings.GetStringTableCollection("Hud").StringTables.First(t => t.LocaleIdentifier.Code == language);
    }

    private static string Code(string path)
    {
        return Regex.Replace(File.ReadAllText(path), @"//[^\n]*", string.Empty);
    }
}
