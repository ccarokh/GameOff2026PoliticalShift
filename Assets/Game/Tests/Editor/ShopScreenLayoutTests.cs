using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PoliticalShift.Shop;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

/**
 * The shop screen of the upgrade computer (found on the web build, 18.11.2026): the names of
 * the items vanished and long descriptions were cut, because the row squeezed its texts below
 * one line (UI.Text with Truncate then shows nothing), and the en dash was missing on WebGL,
 * where the built-in font has no fallback. Rows now leave the name its line, give two lines to
 * the description, keep price and button at their width, and all texts use Liberation Sans,
 * which ships with the build.
 */
public class ShopScreenLayoutTests
{
    private const string PrefabPath = "Assets/Game/Prefabs/PlayerRoom/UpgradeComputer.prefab";

    private static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    [Test]
    public void ShopTexts_UseAFontThatShipsTheEnDash()
    {
        var screen = Find(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).transform, "ShopScreen");
        foreach (Text text in screen.GetComponentsInChildren<Text>(true))
        {
            Assert.IsNotNull(text.font, text.name);
            StringAssert.StartsWith("LiberationSans", text.font.name, text.name);
            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(text.font));
            Assert.IsTrue(importer.includeFontData, $"{text.name}: the font data must go into the build");
        }
    }

    [Test]
    public void ShopRow_LeavesTheNameItsLine_AndTwoLinesToTheDescription()
    {
        Transform row = Find(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).transform, "RowTemplate");
        var name = row.Find("Info/Name").GetComponent<Text>();
        var description = row.Find("Info/Description").GetComponent<Text>();

        float nameLine = name.fontSize * 1.15f;
        Assert.GreaterOrEqual(name.GetComponent<LayoutElement>().minHeight, nameLine - 4f, "the name can be squeezed below one line");

        var group = row.GetComponent<HorizontalLayoutGroup>();
        float inner = row.GetComponent<LayoutElement>().preferredHeight - group.padding.top - group.padding.bottom;
        float twoLines = 2f * description.fontSize * 1.15f;
        Assert.GreaterOrEqual(inner - name.GetComponent<LayoutElement>().minHeight, twoLines - 2f, "no room for two lines of description");
        Assert.IsTrue(description.resizeTextForBestFit, "a longer description shrinks instead of being cut");

        Assert.GreaterOrEqual(row.Find("Price").GetComponent<LayoutElement>().minWidth, 100f, "the price wraps when squeezed");
        Assert.GreaterOrEqual(row.Find("Buy").GetComponent<LayoutElement>().minWidth, 200f);
    }

    [Test]
    public void RowsThatFit_KeepsTheListInItsRoom()
    {
        Assert.AreEqual(5, ShopAvailability.RowsThatFit(5, 84f, 84f, 6f), "unchanged rows");
        Assert.AreEqual(5, ShopAvailability.RowsThatFit(5, 84f, 70f, 6f), "smaller rows never show more");
        Assert.AreEqual(4, ShopAvailability.RowsThatFit(5, 84f, 100f, 6f));
        Assert.AreEqual(1, ShopAvailability.RowsThatFit(5, 84f, 900f, 6f));
    }

    /// <summary>
    /// With the look the game really puts on the rows (#3699) - not the prefab's own fonts - every
    /// item's name gets its full line next to its description, German and English alike.
    /// </summary>
    [Test]
    public void ShopRow_WithTheLook_ShowsEveryNameInGermanAndEnglish()
    {
        var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        try
        {
            // The fonts the game gives the menus, as the shop gets them from the GameManager.
            PoliticalShift.Menus.MenuLook.Init(AssetDatabase.LoadAssetAtPath<PoliticalShift.Hud.HudSettings>("Assets/Config/Hud/HudSettings.asset"));
            ShopScreen screen = root.GetComponentInChildren<ShopScreen>(true);
            screen.gameObject.SetActive(true);
            typeof(ShopScreen).GetMethod("ApplyLook", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
            Transform template = Find(screen.transform, "RowTemplate");
            template.gameObject.SetActive(true);
            var name = template.Find("Info/Name").GetComponent<Text>();
            var description = template.Find("Info/Description").GetComponent<Text>();
            float nameLine = ShopRow.LineHeight(name, name.fontSize);
            var visible = (int)typeof(ShopScreen).GetField("m_VisibleRows", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
            TestContext.WriteLine($"name {name.font.name} {name.fontSize} pt, line {nameLine}; row {template.GetComponent<LayoutElement>().preferredHeight}; visible rows {visible}");

            StringTableCollection menu = LocalizationEditorSettings.GetStringTableCollection("Menu");
            int checkedRows = 0;
            foreach (string code in new[] { "de", "en" })
            {
                StringTable table = menu.StringTables.First(t => t.LocaleIdentifier.Code == code);
                foreach (SharedTableData.SharedTableEntry entry in menu.SharedData.Entries.Where(e => Regex.IsMatch(e.Key, "^ShopItem.+Description$")))
                {
                    string key = entry.Key.Substring(0, entry.Key.Length - "Description".Length) + "Name";
                    name.text = table.GetEntry(key)?.Value ?? key;
                    description.text = Regex.Replace(table.GetEntry(entry.Id)?.Value ?? string.Empty, @"\{\d+[^}]*\}", "15");
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)screen.transform);
                    float height = ((RectTransform)name.transform).rect.height;
                    TestContext.WriteLine($"{code} {entry.Key}: name rect {height:0.#} of {nameLine}, row width {((RectTransform)template).rect.width:0}");
                    Assert.GreaterOrEqual(height, nameLine - 0.5f, $"{code} {key}: the name gets less than its line and vanishes");
                    checkedRows++;
                }
            }

            Assert.Greater(checkedRows, 10, "no shop texts found");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
