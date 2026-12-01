using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Sounds;
using UnityEditor;
using UnityEngine;

/**
 * The sound effects of the fight and the guards (#3590, #3591): every A sound has its clips,
 * short and imported like the hammer squeaks (#3569) for WebGL, and they are played like
 * them - never the same clip twice in a row, a little higher or lower each time.
 */
public class SfxTests
{
    private const string LibraryPath = "Assets/Config/Audio/Resources/SfxLibrary.asset";
    private const string SqueakPath = "Assets/Game/Audio/SFX/Hammer/Hammer_Squeak_1.wav";

    private SfxLibrary m_Library;

    [SetUp]
    public void SetUp()
    {
        m_Library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(LibraryPath);
        Assert.IsNotNull(m_Library, LibraryPath);
        Sfx.ResetLast();
    }

    [Test]
    public void Library_InResources_FoundAtRuntime()
    {
        Assert.AreSame(m_Library, Resources.Load<SfxLibrary>(SfxLibrary.ResourceName));
    }

    [Test]
    public void EverySound_HasItsVariations()
    {
        foreach (SfxSound sound in System.Enum.GetValues(typeof(SfxSound)))
        {
            SfxEntry entry = m_Library.Get(sound);
            Assert.IsNotNull(entry, $"{sound}: an entry");
            int least = sound switch
            {
                SfxSound.ElectionWon or SfxSound.ElectionLost or SfxSound.UrnOpen or SfxSound.UrnClose or SfxSound.SuspicionUp => 1,
                SfxSound.WaterSpray or SfxSound.UiHover or SfxSound.Purchase or SfxSound.PurchaseDenied or SfxSound.PaperOnStack
                    or SfxSound.ReportCaught or SfxSound.ReportFalse => 2,
                _ => 3,
            };
            Assert.GreaterOrEqual(entry.Clips.Length, least, $"{sound}: variations");
            Assert.IsTrue(entry.Clips.All(c => c != null), $"{sound}: no empty clip");
            Assert.That(entry.Volume, Is.InRange(0.05f, 1f), $"{sound}: volume");
            Assert.That(entry.PitchVariation, Is.InRange(0f, 0.1f), $"{sound}: a little pitch spread at most");
            Assert.GreaterOrEqual(entry.MaxDistance, entry.MinDistance, $"{sound}: distances");
        }
    }

