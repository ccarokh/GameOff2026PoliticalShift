using System.Linq;
using NUnit.Framework;
using PoliticalShift.Boards;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * The whiteboard by the punch clock at night (#3604): after the polling station closes it
 * shows the steps of the counting night instead of the hours of the day, in the same
 * lettering - built from a copy of the block "THE DAY", which itself stays as it was drawn.
 */
public class NightBoardTests
{
    private const string RoomPrefab = "Assets/Game/Prefabs/Rooms/Room_Management.prefab";

    private GameObject m_Room;

    [TearDown]
    public void TearDown()
    {
        if (m_Room != null)
        {
            PrefabUtility.UnloadPrefabContents(m_Room);
            m_Room = null;
        }
    }

    private NightBoard Board()
    {
        m_Room = PrefabUtility.LoadPrefabContents(RoomPrefab);
        NightBoard night = m_Room.GetComponentInChildren<NightBoard>(true);
        Assert.IsNotNull(night, "the night board sits on the whiteboard");
        return night;
    }

    [Test]
    public void TheNightBoard_SitsOnTheWhiteboard_WithTheBlockOfTheDay()
    {
        NightBoard night = Board();
        Assert.IsNotNull(night.GetComponent<DayBoard>(), "beside the DayBoard");
        Assert.IsNotNull(night.DayBlock, "it knows the block THE DAY");
        Assert.AreEqual("TheDay", night.DayBlock.name);
    }

    [TestCase(true, 100f, 420f, false)]
    [TestCase(false, 0f, 420f, false)]
    [TestCase(false, 300f, 420f, false)]
    [TestCase(false, 420f, 420f, true)]
    [TestCase(false, 600f, 420f, true)]
    public void ShowsNight_OnlyOnceThePollingStationHasClosed(bool votingOpen, float elapsed, float votingEnd, bool night)
    {
        Assert.AreEqual(night, NightBoard.ShowsNight(votingOpen, elapsed, votingEnd));
    }

    [Test]
    public void EveryNightKey_IsTranslated_AndTheBoardsLetteringHasEveryCharacter()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        Assert.IsNotNull(collection);
        TMP_FontAsset font = Board().DayBlock.GetComponentsInChildren<TMP_Text>(true).First().font;
        Assert.IsNotNull(font);

        foreach (string code in new[] { "en", "de" })
        {
            var table = (StringTable)collection.GetTable(code);
            Assert.IsNotNull(table, code);
            foreach (string key in NightBoard.NightKeys())
            {
                StringTableEntry entry = table.GetEntry(key);
                Assert.IsNotNull(entry, $"{key} is missing in {code}");
                Assert.IsNotEmpty(entry.LocalizedValue, $"{key} is empty in {code}");
                string text = entry.LocalizedValue.Replace("{0}", "G");
                Assert.IsTrue(font.HasCharacters(text, out var missing), $"{key} ({code}): \"{text}\" has letters the board can't write: {string.Join(" ", missing ?? new System.Collections.Generic.List<char>())}");
            }
        }
    }

    [Test]
    public void TheNightBlock_FourStepsUnderEachOther_TheRulesUnderThem_OnTheBoard()
    {
        NightBoard night = Board();
        int dayChildren = night.DayBlock.childCount;
        night.Build();
        RectTransform block = night.NightBlock;
        Assert.IsNotNull(block, "built");
        Assert.AreEqual(dayChildren, night.DayBlock.childCount, "THE DAY stays as it was drawn");

        float Y(string name) => ((RectTransform)block.Find(name)).anchoredPosition.y;
        for (int i = 1; i <= 4; i++)
        {
            Assert.IsNotNull(block.Find($"Number{i}"), $"number {i}");
            Assert.IsNotNull(block.Find($"Step{i}"), $"step {i}");
            Assert.IsNotNull(block.Find($"Note{i}"), $"note {i}");
        }

        for (int i = 2; i <= 4; i++)
        {
            Assert.Less(Y($"Step{i}"), Y($"Step{i - 1}"), $"step {i} under step {i - 1}");
        }

        Assert.AreEqual(4, block.Cast<Transform>().Count(t => t.name == "Dot"), "a dot for every step");
        Assert.AreEqual(3, block.Cast<Transform>().Count(t => t.name == "Rail"), "a rail between every two");
        Assert.Less(Y("Supervisor"), Y("Note4"), "the supervisor's rule under the steps");
        Assert.Less(Y("Warn"), Y("Supervisor"), "the warning key under it");

        var surface = (RectTransform)block.parent.Find("Surface");
        float bottom = surface.anchoredPosition.y - surface.sizeDelta.y;
        var warn = (RectTransform)block.Find("Warn");
        Assert.Greater(warn.anchoredPosition.y - warn.sizeDelta.y, bottom, "everything stays on the board");
    }

    [Test]
    public void SetNight_SwapsTheBlocks()
    {
        NightBoard night = Board();
        night.SetNight(true);
        Assert.IsFalse(night.DayBlock.gameObject.activeSelf, "THE DAY away at night");
        Assert.IsTrue(night.NightBlock.gameObject.activeSelf, "TONIGHT up");

        night.SetNight(false);
        Assert.IsTrue(night.DayBlock.gameObject.activeSelf, "THE DAY back in the morning");
        Assert.IsFalse(night.NightBlock.gameObject.activeSelf);
    }
}
