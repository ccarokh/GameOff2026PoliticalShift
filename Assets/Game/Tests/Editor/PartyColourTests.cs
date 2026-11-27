using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Counting;
using PoliticalShift.Duels;
using PoliticalShift.EndScreen;
using PoliticalShift.Voters;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * The duels' party colours (#3512): every candidate brings the colour field of his poster, and
 * everything that showed red and blue shows it while his duel runs - Olaf against Fritz is red
 * against black. HUD and ballot ask GameManager.PartyColorOf; the decoration (PartyTint), the
 * counting trays, the yard signs, the campaign stands (DuelStand) and the billboard
 * (DuelBillboard) are painted with it. Without a duel the scene keeps its red and blue.
 */
public class PartyColourTests
{
    private const string SettingsPath = "Assets/Game/Settings/GameSettings.asset";
    private const string ExteriorPath = "Assets/Game/Prefabs/World/Exterior.prefab";
    private const string EnvironmentPath = "Assets/Game/Prefabs/World/Environment.prefab";
    private const string OutdoorFontPath = "Assets/Game/Art/Fonts/BoardText SDF.asset";
    private static readonly string[] Locales = { "en", "de" };

    /// <summary>Room prefabs whose red and blue are the parties' - all of it must follow the duel.</summary>
    private static readonly string[] DecoratedPrefabs =
    {
        "Assets/Game/Prefabs/Rooms/Room_Corridor.prefab", "Assets/Game/Prefabs/Rooms/Room_Counting.prefab",
        "Assets/Game/Prefabs/Rooms/Room_Management.prefab", EnvironmentPath,
    };

    /// <summary>
    /// Red and blue that are no party: the costume rack's costumes come in all colours (red,
    /// yellow, blue, green ...). The guard room's mugs, pens and binders are not checked at all.
    /// </summary>
    private static readonly string[] NotParties = { "CostumeRack" };

    private GameObject m_Object;
    private GameManager m_Manager;
    private GameSettings m_Settings;
    private GameManager m_Before;
    private bool m_SavedBefore;
    private readonly List<Object> m_Owned = new();

    [TearDown]
    public void TearDown()
    {
        if (m_SavedBefore)
        {
            typeof(GameManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).SetValue(null, m_Before);
            m_SavedBefore = false;
        }

        foreach (Object owned in m_Owned)
        {
            if (owned != null)
            {
                Object.DestroyImmediate(owned);
            }
        }

        m_Owned.Clear();
        if (m_Object != null) Object.DestroyImmediate(m_Object);
        if (m_Settings != null) Object.DestroyImmediate(m_Settings);
        m_Manager = null;
    }

    /// <summary>A running GameManager whose settings hold <paramref name="duels"/>, the first drawn.</summary>
    private void Run(params Duel[] duels)
    {
        m_Settings = ScriptableObject.CreateInstance<GameSettings>();
        typeof(GameSettings).GetField("m_Duels", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(m_Settings, duels);
        m_Object = new GameObject("PartyColourTests");
        m_Manager = m_Object.AddComponent<GameManager>();
        var serialized = new SerializedObject(m_Manager);
        serialized.FindProperty("m_Settings").objectReferenceValue = m_Settings;
        serialized.FindProperty("m_GameSceneName").stringValue = "__NoSuchScene__";
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (!m_SavedBefore)
        {
            m_Before = GameManager.Instance;
            m_SavedBefore = true;
        }

        typeof(GameManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).SetValue(null, m_Manager);
        if (duels.Length > 0)
        {
            typeof(GameManager).GetMethod("StartDay", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m_Manager, new object[] { LevelStart.NewCampaign });
        }
    }

    private static Duel Olaf_Fritz()
    {
        return new Duel
        {
            Id = "fritz-olaf",
            Red = new DuelCandidate { Name = "Forgetful Olaf", PartyColor = new Color32(0xE3, 0x00, 0x0F, 0xFF), PartyKey = "party_red" },
            Blue = new DuelCandidate { Name = "Blackrock Fritz", PartyColor = new Color32(0x1C, 0x1C, 0x1C, 0xFF), PartyKey = "party_black" },
        };
    }

    private static GameSettings GameSettingsAsset()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
        Assert.IsNotNull(settings, SettingsPath);
        return settings;
    }

