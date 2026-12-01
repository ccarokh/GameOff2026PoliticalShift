using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Cola;
using PoliticalShift.Duels;
using PoliticalShift.EndScreen;
using PoliticalShift.Savegame;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;

/**
 * The duels (#3512): every election another pair of candidates, drawn in a shuffled order,
 * and a side drawn for the player with it. The rotation, what it does to the GameManager
 * (names, party, a restart keeps the duel), the savegame, the ticker, the vending machine
 * and the duels set up in the GameSettings - every line in both languages, and every poster
 * and shelf line fitting its place.
 */
public class DuelTests
{
    private const string SettingsPath = "Assets/Config/Game/GameSettings.asset";
    private const string CorridorPath = "Assets/Game/Prefabs/Rooms/Room_Corridor.prefab";
    private const string ManagementPath = "Assets/Game/Prefabs/Rooms/Room_Management.prefab";
    private static readonly string[] Locales = { "en", "de" };

    /// <summary>Random numbers that walk through a fixed list again and again.</summary>
    private static System.Func<float> Rolls(params float[] values)
    {
        int i = 0;
        return () => values[i++ % values.Length];
    }

    #region Rotation

    [Test]
    public void Begin_DrawsEveryDuelOnce_AndStandsOnTheFirst()
    {
        var rotation = new DuelRotation();
        rotation.Begin(7, Rolls(0.3f, 0.9f, 0.1f, 0.6f));

        Assert.AreEqual(0, rotation.Position);
        CollectionAssert.AreEquivalent(Enumerable.Range(0, 7), rotation.Order);
        Assert.AreEqual(7, rotation.Targets.Count);
        Assert.AreEqual(rotation.Order[0], rotation.Duel);
        Assert.IsTrue(rotation.Fits(7));
        Assert.IsFalse(rotation.Fits(6));
    }

    [Test]
    public void Advance_GoesThroughTheOrder_ThenShufflesWithoutRepeatingTheLast()
    {
        var rotation = new DuelRotation();
        System.Func<float> random = Rolls(0.71f, 0.12f, 0.44f, 0.93f, 0.05f, 0.58f, 0.33f);
        rotation.Begin(7, random);
        var first = new List<int>(rotation.Order);

        var seen = new List<int> { rotation.Duel };
        for (int day = 1; day < 7; day++)
        {
            rotation.Advance(7, random);
            seen.Add(rotation.Duel);
        }

        CollectionAssert.AreEqual(first, seen, "the first seven days are the drawn order");
        int last = rotation.Duel;

        // Thirty more rounds: never the same duel twice in a row across the reshuffle.
        for (int round = 0; round < 30; round++)
        {
            rotation.Advance(7, random);
            Assert.AreEqual(0, rotation.Position, "a new order starts at its first place");
            Assert.AreNotEqual(last, rotation.Duel, "the duel that just ran does not open the new order");
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 7), rotation.Order);
            for (int day = 1; day < 7; day++)
            {
                rotation.Advance(7, random);
            }

