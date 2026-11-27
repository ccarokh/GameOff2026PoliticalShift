using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UiScaling;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/**
 * Every screen-space UI scales the same way (#3490): the shared CanvasScaler setting of
 * UiScale on all UI prefabs and in the scenes of the build, and the canvas never smaller
 * than the 1920 x 1080 layout on the resolutions the game must support.
 */
public class UiScaleTests
{
    /// <summary>The resolutions of the acceptance criteria (16:9, 16:10, 4:3, 21:9).</summary>
    private static readonly Vector2[] Resolutions =
    {
        new(1920f, 1080f), new(1280f, 720f), new(1280f, 800f), new(960f, 600f), new(1024f, 768f), new(2560f, 1080f),
    };

    [Test]
    public void AllUiPrefabs_UseTheSharedScaler()
    {
        var problems = new List<string>();
        int screenSpaceCanvases = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("/External/"))
            {
                continue;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                continue;
            }

            foreach (Canvas canvas in prefab.GetComponentsInChildren<Canvas>(true))
            {
                if (canvas.renderMode == RenderMode.WorldSpace || !IsRootCanvas(canvas))
                {
                    continue;
                }

                screenSpaceCanvases++;
                if (!UiScale.IsConfigured(canvas.GetComponent<CanvasScaler>()))
                {
                    problems.Add($"{path} ({canvas.name})");
                }
            }
        }

        Assert.GreaterOrEqual(screenSpaceCanvases, 3, "pause menu, interaction prompt and ballot mini game at least");
        Assert.IsEmpty(problems, "screen-space canvases without the UiScale setting:\n" + string.Join("\n", problems));
    }

    [Test]
    public void BuildScenes_ScreenSpaceCanvases_UseTheSharedScaler()
    {
        var problems = new List<string>();
        int screenSpaceCanvases = 0;

        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (!scene.enabled || !File.Exists(scene.path))
            {
                continue;
            }

            foreach (string problem in SceneScalerProblems(scene.path, ref screenSpaceCanvases))
            {
                problems.Add($"{scene.path}: {problem}");
            }
        }

        Assert.GreaterOrEqual(screenSpaceCanvases, 1, "the main menu at least");
        Assert.IsEmpty(problems, "screen-space canvases without the UiScale setting:\n" + string.Join("\n", problems));
    }

    [Test]
    public void TheCanvas_IsNeverSmallerThanTheLayout()
    {
        foreach (Vector2 screen in Resolutions)
        {
            Vector2 canvas = UiScale.CanvasSize(screen);
            Assert.GreaterOrEqual(canvas.x, 1920f - 0.01f, $"{screen}: width");
            Assert.GreaterOrEqual(canvas.y, 1080f - 0.01f, $"{screen}: height");
        }
    }

    [TestCase(1920f, 1080f, 1f)]
    [TestCase(1280f, 720f, 0.6667f)]
    [TestCase(960f, 600f, 0.5f)]
    [TestCase(1024f, 768f, 0.5333f)]
    [TestCase(2560f, 1080f, 1f)]
    public void ScaleFactor_IsTheTighterSide(float width, float height, float expected)
    {
        Assert.AreEqual(expected, UiScale.ScaleFactor(new Vector2(width, height)), 0.001f);
    }

    [Test]
    public void Apply_AddsAndConfiguresTheScaler_LeavesWorldSpaceAlone()
    {
        var overlay = new GameObject("Overlay", typeof(Canvas)).GetComponent<Canvas>();
        var world = new GameObject("World", typeof(Canvas)).GetComponent<Canvas>();
        try
        {
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            world.renderMode = RenderMode.WorldSpace;

            Assert.IsTrue(UiScale.IsConfigured(UiScale.Apply(overlay)));
            Assert.IsNull(UiScale.Apply(world));
            Assert.IsNull(world.GetComponent<CanvasScaler>());
        }
        finally
        {
            Object.DestroyImmediate(overlay.gameObject);
            Object.DestroyImmediate(world.gameObject);
        }
    }

    private static bool IsRootCanvas(Canvas canvas)
    {
        Transform parent = canvas.transform.parent;
        return parent == null || parent.GetComponentInParent<Canvas>(true) == null;
    }

    /// <summary>
    /// Reads the scene file (no scene is opened): every screen-space Canvas whose object
    /// has no CanvasScaler with the shared values. Sub-canvases (a Canvas under another
    /// RectTransform with a Canvas) are not told apart here - the game's scenes have none.
    /// </summary>
    private static IEnumerable<string> SceneScalerProblems(string path, ref int screenSpaceCanvases)
    {
        string text = File.ReadAllText(path);
        string[] documents = Regex.Split(text, @"\n--- !u!");
        var names = new Dictionary<string, string>();
        var canvases = new List<string>();
        var scalers = new Dictionary<string, string>();

        foreach (string document in documents)
        {
            Match header = Regex.Match(document, @"^(\d+) &(\d+)");
            if (!header.Success)
            {
                continue;
            }

            string classId = header.Groups[1].Value;
            string owner = Regex.Match(document, @"m_GameObject: \{fileID: (\d+)\}").Groups[1].Value;
            if (classId == "1")
            {
                names[header.Groups[2].Value] = Regex.Match(document, @"m_Name: (.*)").Groups[1].Value.Trim();
            }
            else if (classId == "223" && Regex.IsMatch(document, @"m_RenderMode: [01]\b"))
            {
                canvases.Add(owner);
            }
            else if (classId == "114" && document.Contains("m_UiScaleMode:"))
            {
                scalers[owner] = document;
            }
        }

        var problems = new List<string>();
        foreach (string owner in canvases)
        {
            screenSpaceCanvases++;
            string name = names.TryGetValue(owner, out string n) ? n : owner;
            if (!scalers.TryGetValue(owner, out string scaler))
            {
                problems.Add($"{name}: no CanvasScaler");
                continue;
            }

            bool scaleWithScreen = Regex.IsMatch(scaler, @"m_UiScaleMode: 1\b");
            bool reference = Regex.IsMatch(scaler, @"m_ReferenceResolution: \{x: 1920, y: 1080\}");
            bool expand = Regex.IsMatch(scaler, @"m_ScreenMatchMode: 1\b");
            if (!scaleWithScreen || !reference || !expand)
            {
                problems.Add($"{name}: scaler not 1920 x 1080 / Expand");
            }
        }

        return problems;
    }
}