    [Test]
    public void Clips_ShortMono_ImportedLikeTheSqueaks()
    {
        var squeak = (AudioImporter)AssetImporter.GetAtPath(SqueakPath);

        // A clip of a 3D sound may also serve a UI sound (the guards' whistle at the day's end,
        // #3688): it keeps the flag of its 3D use - the UI source plays it 2D anyway (spatialBlend 0).
        var used3D = new System.Collections.Generic.HashSet<AudioClip>(m_Library.Entries.Where(e => !e.Ui).SelectMany(e => e.Clips));
        foreach (SfxEntry entry in m_Library.Entries)
        {
            float longest = entry.Sound is SfxSound.WaterSpray or SfxSound.ElectionWon or SfxSound.ElectionLost ? 2.5f : 1f;
            foreach (AudioClip clip in entry.Clips)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                StringAssert.StartsWith("Assets/Game/Audio/SFX/", path);
                Assert.AreEqual(1, clip.channels, $"{path}: mono");
                Assert.Less(clip.length, longest, $"{path}: short");

                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(squeak.defaultSampleSettings.compressionFormat, importer.defaultSampleSettings.compressionFormat, $"{path}: compressed like the squeaks");
                Assert.AreEqual(squeak.defaultSampleSettings.loadType, importer.defaultSampleSettings.loadType, path);
                Assert.IsTrue(importer.forceToMono, path);
                var flag = new SerializedObject(importer).FindProperty("m_3D");
                if (flag != null && !(entry.Ui && used3D.Contains(clip)))
                {
                    Assert.AreEqual(!entry.Ui, flag.boolValue, $"{path}: menu sounds 2D, the others 3D");
                }
            }
        }
    }

    [TestCase(SfxSound.FistHit)]
    [TestCase(SfxSound.BlasterShot)]
    [TestCase(SfxSound.KnockOut)]
    [TestCase(SfxSound.Spotted)]
    [TestCase(SfxSound.Taser)]
    [TestCase(SfxSound.Caught)]
    [TestCase(SfxSound.PenScratch)]
    [TestCase(SfxSound.BallotIntoUrn)]
    [TestCase(SfxSound.CountRight)]
    [TestCase(SfxSound.CountWrong)]
    [TestCase(SfxSound.PaperTake)]
    [TestCase(SfxSound.PaperDown)]
    [TestCase(SfxSound.PaperOnStack)]
    public void Play_NeverTheSameClipTwiceInARow_ALittleHigherOrLower(SfxSound sound)
    {
        SfxEntry entry = m_Library.Get(sound);
        var played = new List<(int index, float pitch)>();
        void OnPlayed(SfxSound s, int index, float pitch, Vector3 point)
        {
            if (s == sound)
            {
                played.Add((index, pitch));
            }
        }

        Sfx.Played += OnPlayed;
        try
        {
            for (int i = 0; i < 60; i++)
            {
                Assert.IsTrue(Sfx.Play(sound, Vector3.zero));
            }
        }
        finally
        {
            Sfx.Played -= OnPlayed;
        }

        Assert.AreEqual(60, played.Count);
        for (int i = 1; i < played.Count; i++)
        {
            Assert.AreNotEqual(played[i - 1].index, played[i].index, $"play {i}: not the same clip again");
        }

        Assert.AreEqual(entry.Clips.Length, played.Select(p => p.index).Distinct().Count(), "every variation comes");
        Assert.IsTrue(played.All(p => Mathf.Abs(p.pitch - 1f) <= entry.PitchVariation + 1e-5f), "pitch within the spread");
        Assert.Greater(played.Select(p => p.pitch).Distinct().Count(), 1, "the pitch varies");
    }

    [Test]
    public void Pitch_OneAroundTheSpread()
    {
        Assert.AreEqual(0.94f, Sfx.Pitch(0.0, 0.06f), 1e-5f);
        Assert.AreEqual(1f, Sfx.Pitch(0.5, 0.06f), 1e-5f);
        Assert.AreEqual(1.06f, Sfx.Pitch(1.0, 0.06f), 1e-5f);
        Assert.AreEqual(1f, Sfx.Pitch(0.9, 0f), 1e-5f, "no spread");
        Assert.AreEqual(1.06f, Sfx.Pitch(7.0, 0.06f), 1e-5f, "clamped");
    }

    [Test]
    public void WaterSpray_StartsAndStopsAsALoop()
    {
        var changes = new List<bool>();
        void OnLoop(SfxSound sound, bool on)
        {
            if (sound == SfxSound.WaterSpray)
            {
                changes.Add(on);
            }
        }

        Sfx.LoopChanged += OnLoop;
        try
        {
            AudioSource source = null;
            Sfx.SetLoop(ref source, SfxSound.WaterSpray, null, true);
            Sfx.SetLoop(ref source, SfxSound.WaterSpray, null, false);
        }
        finally
        {
            Sfx.LoopChanged -= OnLoop;
        }

        CollectionAssert.AreEqual(new[] { true, false }, changes);
    }

    /// <summary>
    /// The menu sounds (#3594), the report stamp's (#3641) and the day's end whistle (#3688, heard
    /// while the clock stands) are UI sounds, the fight and the guards (#3590, #3591) are not.
    /// </summary>
    [Test]
    public void MenuSounds_AreUi_TheOthersNot()
    {
        var ui = new[] { SfxSound.UiClick, SfxSound.UiHover, SfxSound.Purchase, SfxSound.PurchaseDenied, SfxSound.ElectionWon, SfxSound.ElectionLost,
            SfxSound.ReportStamp, SfxSound.ReportCaught, SfxSound.ReportFalse, SfxSound.SuspicionUp, SfxSound.ShiftOver };
        foreach (SfxSound sound in System.Enum.GetValues(typeof(SfxSound)))
        {
            Assert.AreEqual(ui.Contains(sound), m_Library.Get(sound).Ui, sound.ToString());
        }
    }

    /// <summary>
    /// Against the HUD sounds (#3594): its fanfare plays at 0.55 with a peak of about 0.47, the
    /// tick lower still. The menu sounds stay in that range - well below the weapons - and the
    /// hover is the quietest of all.
    /// </summary>
    [Test]
    public void MenuSounds_AsQuietAsTheHud_TheHoverQuietest()
    {
        foreach (SfxSound sound in new[] { SfxSound.UiClick, SfxSound.Purchase, SfxSound.PurchaseDenied, SfxSound.ElectionWon, SfxSound.ElectionLost })
        {
            Assert.That(m_Library.Get(sound).Volume, Is.InRange(0.08f, 0.35f), sound.ToString());
            Assert.Less(m_Library.Get(SfxSound.UiHover).Volume, m_Library.Get(sound).Volume, $"hover below {sound}");
        }

        Assert.Less(m_Library.Get(SfxSound.UiClick).Volume, m_Library.Get(SfxSound.FistHit).Volume);
    }

    /// <summary>
    /// The day's end (#3688) blows the guards' whistle - the very clips of being caught - in the
    /// background: 2D, below the whistle of an arrest.
    /// </summary>
    [Test]
    public void DayEndWhistle_IsTheGuardsWhistle_InTheBackground()
    {
        SfxEntry whistle = m_Library.Get(SfxSound.ShiftOver);
        SfxEntry caught = m_Library.Get(SfxSound.Caught);
        CollectionAssert.AreEquivalent(caught.Clips, whistle.Clips, "the same whistle");
        Assert.IsTrue(whistle.Ui, "2D, heard while the time stands still");
        Assert.Less(whistle.Volume, caught.Volume, "quieter than being caught");
    }

    [Test]
    public void AClickGivesWay_ToTheTillOfTheSameFrame()
    {
        Assert.IsTrue(Sfx.UiGivesWay(SfxSound.UiClick, true));
        Assert.IsTrue(Sfx.UiGivesWay(SfxSound.UiHover, true));
        Assert.IsFalse(Sfx.UiGivesWay(SfxSound.UiClick, false), "alone it clicks");
        Assert.IsFalse(Sfx.UiGivesWay(SfxSound.Purchase, true), "the till always rings");
        Assert.IsFalse(Sfx.UiGivesWay(SfxSound.ElectionWon, true));

        // EditMode: one frame for the whole test.
        Assert.IsTrue(Sfx.PlayUi(SfxSound.Purchase));
        Assert.IsFalse(Sfx.PlayUi(SfxSound.UiClick), "no click on top of the till");
        Assert.IsTrue(Sfx.PlayUi(SfxSound.PurchaseDenied), "a nope is no click");
    }

    [TestCase(0.1f, 0.1f)]
    [TestCase(0.5f, 0.1f)]
    [TestCase(0.1f, 0.5f)]
    [TestCase(0.4f, 0f)]
    [TestCase(0f, 0.3f)]
    public void WebGl_TheUiSettingApplies_WhateverTheEffects(float sfx, float ui)
    {
        // The menu sounds' source carries master and UI slider (#3616), never the effects'.
        var data = new Settings.SettingsData { MainVolume = 0.5f, SFXVolume = sfx, UIVolume = ui };
        Assert.AreEqual(0.5f * ui, Settings.AudioChannels.SourceFactorOn(false, data, Settings.AudioChannel.Ui), 1e-5f);
    }

    [Test]
    public void AButtonThatCantBePressed_SaysNope()
    {
        var go = new GameObject("SfxTests Button", typeof(RectTransform), typeof(UnityEngine.UI.Button));
        try
        {
            var button = go.GetComponent<UnityEngine.UI.Button>();
            var sound = go.AddComponent<UiButtonSound>();
            var played = new List<SfxSound>();
            void OnPlayed(SfxSound s, int index, float pitch, Vector3 point) => played.Add(s);
            Sfx.Played += OnPlayed;
            try
            {
                button.interactable = false;
                sound.OnPointerClick(null);
                sound.OnPointerEnter(null);
            }
            finally
            {
                Sfx.Played -= OnPlayed;
            }

            CollectionAssert.AreEqual(new[] { SfxSound.PurchaseDenied }, played, "the nope, and no hover tick on a locked button");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    /// <summary>The counting table (#3592): a ballot filed right and one put on a wrong pile have a sound, the rest of its feedback none.</summary>
    [Test]
    public void CountingTable_RightAndWrong_TheRestSilent()
    {
        Assert.AreEqual(SfxSound.CountRight, BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.CountingFeedback.Filed));
        Assert.AreEqual(SfxSound.CountWrong, BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.CountingFeedback.WrongTray));
        foreach (PoliticalShift.BallotMiniGame.CountingFeedback feedback in System.Enum.GetValues(typeof(PoliticalShift.BallotMiniGame.CountingFeedback)))
        {
            if (feedback != PoliticalShift.BallotMiniGame.CountingFeedback.Filed && feedback != PoliticalShift.BallotMiniGame.CountingFeedback.WrongTray)
            {
                Assert.IsNull(BallotSounds.SoundFor(feedback), feedback.ToString());
            }
        }
    }

    /// <summary>
    /// The sounds of voting and counting (#3592) are on the table, 3D like the fight, and about as
    /// loud as the HUD's chime for a vote - the drop into the urn comes right after that chime.
    /// </summary>
    [Test]
    public void VotingSounds_OnTheTable_AsQuietAsTheChime()
    {
        foreach (SfxSound sound in new[] { SfxSound.PenScratch, SfxSound.BallotIntoUrn, SfxSound.CountRight, SfxSound.CountWrong,
                     SfxSound.PaperTake, SfxSound.PaperDown, SfxSound.PaperOnStack, SfxSound.UrnOpen, SfxSound.UrnClose })
        {
            SfxEntry entry = m_Library.Get(sound);
            Assert.IsFalse(entry.Ui, sound.ToString());
            Assert.That(entry.Volume, Is.InRange(0.1f, 0.35f), $"{sound}: about the HUD's level");
            Assert.LessOrEqual(entry.MaxDistance, 15f, $"{sound}: heard at the table, not across the hall");
        }
    }

    /// <summary>The paper (#3592): laid on the table or folded pats, back on the stack is paper on paper, a ballot sent away is silent.</summary>
    [Test]
    public void Paper_TableAndFoldedPat_StackIsFuller_SentAwaySilent()
    {
        Assert.AreEqual(SfxSound.PaperDown, BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.BallotState.OnTable));
        Assert.AreEqual(SfxSound.PaperDown, BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.BallotState.Folded));
        Assert.AreEqual(SfxSound.PaperOnStack, BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.BallotState.OnStack));
        Assert.IsNull(BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.BallotState.Done), "a ballot flying to its pile has the counting table's sound");
        Assert.IsNull(BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.BallotState.Dragging));
    }

    /// <summary>The lid of the urn (#3592) goes back on only for a box that was signed - not one taken away or left.</summary>
    [Test]
    public void UrnLid_BackOnOnlyWhenSigned()
    {
        Assert.AreEqual(SfxSound.UrnClose, BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.CountingSessionEnd.Signed));
        Assert.IsNull(BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.CountingSessionEnd.Interrupted));
        Assert.IsNull(BallotSounds.SoundFor(PoliticalShift.BallotMiniGame.CountingSessionEnd.Left));
    }
}