    private static string Hex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);

    #region The colours of the duels

    [Test]
    public void EveryCandidate_HasThePartyColourOfHisPoster_AndItsName()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        var problems = new List<string>();
        foreach (Duel duel in GameSettingsAsset().Duels)
        {
            foreach (var (side, candidate) in new[] { (Party.Red, duel.Red), (Party.Blue, duel.Blue) })
            {
                string where = $"{duel.Id}/{side} ({candidate.Name})";
                if (candidate.PartyColor.a < 0.99f)
                {
                    problems.Add($"{where}: no party colour");
                    continue;
                }

                // The colour field of the poster, below the oval (the exported art has no lettering).
                Texture2D readable = Recolor.PaletteRecolor.ReadBack(candidate.Poster);
                Color32 field = readable.GetPixelBilinear(0.5f, 0.2f);
                Object.DestroyImmediate(readable);
                if (!Recolor.PaletteRecolor.Near(field, candidate.PartyColor, 2))
                {
                    problems.Add($"{where}: party colour {Hex(candidate.PartyColor)}, poster field {Hex(field)}");
                }

                foreach (string code in Locales)
                {
                    StringTable table = collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
                    if (string.IsNullOrEmpty(candidate.PartyKey) || string.IsNullOrWhiteSpace(table.GetEntry(candidate.PartyKey)?.Value))
                    {
                        problems.Add($"{code}: {where} party name \"{candidate.PartyKey}\" has no text");
                    }
                }
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void OlafAgainstFritz_IsRedAgainstBlack_AndMuttiAgainstFritzBlackAgainstBlack()
    {
        Duel[] duels = GameSettingsAsset().Duels.ToArray();
        Duel olaf = duels.First(d => d.Id == "fritz-olaf");
        Assert.AreEqual("party_red", olaf.Red.PartyKey);
        Assert.AreEqual("party_black", olaf.Blue.PartyKey);
        Assert.Less(olaf.Blue.PartyColor.grayscale, 0.15f, "Fritz is black");
        Assert.Greater(olaf.Red.PartyColor.r, 0.8f, "Olaf is red");

        // Decided 28.11.: both black, told apart by name and place only.
        Duel mutti = duels.First(d => d.Id == "fritz-mutti");
        Assert.AreEqual("party_black", mutti.Red.PartyKey);
        Assert.AreEqual("party_black", mutti.Blue.PartyKey);
        Assert.AreEqual(mutti.Red.PartyColor, mutti.Blue.PartyColor);

        Assert.AreEqual("party_yellow", duels.First(d => d.Id == "pong-bear").Blue.PartyKey);
    }

    [Test]
    public void PartyColour_IsTheDuels_ElseThePlaces()
    {
        Run(Olaf_Fritz());
        Assert.AreEqual(Hex(new Color32(0xE3, 0x00, 0x0F, 0xFF)), Hex(GameManager.PartyColorOf(Party.Red)));
        Assert.AreEqual(Hex(new Color32(0x1C, 0x1C, 0x1C, 0xFF)), Hex(GameManager.PartyColorOf(Party.Blue)));
        Assert.AreEqual("party_black", GameManager.PartyNameKeyOf(Party.Blue));

        // A candidate without a colour of his own stands in the place's.
        m_Manager.Duel.Blue.PartyColor = Color.clear;
        m_Manager.Duel.Blue.PartyKey = string.Empty;
        Assert.AreEqual(m_Settings.PartyColor(Party.Blue), GameManager.PartyColorOf(Party.Blue));
        Assert.AreEqual("party_blue", GameManager.PartyNameKeyOf(Party.Blue));
    }

    [Test]
    public void WithoutADuel_ThePartiesAreRedAndBlue()
    {
        Run();
        Assert.AreEqual(m_Settings.PartyColor(Party.Red), GameManager.PartyColorOf(Party.Red));
        Assert.AreEqual("party_red", GameManager.PartyNameKeyOf(Party.Red));
        Assert.AreEqual("party_blue", GameManager.PartyNameKeyOf(Party.Blue));
    }

    #endregion

    #region Decoration

    [Test]
    public void EveryPartyColouredPiece_OfTheRooms_FollowsTheDuel()
    {
        var problems = new List<string>();
        int pieces = 0;
        foreach (string path in DecoratedPrefabs)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var covered = new HashSet<(Renderer, int, Party)>();
            foreach (PartyTint tint in root.GetComponentsInChildren<PartyTint>(true))
            {
                foreach (PartyTint.Slot slot in tint.Slots)
                {
                    covered.Add((slot.Renderer, slot.Material, slot.Party));
                }
            }

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (NotParties.Any(name => renderer.GetComponentsInParent<Transform>(true).Any(t => t.name == name)))
                {
                    continue;
                }

                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].name.StartsWith("M_GS_Party"))
                    {
                        continue;
                    }

                    pieces++;
                    Party party = materials[i].name.Contains("Red") ? Party.Red : Party.Blue;
                    if (!covered.Contains((renderer, i, party)))
                    {
                        problems.Add($"{path}: {renderer.name} [{i}] stays {party} in every duel");
                    }
                }
            }
        }

        Assert.Greater(pieces, 10, "the check-in desk, vending machine, counting papers, cap and yard signs");
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void PartyTint_PaintsTheDuelsColours_AndLeavesTheSceneWithoutADuel()
    {
        var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        m_Owned.Add(piece);
        var tint = piece.AddComponent<PartyTint>();
        var serialized = new SerializedObject(tint);
        SerializedProperty slots = serialized.FindProperty("m_Slots");
        slots.arraySize = 1;
        SerializedProperty slot = slots.GetArrayElementAtIndex(0);
        slot.FindPropertyRelative("Renderer").objectReferenceValue = piece.GetComponent<Renderer>();
        slot.FindPropertyRelative("Party").enumValueIndex = (int)Party.Blue;
        slot.FindPropertyRelative("Shade").floatValue = 1f;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var block = new MaterialPropertyBlock();
        Run();
        tint.Apply();
        piece.GetComponent<Renderer>().GetPropertyBlock(block, 0);
        Assert.IsTrue(block.isEmpty, "without a duel the piece keeps its material's colour");

        Object.DestroyImmediate(m_Object);
        Object.DestroyImmediate(m_Settings);
        Run(Olaf_Fritz());
        tint.Apply();
        piece.GetComponent<Renderer>().GetPropertyBlock(block, 0);
        Assert.AreEqual("#1C1C1C", Hex(block.GetColor("_BaseColor")), "Fritz's black");
    }

    [Test]
    public void TheTrays_AreThePartyColour_AsDarkAsTheBuiltOnes()
    {
        // The built trays are the default party colours this much darker - so a duel's trays are too.
        var red = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Counting/TrayRed.mat").GetColor("_BaseColor");
        var blue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Counting/TrayBlue.mat").GetColor("_BaseColor");
        Color shadedRed = PartyTint.Shaded(GameSettings.DefaultRedColor, CountingTable.TrayShade);
        Color shadedBlue = PartyTint.Shaded(GameSettings.DefaultBlueColor, CountingTable.TrayShade);
        Assert.AreEqual(red.r, shadedRed.r, 0.04f);
        Assert.AreEqual(red.g, shadedRed.g, 0.04f);
        Assert.AreEqual(blue.b, shadedBlue.b, 0.04f);
        Assert.AreEqual(blue.g, shadedBlue.g, 0.04f);
    }

    [Test]
    public void ADropZone_KeepsTheColourItIsGiven()
    {
        var zone = new GameObject("Zone").AddComponent<DropZone>();
        m_Owned.Add(zone.gameObject);
        zone.NormalColor = Color.black;
        Assert.AreEqual(Color.black, zone.NormalColor);
    }

    #endregion

    #region Outdoor signs

    private static Rect UvBounds(Mesh mesh)
    {
        Vector2[] uv = mesh.uv;
        float u0 = uv.Min(p => p.x), u1 = uv.Max(p => p.x), v0 = uv.Min(p => p.y), v1 = uv.Max(p => p.y);
        return new Rect(u0, v0, u1 - u0, v1 - v0);
    }

    private static void AssertRect(Rect expected, Rect actual, string what)
    {
        Assert.AreEqual(expected.x, actual.x, 0.001f, what + " x");
        Assert.AreEqual(expected.y, actual.y, 0.001f, what + " y");
        Assert.AreEqual(expected.width, actual.width, 0.001f, what + " width");
        Assert.AreEqual(expected.height, actual.height, 0.001f, what + " height");
    }

    [Test]
    public void TheBillboard_ShowsTheDuel_OverTheAtlasRegionOfItsPoster()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath);
        DuelBillboard billboard = exterior.GetComponentInChildren<DuelBillboard>(true);
        Assert.IsNotNull(billboard, "the billboard paints the running duel");
        Assert.IsNotNull(billboard.Poster);
        AssertRect(UvBounds(billboard.Poster.GetComponent<MeshFilter>().sharedMesh), billboard.Region, "billboard region");

        var serialized = new SerializedObject(billboard);
        Assert.IsNotNull(serialized.FindProperty("m_Paster").objectReferenceValue, "the pasted copy must get the picture too");
        Assert.AreEqual(OutdoorFontPath, AssetDatabase.GetAssetPath(serialized.FindProperty("m_Font").objectReferenceValue));
        Vector2Int size = serialized.FindProperty("m_Size").vector2IntValue;
        Assert.AreEqual(billboard.Region.width / billboard.Region.height, size.x / (float)size.y, 0.02f, "the picture has the region's shape");
    }

    [Test]
    public void BothCampaignStands_TakeTheirPlacesCandidate()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath);
        DuelStand[] stands = exterior.GetComponentsInChildren<DuelStand>(true);
        CollectionAssert.AreEquivalent(new[] { Party.Red, Party.Blue }, stands.Select(s => s.Party));
        foreach (DuelStand stand in stands)
        {
            Assert.IsNotNull(stand.Stand, stand.name);
            Assert.IsNotNull(stand.Sign, stand.name);
            AssertRect(UvBounds(stand.Sign.GetComponent<MeshFilter>().sharedMesh), stand.SignRegion, stand.name + " sign region");

            // The palette cell the stand is built with really is on the stand.
            Mesh mesh = stand.Stand.GetComponent<MeshFilter>().sharedMesh;
            Texture2D palette = Recolor.PaletteRecolor.ReadBack(stand.Stand.sharedMaterial.GetTexture("_BaseMap"));
            bool found = mesh.uv.Any(uv => Recolor.PaletteRecolor.Near(palette.GetPixelBilinear(uv.x, uv.y), stand.PartyCell, 6));
            Object.DestroyImmediate(palette);
            Assert.IsTrue(found, $"{stand.name}: no face uses its party cell {Hex(stand.PartyCell)}");
        }
    }

    [Test]
    public void TheYardSigns_LetterTheDuel_AndShrinkToFit()
    {
        var environment = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        DuelPoster[] signs = environment.transform.Find("CampaignSigns").GetComponentsInChildren<DuelPoster>(true);
        CollectionAssert.AreEquivalent(new[] { Party.Red, Party.Blue }, signs.Select(s => s.Party));
        foreach (DuelPoster sign in signs)
        {
            Assert.IsNotNull(sign.NameText, sign.name);
            Assert.IsNotNull(sign.ClaimText, sign.name);
            Assert.IsTrue(sign.NameText.enableAutoSizing && sign.ClaimText.enableAutoSizing, sign.name);
        }
    }

    /// <summary>Every name and claim of the duels as the signs write them, in both languages.</summary>
    private static IEnumerable<(string Where, string Text, bool Name)> SignLines()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        foreach (string code in Locales)
        {
            StringTable table = collection.StringTables.First(t => t.LocaleIdentifier.Code == code);
            foreach (Duel duel in GameSettingsAsset().Duels)
            {
                foreach (DuelCandidate candidate in new[] { duel.Red, duel.Blue })
                {
                    yield return ($"{duel.Id} name", DuelSignArt.Upper(candidate.Name), true);
                    yield return ($"{code} {duel.Id} claim", DuelSignArt.Upper(table.GetEntry(candidate.ClaimKey)?.Value), false);
                }
            }
        }
    }

    [Test]
    public void TheOutdoorFace_HasEveryLetterOfTheSigns()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutdoorFontPath);
        var problems = new List<string>();
        foreach (var (where, text, _) in SignLines())
        {
            if (!font.HasCharacters(text, out List<char> missing))
            {
                problems.Add($"{where}: \"{text}\" misses {string.Join("", missing)}");
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [Test]
    public void EveryNameAndClaim_FitsTheBillboard_AtItsSmallestSize()
    {
        // The billboard's boxes (DuelBillboard.WriteSide): the narrower red side.
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutdoorFontPath);
        var host = new GameObject("Measure", typeof(RectTransform));
        m_Owned.Add(host);
        var text = host.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        const float w = 2048f, h = 765f;
        var problems = new List<string>();
        foreach (var (where, line, name) in SignLines())
        {
            text.fontSize = name ? 0.08f * h : 0.04f * h;
            text.characterSpacing = name ? 0f : 8f;
            float width = text.GetPreferredValues(line).x;
            if (width > 0.36f * w)
            {
                problems.Add($"{where}: \"{line}\" is {width:0} px wide at its smallest, the billboard has {0.36f * w:0}");
            }
        }

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    #endregion

    #region Voters

    [Test]
    public void TheVotersMarkers_FollowTheDuelsColour_NotTheFirstOneOfTheSession()
    {
        // The materials are shared between scenes - by place AND colour, or the next election's
        // voters would carry the last duel's balloons.
        System.Type materials = typeof(VoterPartyMarkers).GetNestedType("PartyMaterials", BindingFlags.NonPublic);
        Assert.IsNotNull(materials, "VoterPartyMarkers.PartyMaterials was renamed - update this test.");
        MethodInfo forParty = materials.GetMethod("For", BindingFlags.Static | BindingFlags.Public);
        FieldInfo solid = materials.GetField("Solid");

        var cache = (System.Collections.IDictionary)materials.GetField("s_Cache", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var before = new HashSet<object>(cache.Keys.Cast<object>());
        try
        {
            Run(Olaf_Fritz());
            var first = (Material)solid.GetValue(forParty.Invoke(null, new object[] { Party.Blue, null }));
            Assert.AreEqual("#1C1C1C", Hex(first.color));

            m_Manager.Duel.Blue.PartyColor = new Color32(0xA8, 0x66, 0x1A, 0xFF);
            var second = (Material)solid.GetValue(forParty.Invoke(null, new object[] { Party.Blue, null }));
            Assert.AreEqual("#A8661A", Hex(second.color), "another duel, another colour");
        }
        finally
        {
            // Made without a voter's palette: must not be found by a voter later.
            foreach (object key in cache.Keys.Cast<object>().Where(k => !before.Contains(k)).ToList())
            {
                cache.Remove(key);
            }
        }
    }

    #endregion

    #region Recolor

    [Test]
    public void PaletteRecolor_SwapsOnlyTheCell()
    {
        var source = new Texture2D(4, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        m_Owned.Add(source);
        source.SetPixels32(new Color32[] { new(0xC0, 0x39, 0x2B, 255), new(0x2C, 0x5F, 0xA8, 255), new(0xF2, 0xF1, 0xEA, 255), new(0xC0, 0x39, 0x2B, 255) });
        source.Apply();

        Texture2D copy = Recolor.PaletteRecolor.Recolored(source, new Color32(0xC0, 0x39, 0x2B, 255), new Color32(0x1C, 0x1C, 0x1C, 255));
        m_Owned.Add(copy);
        Color32[] pixels = copy.GetPixels32();
        Assert.IsTrue(Recolor.PaletteRecolor.Near(pixels[0], new Color32(0x1C, 0x1C, 0x1C, 255), 2), Hex(pixels[0]));
        Assert.IsTrue(Recolor.PaletteRecolor.Near(pixels[1], new Color32(0x2C, 0x5F, 0xA8, 255), 2), Hex(pixels[1]));
        Assert.IsTrue(Recolor.PaletteRecolor.Near(pixels[2], new Color32(0xF2, 0xF1, 0xEA, 255), 2), Hex(pixels[2]));
        Assert.IsTrue(Recolor.PaletteRecolor.Near(pixels[3], new Color32(0x1C, 0x1C, 0x1C, 255), 2), Hex(pixels[3]));
    }

    [Test]
    public void UiSnapshot_DrawsTheLayout_OverItsBackground()
    {
        Texture2D picture = Recolor.UiSnapshot.Render(64, 32, new Color32(0xE3, 0x00, 0x0F, 255), canvas =>
        {
            RectTransform left = DuelSignArt.Field(canvas, "Left", new Color32(0x1C, 0x1C, 0x1C, 255));
            left.anchorMin = Vector2.zero;
            left.anchorMax = new Vector2(0.5f, 1f);
            left.offsetMin = left.offsetMax = Vector2.zero;
        }, false);
        m_Owned.Add(picture);
        Assert.IsTrue(Recolor.PaletteRecolor.Near(picture.GetPixel(8, 16), new Color32(0x1C, 0x1C, 0x1C, 255), 3), "left: " + Hex(picture.GetPixel(8, 16)));
        Assert.IsTrue(Recolor.PaletteRecolor.Near(picture.GetPixel(56, 16), new Color32(0xE3, 0x00, 0x0F, 255), 3), "right: " + Hex(picture.GetPixel(56, 16)));
    }

    #endregion
}
