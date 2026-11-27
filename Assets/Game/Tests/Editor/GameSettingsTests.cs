using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/**
 * The candidates and the default party in GameSettings (#3474), and what the game
 * shows without a GameManager (GameManager.CandidateNameOf / PartyColorOf).
 */
public class GameSettingsTests
{
    private GameSettings m_Settings;

    [SetUp]
    public void SetUp()
    {
        m_Settings = ScriptableObject.CreateInstance<GameSettings>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Settings);
    }

    [Test]
    public void NewAsset_HasTheDefaults()
    {
        Assert.AreEqual(GameSettings.FallbackParty, m_Settings.DefaultParty);
        Assert.AreEqual(GameSettings.DefaultRedName, m_Settings.CandidateName(Party.Red));
        Assert.AreEqual(GameSettings.DefaultBlueName, m_Settings.CandidateName(Party.Blue));
        Assert.AreEqual(GameSettings.DefaultRedColor, m_Settings.PartyColor(Party.Red));
        Assert.AreEqual(GameSettings.DefaultBlueColor, m_Settings.PartyColor(Party.Blue));
    }

    [Test]
    public void NewAsset_HasThePlayerHealthDefaults()
    {
        // #3469: 3 hits, forgotten after 10 quiet seconds, a knock-out costs 60 game minutes.
        Assert.AreEqual(3, m_Settings.PlayerHitsToKnockOut);
        Assert.AreEqual(10f, m_Settings.PlayerHitResetSeconds);
        Assert.AreEqual(60f, m_Settings.PlayerKnockOutGameMinutes);
    }

    [Test]
    public void CandidateName_IsTheValueOfTheAsset()
    {
        SetName("m_Blue", "Vamp Vlad");

        Assert.AreEqual("Vamp Vlad", m_Settings.CandidateName(Party.Blue));
        Assert.AreEqual(GameSettings.DefaultRedName, m_Settings.CandidateName(Party.Red));
    }

    [Test]
    public void CandidateName_Empty_FallsBackToTheDefault()
    {
        SetName("m_Red", "  ");

        Assert.AreEqual(GameSettings.DefaultRedName, m_Settings.CandidateName(Party.Red));
    }

    [Test]
    public void WithoutGameManager_TheDefaultsAreShown()
    {
        Assume.That(GameManager.Instance, Is.Null, "a GameManager is running");

        Assert.AreEqual(GameSettings.DefaultRedName, GameManager.CandidateNameOf(Party.Red));
        Assert.AreEqual(GameSettings.DefaultBlueColor, GameManager.PartyColorOf(Party.Blue));
    }

    private void SetName(string candidate, string name)
    {
        var serialized = new SerializedObject(m_Settings);
        serialized.FindProperty(candidate).FindPropertyRelative("Name").stringValue = name;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