            last = rotation.Duel;
        }
    }

    [Test]
    public void Targets_AreDrawnPerDuel_BothSidesCome()
    {
        var rotation = new DuelRotation();
        rotation.Begin(4, Rolls(0.1f, 0.2f, 0.3f, 0.1f, 0.9f, 0.2f, 0.7f));
        CollectionAssert.Contains(rotation.Targets, Party.Red);
        CollectionAssert.Contains(rotation.Targets, Party.Blue);
    }

    [Test]
    public void Advance_WithoutAFittingOrder_StartsOver()
    {
        var rotation = new DuelRotation();
        rotation.Advance(5, Rolls(0.5f));
        Assert.AreEqual(0, rotation.Position);
        Assert.IsTrue(rotation.Fits(5));

        rotation.Advance(3, Rolls(0.5f));
        Assert.IsTrue(rotation.Fits(3), "another number of duels draws a new order");
    }

    [Test]
    public void Restore_TakesAValidOrder_RejectsBrokenOnes()
    {
        var rotation = new DuelRotation();
        Assert.IsTrue(rotation.Restore(new[] { 2, 0, 1 }, new[] { 1, 0, 1 }, 1, 3));
        Assert.AreEqual(0, rotation.Duel);
        Assert.AreEqual(Party.Red, rotation.Target);

        Assert.IsFalse(rotation.Restore(new[] { 2, 2, 1 }, new[] { 1, 0, 1 }, 1, 3), "a duel twice");
        Assert.IsFalse(rotation.HasDuel);
        Assert.IsFalse(rotation.Restore(new[] { 2, 0, 1 }, new[] { 1, 5, 1 }, 1, 3), "a side that is no party");
        Assert.IsFalse(rotation.Restore(new[] { 2, 0, 1 }, new[] { 1, 0, 1 }, 3, 3), "a place outside the order");
        Assert.IsFalse(rotation.Restore(new[] { 1, 0 }, new[] { 1, 0 }, 0, 3), "another number of duels");
        Assert.IsFalse(rotation.Restore(new int[0], new int[0], -1, 3), "a savegame from before the duels");
    }

    #endregion

    #region Ticker

    [Test]
    public void Ticker_RunsTheDuelsOwnJokesOnlyInThatDuel()
    {
        var mine = new Duel { Id = "a", TickerKeys = new[] { "joke_03", "duel_a_ticker_01" } };
        var other = new Duel { Id = "b", TickerKeys = new[] { "duel_b_ticker_01" } };
        var duels = new[] { mine, other };

        List<string> inMine = DuelTicker.Keys(duels, mine, 5);
        List<string> inOther = DuelTicker.Keys(duels, other, 5);

        CollectionAssert.Contains(inMine, "joke_03");
        CollectionAssert.Contains(inMine, "duel_a_ticker_01");
        CollectionAssert.DoesNotContain(inMine, "duel_b_ticker_01");
        CollectionAssert.DoesNotContain(inOther, "joke_03", "a duel's own joke stays out of the others");
        CollectionAssert.Contains(inOther, "joke_01");
        Assert.AreEqual(inOther.Count, inOther.Distinct().Count());
    }

    [Test]
    public void Ticker_WithoutDuels_RunsEveryGeneralJoke()
    {
        List<string> keys = DuelTicker.Keys(null, null, 25);
        Assert.AreEqual(25, keys.Count);
        Assert.AreEqual("joke_01", keys[0]);
        Assert.AreEqual("joke_25", keys[24]);
    }

    #endregion

    #region GameManager

    private GameObject m_Object;
    private GameManager m_Manager;
    private GameSettings m_Settings;

    [TearDown]
    public void TearDown()
    {
        if (m_Object != null)
        {
            Object.DestroyImmediate(m_Object);
        }

        if (m_Settings != null)
        {
            Object.DestroyImmediate(m_Settings);
        }
    }

    /// <summary>A bare GameManager with settings that hold <paramref name="duels"/>.</summary>
    private void MakeManager(params Duel[] duels)
    {
        m_Settings = ScriptableObject.CreateInstance<GameSettings>();
        typeof(GameSettings).GetField("m_Duels", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(m_Settings, duels);

        m_Object = new GameObject("DuelTests");
        m_Manager = m_Object.AddComponent<GameManager>();
        var serialized = new SerializedObject(m_Manager);
        serialized.FindProperty("m_Settings").objectReferenceValue = m_Settings;
        serialized.FindProperty("m_GameSceneName").stringValue = "__NoSuchScene__";
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private void StartDay(LevelStart start)
    {
        MethodInfo startDay = typeof(GameManager).GetMethod("StartDay", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(startDay, "GameManager.StartDay(LevelStart) was renamed - update this test.");
        startDay.Invoke(m_Manager, new object[] { start });
    }

    private static Duel Pair(string id, string red, string blue)
    {
        return new Duel
        {
            Id = id,
            Red = new DuelCandidate { Name = red, ColaKey = "cola_black", SloganKey = id + "_s", ClaimKey = id + "_c" },
            Blue = new DuelCandidate { Name = blue, ColaKey = "cola_yellow" },
        };
    }

    [Test]
    public void NewCampaign_DrawsADuel_TheNamesAndThePartyFollowIt()
    {
        MakeManager(Pair("a", "Red A", "Blue A"), Pair("b", "Red B", "Blue B"));
        var instance = typeof(GameManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
        GameManager before = GameManager.Instance;
        instance.SetValue(null, m_Manager);
        try
        {
            StartDay(LevelStart.NewCampaign);

            Duel duel = m_Manager.Duel;
            Assert.IsNotNull(duel);
            Assert.AreEqual(m_Manager.Campaign.Duels.Target, m_Manager.PlayerParty);
            Assert.AreEqual(duel.Red.Name, GameManager.CandidateNameOf(Party.Red));
            Assert.AreEqual(duel.Blue.Name, GameManager.CandidateNameOf(Party.Blue));
            Assert.AreSame(duel.Red, GameManager.CandidateOf(Party.Red));
            Assert.AreEqual("cola_black", ColaHud.FlavorKey(ColaFlavor.Red));
            Assert.AreEqual("cola_yellow", ColaHud.FlavorKey(ColaFlavor.Blue));

            // The same day again keeps duel and side; the next day draws the other duel.
            Party party = m_Manager.PlayerParty;
            StartDay(LevelStart.RetryDay);
            Assert.AreSame(duel, m_Manager.Duel);
            Assert.AreEqual(party, m_Manager.PlayerParty);

            StartDay(LevelStart.NextDay);
            Assert.AreNotSame(duel, m_Manager.Duel, "two duels: the next day brings the other one");
            Assert.AreEqual(m_Manager.Campaign.Duels.Target, m_Manager.PlayerParty);
        }
        finally
        {
            instance.SetValue(null, before);
        }
    }

    [Test]
    public void WithoutDuels_NamesAndPartyStayAsTheyWere()
    {
        MakeManager();
        var instance = typeof(GameManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
        GameManager before = GameManager.Instance;
        instance.SetValue(null, m_Manager);
        try
        {
            m_Manager.PlayerParty = Party.Blue;
            StartDay(LevelStart.NewCampaign);

            Assert.IsNull(m_Manager.Duel);
            Assert.AreEqual(Party.Blue, m_Manager.PlayerParty);
            Assert.AreEqual(GameSettings.DefaultRedName, GameManager.CandidateNameOf(Party.Red));
            Assert.AreEqual("cola_red", ColaHud.FlavorKey(ColaFlavor.Red));
            Assert.AreEqual(ColaShelfLabels.BlueKey2, ColaShelfLabels.KeyOf(Party.Blue, 1));
        }
        finally
        {
            instance.SetValue(null, before);
        }
    }

    #endregion

    #region Savegame

    [Test]
    public void Savegame_KeepsTheOrderTheSidesAndThePlace()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.Record(ElectionOutcome.Won);
        campaign.Duels.Begin(7, Rolls(0.2f, 0.8f, 0.4f, 0.6f, 0.9f));
        campaign.Duels.Advance(7, Rolls(0.5f));

        CampaignSaveData data = CampaignSave.Create(Party.Blue, campaign, 12, null);
        Assert.IsTrue(CampaignSave.TryParse(CampaignSave.ToJson(data), out CampaignSaveData read, out _, out _));

        var restored = new DuelRotation();
        Assert.IsTrue(restored.Restore(read.DuelOrder, read.DuelTargets, read.DuelPosition, 7));
        CollectionAssert.AreEqual(campaign.Duels.Order, restored.Order);
        CollectionAssert.AreEqual(campaign.Duels.Targets, restored.Targets);
        Assert.AreEqual(1, restored.Position);
    }

    [Test]
    public void Savegame_FromBeforeTheDuels_StillLoads_AndDrawsANewOrder()
    {
        const string old = "{\"Version\":1,\"Party\":\"Red\",\"Results\":[\"Won\"],\"Money\":3,\"Items\":[],\"Election\":2,\"HighestElection\":2,\"HeadStartAdjustment\":0,\"Completed\":false}";
        Assert.IsTrue(CampaignSave.TryParse(old, out CampaignSaveData data, out _, out _));
        Assert.AreEqual(-1, data.DuelPosition);

        var rotation = new DuelRotation();
        Assert.IsFalse(rotation.Restore(data.DuelOrder, data.DuelTargets, data.DuelPosition, 7));
        rotation.Advance(7, Rolls(0.4f));
        Assert.IsTrue(rotation.Fits(7));
    }

    #endregion

    #region The duels of the game

    private static GameSettings GameSettingsAsset()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        Assert.IsNotNull(settings, SettingsPath);
        return settings;
    }

    private static IEnumerable<(string Id, Party Side, DuelCandidate Candidate)> Candidates(GameSettings settings)
    {
        foreach (Duel duel in settings.Duels)
        {
            yield return (duel.Id, Party.Red, duel.Red);
            yield return (duel.Id, Party.Blue, duel.Blue);
        }
    }

    [Test]
    public void TheGame_HasTheEightDuels()
    {
        GameSettings settings = GameSettingsAsset();
        CollectionAssert.AreEquivalent(
            new[] { "don-joey", "don-rocket", "fritz-olaf", "fritz-mutti", "vlad", "pong-bear", "don-vlad", "zlaude-chatgbt" },
            settings.Duels.Select(d => d.Id));
    }

    [Test]
    public void EveryDuel_HasNamesPostersAndCans()
    {
        var problems = new List<string>();
        foreach (var (id, side, candidate) in Candidates(GameSettingsAsset()))
        {
            if (string.IsNullOrWhiteSpace(candidate.Name)) problems.Add($"{id}/{side}: no name");
            if (candidate.Poster == null) problems.Add($"{id}/{side}: no poster");
            else if (candidate.Poster.width * 7 != candidate.Poster.height * 5) problems.Add($"{id}/{side}: poster not 5:7 ({candidate.Poster.width} x {candidate.Poster.height})");
            if (candidate.ShelfKeys == null || candidate.ShelfKeys.Length != 2) problems.Add($"{id}/{side}: not two shelf lines");
            if (candidate.CanColor.a < 0.99f) problems.Add($"{id}/{side}: can colour is see-through");
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void EveryLineOfTheDuels_HasATextInEnglishAndGerman()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        var problems = new List<string>();
        GameSettings settings = GameSettingsAsset();
        var keys = new List<(string Where, string Key)>();
        foreach (var (id, side, c) in Candidates(settings))
        {
            keys.Add(($"{id}/{side} slogan", c.SloganKey));
            keys.Add(($"{id}/{side} claim", c.ClaimKey));
            keys.Add(($"{id}/{side} can", c.ColaKey));
            foreach (string shelf in c.ShelfKeys) keys.Add(($"{id}/{side} shelf", shelf));
        }

        foreach (Duel duel in settings.Duels)
        {
            foreach (string ticker in duel.TickerKeys) keys.Add(($"{duel.Id} ticker", ticker));
        }

        keys.Add(("shift screen", "shift_rig_for"));
        foreach (string code in Locales)
        {
            StringTable table = collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
            foreach (var (where, key) in keys)
            {
                StringTableEntry entry = string.IsNullOrEmpty(key) ? null : table.GetEntry(key);
                if (entry == null || string.IsNullOrWhiteSpace(entry.Value))
                {
                    problems.Add($"{code}: {where} \"{key}\" has no text");
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    /// <summary>The widest a text gets at the smallest size its autosizing allows.</summary>
    private static float WidthAtMinimum(TMP_Text text, string value)
    {
        float size = text.fontSize;
        bool auto = text.enableAutoSizing;
        text.enableAutoSizing = false;
        text.fontSize = text.fontSizeMin;
        float width = text.GetPreferredValues(value).x;
        text.fontSize = size;
        text.enableAutoSizing = auto;
        return width;
    }

    private static string Text(StringTable table, string key)
    {
        StringTableEntry entry = table.GetEntry(key);
        return entry != null ? entry.Value : string.Empty;
    }

    /// <summary>A copy of a room prefab to measure in, so the asset itself is never touched.</summary>
    private readonly List<GameObject> m_Copies = new();

    private GameObject Copy(string path)
    {
        var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        m_Copies.Add(copy);
        return copy;
    }

    [TearDown]
    public void DestroyCopies()
    {
        foreach (GameObject copy in m_Copies)
        {
            if (copy != null)
            {
                Object.DestroyImmediate(copy);
            }
        }

        m_Copies.Clear();
    }

    [Test]
    public void EveryPosterLine_FitsThePosterInBothLanguages()
    {
        GameObject corridor = Copy(CorridorPath);
        GameObject management = Copy(ManagementPath);
        DuelPoster poster = corridor.GetComponentsInChildren<DuelPoster>(true).First();
        Transform card = management.GetComponentsInChildren<Transform>(true).First(t => t.name == "CardYou").Find("Poster");
        var places = new[]
        {
            ("corridor name", poster.NameText, 0), ("corridor slogan", poster.SloganText, 1), ("corridor claim", poster.ClaimText, 2),
            ("board name", card.Find("Name").GetComponent<TMP_Text>(), 0), ("board slogan", card.Find("Slogan").GetComponent<TMP_Text>(), 1),
            ("board claim", card.Find("Claim").GetComponent<TMP_Text>(), 2),
        };

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        var problems = new List<string>();
        foreach (string code in Locales)
        {
            StringTable table = collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
            foreach (var (id, side, c) in Candidates(GameSettingsAsset()))
            {
                string[] lines = { c.Name.ToUpperInvariant(), Text(table, c.SloganKey).ToUpperInvariant(), Text(table, c.ClaimKey).ToUpperInvariant() };
                foreach (var (where, text, line) in places)
                {
                    float width = WidthAtMinimum(text, lines[line]);
                    float room = ((RectTransform)text.transform).rect.width;
                    if (width > room)
                    {
                        problems.Add($"{code} {id}/{side} {where}: \"{lines[line]}\" is {width:F0} wide, room {room:F0}");
                    }
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void EveryShelfLine_FitsItsStripInBothLanguages()
    {
        GameObject corridor = Copy(CorridorPath);
        ColaShelfLabels shelves = corridor.GetComponentsInChildren<ColaShelfLabels>(true).First();
        Assert.AreEqual(2, shelves.RedLabels.Length);
        Assert.AreEqual(2, shelves.BlueLabels.Length);

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        var problems = new List<string>();
        foreach (string code in Locales)
        {
            StringTable table = collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
            foreach (var (id, side, c) in Candidates(GameSettingsAsset()))
            {
                TMP_Text[] labels = side == Party.Red ? shelves.RedLabels : shelves.BlueLabels;
                for (int row = 0; row < 2; row++)
                {
                    string value = Text(table, c.ShelfKeys[row]);
                    float width = WidthAtMinimum(labels[row], value);
                    float room = ((RectTransform)labels[row].transform).rect.width;
                    if (width > room)
                    {
                        problems.Add($"{code} {id}/{side} row {row + 1}: \"{value}\" is {width:F0} wide, room {room:F0}");
                    }
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void TheShelfLabels_AreNoLongerWrittenByTheCorridor()
    {
        var corridor = AssetDatabase.LoadAssetAtPath<GameObject>(CorridorPath);
        LocalizedLabels labels = corridor.GetComponent<LocalizedLabels>();
        string[] shelfKeys = { "cola_red_1", "cola_red_2", "cola_blue_1", "cola_blue_2" };
        Assert.IsFalse(labels.Labels.Any(l => shelfKeys.Contains(l.Key)), "two components would fight over the same text");
    }

    #endregion
}
