using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * The election helpers of the GameScene live in prefabs (#3546): the voting room helpers,
 * the counting helpers and the supervisor. Their look (seed, HelperShirt, GuardOutfit)
 * belongs to the prefab, only the position and the references into the scene (routes,
 * desk spots) are overrides on the instance, and none of those references got lost on
 * the way.
 */
public class GameSceneCharacterPrefabTests
{
    private const string ScenePath = "Assets/Game/Scenes/GameScene.unity";
    private const string PrefabFolder = "Assets/Game/Prefabs/Characters/";

    /// <summary>
    /// The figures, with the number of object references set on their components: counted
    /// before the move into prefabs (fd3d6c2), the counters with one more for the lettering
    /// of their shirt (#3545).
    /// </summary>
    private static readonly (string Path, int References)[] Figures =
    {
        ("Rooms/Room_Voting/Characters/Helper_Voting_01", 2),
        ("Rooms/Room_Voting/Characters/Helper_Voting_02", 2),
        ("Rooms/Room_Counting/Characters/Counter_01", 7),
        ("Rooms/Room_Counting/Characters/Counter_02", 7),
        ("Rooms/Room_Counting/Characters/Counter_03", 7),
        ("Rooms/Room_Corridor/Characters/Helper_CheckIn", 24),
    };

    private Scene m_Scene;

    [OneTimeSetUp]
    public void OpenScene()
    {
        m_Scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
    }

    [OneTimeTearDown]
    public void CloseScene()
    {
        if (m_Scene.IsValid() && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(m_Scene, true);
        }
    }

    [Test]
    public void Figures_AreInstancesOfTheirOwnPrefab()
    {
        foreach ((string path, _) in Figures)
        {
            GameObject figure = Find(path);
            // Its own instance root (it may sit inside a room prefab, #3546 step 2).
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(figure), $"{path} is no prefab instance");
            string asset = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(figure);
            Assert.AreEqual(PrefabFolder + figure.name + ".prefab", asset, path);
        }
    }

    [Test]
    public void Figures_KeepAllTheirReferences()
    {
        foreach ((string path, int expected) in Figures)
        {
            GameObject figure = Find(path);
            Assert.AreEqual(expected, CountReferences(figure), $"references set on {path}");
        }
    }

    [Test]
    public void CountingCentre_StillKnowsHelpersAndSupervisor()
    {
        CountingCentre centre = m_Scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CountingCentre>(true)).Single();
        var so = new SerializedObject(centre);

        SerializedProperty helpers = so.FindProperty("m_Helpers");
        Assert.AreEqual(3, helpers.arraySize);
        for (int i = 0; i < 3; i++)
        {
            var helper = helpers.GetArrayElementAtIndex(i).objectReferenceValue as CountingHelper;
            Assert.IsNotNull(helper, $"m_Helpers[{i}]");
            Assert.AreEqual($"Counter_0{i + 1}", helper.name);
        }

        var supervisor = so.FindProperty("m_Supervisor").objectReferenceValue as ElectionSupervisor;
        Assert.IsNotNull(supervisor);
        Assert.AreEqual("Helper_CheckIn", supervisor.name);
    }

    [Test]
    public void Look_IsNotOverriddenInTheScene()
    {
        foreach ((string path, _) in Figures)
        {
            GameObject figure = Find(path);
            string[] look = ModificationsAbove(figure)
                .Where(m => m.target is CharacterAppearance || m.target is HelperShirt || m.target is GuardOutfit)
                .Select(m => m.propertyPath)
                .ToArray();
            Assert.IsEmpty(look, $"{path} overrides its look in the scene or its room: {string.Join(", ", look)}");
        }
    }

    [Test]
    public void Counters_WearTheThreeSlogans()
    {
        // #3545: at the counting night exactly three helpers count, one for each slogan.
        string[] expected = { "Helper_Shirt_ILikeHelping", "Helper_Shirt_StickToTheRules", "Helper_Shirt_CountOnMe" };
        for (int i = 0; i < expected.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}Counter_0{i + 1}.prefab");
            var shirt = prefab.GetComponent<HelperShirt>();
            Assert.IsNotNull(shirt, $"Counter_0{i + 1} has no HelperShirt");
            var lettering = new SerializedObject(shirt).FindProperty("m_Lettering").objectReferenceValue;
            Assert.IsNotNull(lettering, $"Counter_0{i + 1} has no lettering");
            Assert.AreEqual(expected[i], lettering.name, $"Counter_0{i + 1}");
        }
    }

    /// <summary>
    /// The overrides on <paramref name="figure"/> above its own prefab: those of the scene,
    /// and those of the room prefab it sits in, if it does.
    /// </summary>
    private static IEnumerable<PropertyModification> ModificationsAbove(GameObject figure)
    {
        string own = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(figure);
        for (GameObject level = figure; level != null; level = PrefabUtility.GetCorrespondingObjectFromSource(level))
        {
            if (EditorUtility.IsPersistent(level) && AssetDatabase.GetAssetPath(level) == own)
            {
                yield break;
            }

            foreach (PropertyModification modification in PrefabUtility.GetPropertyModifications(level) ?? new PropertyModification[0])
            {
                yield return modification;
            }
        }
    }

    private GameObject Find(string path)
    {
        string[] parts = path.Split('/');
        GameObject root = m_Scene.GetRootGameObjects().FirstOrDefault(r => r.name == parts[0]);
        Assert.IsNotNull(root, path);
        Transform found = root.transform.Find(string.Join("/", parts.Skip(1)));
        Assert.IsNotNull(found, path);
        return found.gameObject;
    }

    private static readonly HashSet<string> s_Internal = new()
    {
        "m_Script", "m_GameObject", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset",
    };

    /// <summary>Object references set on the components of <paramref name="figure"/> itself (not its children).</summary>
    public static int CountReferences(GameObject figure)
    {
        int count = 0;
        foreach (Component component in figure.GetComponents<Component>())
        {
            if (component == null || component is Transform)
            {
                continue;
            }

            SerializedProperty property = new SerializedObject(component).GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference && !s_Internal.Contains(property.name) && property.objectReferenceValue != null)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
