using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Boards;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * The two boards in the storeroom (#3600): the cork board with the floor plan and the
 * whiteboard that is written for the day. Both are built into the room prefab, so what
 * is tested here is the wiring that a scene edit could silently break - and above all
 * that no word on either board is stuck in one language.
 */
public class StoreroomBoardTests
{
    private const string RoomPrefab = "Assets/Game/Prefabs/Rooms/Room_Management.prefab";
    private const string TableName = "Hud";

    private static GameObject Room()
    {
        var room = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefab);
        Assert.IsNotNull(room, RoomPrefab);
        return room;
    }

    private static StringTable Table(string code)
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(TableName);
        Assert.IsNotNull(collection, TableName);
        var table = collection.GetTable(new UnityEngine.Localization.LocaleIdentifier(code)) as StringTable;
        Assert.IsNotNull(table, code);
        return table;
    }

    [Test]
    public void BothBoards_AreInTheRoom()
    {
        var room = Room();
        Assert.IsNotNull(room.GetComponentInChildren<RoomPlanBoard>(true), "cork board");
        Assert.IsNotNull(room.GetComponentInChildren<DayBoard>(true), "whiteboard");
    }

    [Test]
    public void EveryKeyOnTheBoards_IsTranslatedInBothLanguages()
    {
        var room = Room();
        StringTable english = Table("en");
        StringTable german = Table("de");

        var keys = new List<string>();
        foreach (LocalizedLabels.Label label in room.GetComponentInChildren<RoomPlanBoard>(true).Labels)
        {
            Assert.IsNotNull(label.Text, "a label of the cork board has no text");
            keys.Add(label.Key);
        }

        foreach (LocalizedLabels.Label label in room.GetComponentInChildren<DayBoard>(true).Labels)
        {
            Assert.IsNotNull(label.Text, "a label of the whiteboard has no text");
            keys.Add(label.Key);
        }

        // the lines the whiteboard picks at run time belong to the same table
        keys.AddRange(new[]
        {
            "board_day_line", "board_hours", "board_bob", "party_red", "party_blue",
            "poster_slogan_red", "poster_claim_red", "poster_slogan_blue", "poster_claim_blue",
            DayBoard.PrintKey(BallotDifficulty.Normal), DayBoard.PrintKey(BallotDifficulty.Shuffled),
            DayBoard.PrintKey(BallotDifficulty.ShuffledCopy), DayBoard.HintKey(BallotDifficulty.Normal),
            DayBoard.HintKey(BallotDifficulty.Shuffled), DayBoard.HintKey(BallotDifficulty.ShuffledCopy),
        });

        Assert.Greater(keys.Count, 30, "the boards should carry every word as a key");
        foreach (string key in keys.Distinct())
        {
            Assert.IsNotEmpty(key, "a text on a board has no key and would stay English");
            foreach (var pair in new[] { new KeyValuePair<string, StringTable>("en", english), new KeyValuePair<string, StringTable>("de", german) })
            {
                StringTableEntry entry = pair.Value.GetEntry(key);
                Assert.IsNotNull(entry, $"{key} is missing in {pair.Key}");
                Assert.IsNotEmpty(entry.LocalizedValue, $"{key} is empty in {pair.Key}");
            }
        }
    }

    [Test]
    public void EveryTextOnTheBoards_IsFilledByCode()
    {
        var room = Room();
        var plan = room.GetComponentInChildren<RoomPlanBoard>(true);
        var day = room.GetComponentInChildren<DayBoard>(true);

        var bound = new HashSet<TMP_Text>();
        foreach (LocalizedLabels.Label label in plan.Labels) bound.Add(label.Text);
        foreach (LocalizedLabels.Label label in day.Labels) bound.Add(label.Text);
        foreach (TMP_Text text in day.RuntimeTexts()) bound.Add(text);

        foreach (var board in new Component[] { plan, day })
        {
            foreach (TMP_Text text in board.GetComponentsInChildren<TMP_Text>(true))
            {
                if (bound.Contains(text))
                {
                    continue;
                }

                // what is left may only be numbers: those read the same in every language
                Assert.IsTrue(text.text.All(c => char.IsDigit(c) || char.IsPunctuation(c) || char.IsWhiteSpace(c)),
                    $"{board.name}/{text.name} says \"{text.text}\" and nothing fills it - it would stay English");
            }
        }
    }

    [Test]
    public void TheWhiteboard_KnowsEveryPieceItHasToWrite()
    {
        var day = Room().GetComponentInChildren<DayBoard>(true);
        Assert.IsNotNull(day.DayLineText, "day line");
        Assert.IsNotNull(day.ElectionNameText, "election name");
        Assert.AreEqual(3, day.TimeTexts().Count(t => t != null), "three clock times");
        Assert.IsNotNull(day.HoursText, "hours line");
        Assert.AreEqual(3, day.BallotRows().Count(r => r != null && r.Root != null && r.Swatch != null && r.Name != null),
            "two party rows and the misprint");
        foreach (DayBoard.PartyCard card in day.Cards())
        {
            Assert.IsNotNull(card.PartyName, "party name");
            Assert.IsNotNull(card.Candidate, "candidate name");
            Assert.IsNotNull(card.Slogan, "poster slogan");
            Assert.IsNotNull(card.Claim, "poster claim");
            Assert.IsNotNull(card.Portrait, "campaign poster");
            var fitter = card.Portrait.GetComponent<UnityEngine.UI.AspectRatioFitter>();
            Assert.IsNotNull(fitter, "the poster has to keep its shape");
            Assert.AreEqual(0.9f / 1.26f, fitter.aspectRatio, 0.005f, "the poster hangs in the corridor at 0.90 x 1.26 m");
            Assert.Greater(card.Tinted.Count(g => g != null), 0, "something has to take the party's colour");
        }
    }

    [Test]
    public void TheMatchup_UsesThePostersFromTheCorridor()
    {
        Texture[] posters = Room().GetComponentInChildren<DayBoard>(true).Posters().ToArray();
        Assert.AreEqual(2, posters.Length, "one poster per party");

        string[] materials = { "Assets/Game/Art/Materials/M_GS_PosterRed.mat", "Assets/Game/Art/Materials/M_GS_PosterBlue.mat" };
        var corridor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Rooms/Room_Corridor.prefab");
        Assert.IsNotNull(corridor);
        var onTheWall = new HashSet<Material>();
        foreach (Renderer renderer in corridor.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null)
                {
                    onTheWall.Add(material);
                }
            }
        }

        for (int i = 0; i < materials.Length; i++)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(materials[i]);
            Assert.IsNotNull(material, materials[i]);
            Assert.IsTrue(onTheWall.Contains(material), materials[i] + " does not hang in the corridor");
            Texture pasted = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.mainTexture;
            Assert.IsNotNull(posters[i], "a party has no poster");
            Assert.AreEqual(pasted, posters[i], "the board shows a different picture than the corridor");
        }
    }

    [Test]
    public void TheCountingHours_RunOverMidnight()
    {
        Assert.AreEqual(6, DayBoard.CountingHours(20, 2));
        Assert.AreEqual(10, DayBoard.CountingHours(20, 6));
        Assert.AreEqual(24, DayBoard.CountingHours(20, 20));
        Assert.AreEqual("08:00", DayBoard.Clock(8));
        Assert.AreEqual("20:00", DayBoard.Clock(20));
    }

    [Test]
    public void EveryKindOfBallot_HasItsOwnTwoLines()
    {
        var difficulties = new[] { BallotDifficulty.Normal, BallotDifficulty.Shuffled, BallotDifficulty.ShuffledCopy };
        Assert.AreEqual(3, difficulties.Select(DayBoard.PrintKey).Distinct().Count());
        Assert.AreEqual(3, difficulties.Select(DayBoard.HintKey).Distinct().Count());
    }
}
