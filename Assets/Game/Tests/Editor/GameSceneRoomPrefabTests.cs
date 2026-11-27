using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * The rooms of the GameScene live in prefabs (#3546), one per room, and so do the building
 * shell, the surroundings and the lighting. References between a part and the rest of the
 * scene stay overrides on the part's instance; none of them may get lost on the way into
 * the prefab. Markers (spawn points, queues, voter routes) stay in the scene.
 */
public class GameSceneRoomPrefabTests
{
    private const string ScenePath = "Assets/Game/Scenes/GameScene.unity";
    private const string PrefabFolder = "Assets/Game/Prefabs/";

    /// <summary>The parts of the scene that are prefabs, with their prefab.</summary>
    private static readonly (string Path, string Prefab)[] Parts =
    {
        ("Rooms/Room_Voting", "Rooms/Room_Voting"),
        ("Rooms/Room_Management", "Rooms/Room_Management"),
        ("Rooms/Room_Counting", "Rooms/Room_Counting"),
        ("Rooms/Room_GuardRoom", "Rooms/Room_GuardRoom"),
        ("Rooms/Room_Corridor", "Rooms/Room_Corridor"),
        ("Rooms/Shell", "Rooms/Shell"),
        ("Environment", "World/Environment"),
        ("Environment/Exterior", "World/Exterior"),
        ("Lighting", "World/Lighting"),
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
    public void Parts_AreInstancesOfTheirOwnPrefab()
    {
        foreach ((string path, string prefab) in Parts)
        {
            GameObject part = Find(path);
            // Exterior is nested inside Environment: its own instance root, not the outermost one.
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(part), $"{path} is no prefab instance");
            Assert.AreEqual(PrefabFolder + prefab + ".prefab", PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(part), path);
        }
    }

    [Test]
    public void Exterior_KeepsItsFiguresAsOwnChild()
    {
        // #3554 turns the outdoor figures into prefabs of their own later on.
        Assert.IsNotNull(Find("Environment/Exterior").transform.Find("Figures"));
    }

    [Test]
    public void Scene_HasNoMissingReferences()
    {
        var missing = m_Scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Component>(true))
            .Where(c => c != null)
            .SelectMany(c => MissingReferences(c))
            .ToArray();
        Assert.IsEmpty(missing, "references to objects that no longer exist:\n" + string.Join("\n", missing));
    }

    [Test]
    public void PunchClock_KeepsTheCorridorCameras()
    {
        // Room_Management -> Room_Corridor: two references across a prefab border.
        var clock = Find("Rooms/Room_Management/Interactables/PunchClock");
        var so = new SerializedObject(clock.GetComponents<MonoBehaviour>().Single(m => m.GetType().Name == "PunchClock"));
        Assert.AreEqual("CorridorCamera", (so.FindProperty("m_CorridorCamera").objectReferenceValue as Camera)?.name);
        Assert.AreEqual("CountingCamera", (so.FindProperty("m_NightCamera").objectReferenceValue as Camera)?.name);
    }

    [Test]
    public void CountingCentre_AndSupervisor_KeepTheirReferencesAcrossRooms()
    {
        // Room_Counting <-> Room_Corridor <-> Room_GuardRoom: the supervisor (a nested prefab in
        // the corridor) walks a route that lives in the counting room and takes his break at the
        // coffee counter of the guard room.
        var centre = Find("Rooms/Room_Counting/CountingCentre").GetComponents<MonoBehaviour>().Single(m => m.GetType().Name == "CountingCentre");
        Assert.AreEqual("Helper_CheckIn", (new SerializedObject(centre).FindProperty("m_Supervisor").objectReferenceValue as Component)?.name);

        var supervisor = new SerializedObject(Find("Rooms/Room_Corridor/Characters/Helper_CheckIn").GetComponents<MonoBehaviour>().Single(m => m.GetType().Name == "ElectionSupervisor"));
        SerializedProperty nodes = supervisor.FindProperty("m_Nodes");
        Assert.AreEqual(15, nodes.arraySize);
        for (int i = 0; i < nodes.arraySize; i++)
        {
            var node = nodes.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            Assert.IsNotNull(node, $"m_Nodes[{i}]");
            Assert.AreEqual("SupervisorRoute", node.parent.name, $"m_Nodes[{i}]");
        }

        Assert.AreEqual("CoffeeCounter", (supervisor.FindProperty("m_BreakLookAt").objectReferenceValue as Transform)?.name);
    }

    private static System.Collections.Generic.IEnumerable<string> MissingReferences(Component component)
    {
        SerializedProperty property = new SerializedObject(component).GetIterator();
        while (property.Next(true))
        {
            if (property.propertyType == SerializedPropertyType.ObjectReference
                && property.objectReferenceValue == null
                && property.objectReferenceInstanceIDValue != 0)
            {
                yield return $"{component.transform.name}<{component.GetType().Name}>.{property.propertyPath}";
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
}
