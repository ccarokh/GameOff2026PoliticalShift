using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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
}
