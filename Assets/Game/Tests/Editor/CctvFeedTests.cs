using System.Linq;
using PoliticalShift.Menus;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>The live picture of the main menu's feed through the look of a surveillance camera (#3663).</summary>
public class CctvFeedTests
{
    private const string ShaderPath = "Assets/MainMenu/Art/CctvFeed.shader";
    private const string MaterialPath = "Assets/MainMenu/Art/CctvFeed.mat";

    [Test]
    public void TheShader_CompilesForThePlayer_AndTheMaterialUsesIt()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        Assert.IsNotNull(shader, ShaderPath);
        Assert.IsFalse(ShaderUtil.ShaderHasError(shader), string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(m => m.message)));
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Assert.IsNotNull(material, MaterialPath);
        Assert.AreSame(shader, material.shader);
        Assert.AreEqual(1f, material.GetFloat("_Strength"), 1e-4f, "the material at full strength; the menu scales it");
    }

    [Test]
    public void TheMainMenu_DrawsTheLivePictureWithIt_AtAStrengthThatCanBeSet()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/MainMenu/Scenes/MainMenu.unity", OpenSceneMode.Additive);
        try
        {
            MainMenuController controller = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MainMenuController>(true)).First();
            var so = new SerializedObject(controller);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Material>(MaterialPath), so.FindProperty("m_LiveLook").objectReferenceValue);
            Assert.That(so.FindProperty("m_LiveLookStrength").floatValue, Is.InRange(0.01f, 1f), "on, and no stronger than tuned");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void TheLivePicture_GoesThroughTheLook_WithoutItTheCleanOne()
    {
        const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var holder = new GameObject("Live (#3663 test)");
        var look = new Material(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath));
        LiveBackdrop live = holder.AddComponent<LiveBackdrop>();
        void Set(string field, object value) => typeof(LiveBackdrop).GetField(field, Fields).SetValue(live, value);
        object Get(string field) => typeof(LiveBackdrop).GetField(field, Fields).GetValue(live);
        void Call(string method) => typeof(LiveBackdrop).GetMethod(method, Fields).Invoke(live, null);
        object PhaseOf(string name) => System.Enum.Parse(typeof(LiveBackdrop).GetNestedType("Phase", System.Reflection.BindingFlags.NonPublic), name);
        try
        {
            var anchor = new GameObject("Anchor").AddComponent<MenuFeedAnchor>();
            anchor.transform.SetParent(holder.transform);
            Set("m_Size", new Vector2Int(64, 36));
            Call("MakeTarget");
            Set("m_Shots", new System.Collections.Generic.List<MenuFeedAnchor> { anchor });
            Set("m_Phase", PhaseOf("OnAir"));
            Set("m_ShownShot", 0);
            live.Select(0, 8f);

            Assert.AreSame(live.Target, live.Picture(0), "no look: the clean picture");
            live.Look = look;
            Texture shown = live.Picture(0);
            Assert.IsNotNull(shown);
            Assert.AreNotSame(live.Target, shown, "with the look: its own picture, not the camera's");
            Assert.AreEqual(live.Target.width, shown.width, "as big as the camera's");
            Call("ApplyLook");
            Assert.AreSame(shown, live.Picture(0), "one blit a picture, into the same texture");
        }
        finally
        {
            foreach (string field in new[] { "m_Target", "m_Looked" })
            {
                if (Get(field) is RenderTexture texture)
                {
                    texture.Release();
                    Object.DestroyImmediate(texture);
                }

                Set(field, null);
            }

            Set("m_Phase", PhaseOf("Gone"));
            Object.DestroyImmediate(holder);
            Object.DestroyImmediate(look);
        }
    }

    [Test]
    public void TheMenu_HandsTheLookToTheLiveBackdrop()
    {
        string text = System.IO.File.ReadAllText("Assets/MainMenu/Scripts/MainMenuController.cs");
        StringAssert.Contains("m_Live.Look = m_LiveLookInstance;", text);
        StringAssert.Contains("m_LiveLookInstance.SetFloat(LiveLookStrengthId, m_LiveLookStrength);", text, "the strength follows the menu's setting");
    }
}
