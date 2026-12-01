using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PoliticalShift.Menus;
using PoliticalShift.Voters;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>The extras of the main menu's live backdrop (#3652): where they walk, how they queue, and that they leave nothing behind.</summary>
public class MenuExtrasTests
{
    private const string GameScenePath = "Assets/Game/Scenes/GameScene.unity";

    /// <summary>A body: half its width, the height its middle is checked at.</summary>
    private const float BodyRadius = 0.25f;
    private const float BodyHeight = 1f;

    [Test]
    public void TheLayout_FromTheGameScene_HasEveryWay()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        try
        {
            MenuCrowd.Layout layout = MenuExtras.ReadLayout(scene);
            Assert.IsNotNull(layout, "the voters' route and the spawner are there");
            Assert.IsTrue(layout.HasVoters);
            Assert.AreEqual(10, layout.Booths.Length, "every booth");
            Assert.AreEqual(2, layout.UrnSpots.Length, "both sides of the ballot box");
            Assert.AreEqual(2, layout.Patrol.Length, "the corridor guard's way");
            Assert.AreNotEqual(Vector3.zero, layout.Counter, "a helper at the counting table");
            Assert.AreEqual(3, layout.Carry.Length, "platform, table, bin");
            Assert.Greater(layout.Sidewalk.Length, 3);
            for (int i = 1; i < layout.Sidewalk.Length; i++)
            {
                Assert.GreaterOrEqual(layout.Sidewalk[i].z, layout.Sidewalk[i - 1].z, "the sidewalk runs south to north");
            }

            Assert.Contains(layout.Outside[0], layout.Sidewalk, "the queue begins on the sidewalk, at the gate");
            Assert.Contains(layout.Exit[^1], layout.Sidewalk, "the way out ends on it");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void KeepClear_PushesInnerPointsOut_SlidesEndsBack_LeavesTheRest()
    {
        var lens = new Vector3(0f, 2.5f, 0f);
        Vector3[] way = { new(-10f, 0f, 1f), new(1f, 0f, 2f), new(10f, 0f, 1f) };
        Vector3[] kept = MenuCrowd.KeepClear(way, lens, 5f);
        Assert.AreEqual(way[0], kept[0], "far enough already");
        Assert.AreEqual(5f, new Vector2(kept[1].x, kept[1].z).magnitude, 1e-3f, "the corner goes straight out to the distance");
        Assert.Greater(kept[1].z, way[1].z, "away from the lens");

        Vector3[] patrol = { new(-15f, 0f, 0.4f), new(-4f, 0f, 0.4f) };
        Vector3[] shortened = MenuCrowd.KeepClear(patrol, lens, 5f);
        Assert.AreEqual(5f, new Vector2(shortened[1].x, shortened[1].z).magnitude, 1e-3f, "the end slides back along the round");
        Assert.AreEqual(0.4f, shortened[1].z, 1e-4f, "on its way, not off it");
    }

    [Test]
    public void TheWayBack_AndTheGuardsRound_KeepClearOfTheCorridorCamera()
    {
        // #3676: the way back turned into the corridor 2.6 m from its feed camera, the guard's
        // round ended 4 m from it - figures there filled half of the menu's corridor picture.
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        try
        {
            MenuCrowd.Layout layout = MenuExtras.ReadLayout(scene);
            PoliticalShift.Menus.MenuFeedAnchor corridor = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PoliticalShift.Menus.MenuFeedAnchor>(true))
                .First(anchor => anchor.CaptionKey == MenuExtras.CorridorFeed);
            Vector3 lens = corridor.transform.position;
            float Off(Vector3 point) => Vector2.Distance(new Vector2(point.x, point.z), new Vector2(lens.x, lens.z));
            foreach (Vector3 point in layout.Exit)
                Assert.GreaterOrEqual(Off(point), MenuExtras.LensClearance - 1e-3f, $"way back: {point} is {Off(point):0.00} m from the corridor camera");
            foreach (Vector3 point in layout.Patrol)
                Assert.GreaterOrEqual(Off(point), MenuExtras.GuardClearance - 1e-3f, $"guard: {point} is {Off(point):0.00} m from the corridor camera");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void EveryWay_AndEveryPlace_StaysClearOfWallsAndFurniture()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        try
        {
            Physics.SyncTransforms();
            MenuCrowd.Layout layout = MenuExtras.ReadLayout(scene);
            Assert.IsNotNull(layout);
            var problems = new List<string>();
            foreach (Vector3[] way in layout.Ways())
            {
                for (int i = 1; i < way.Length; i++)
                {
                    Vector3 from = way[i - 1] + Vector3.up * BodyHeight, to = way[i] + Vector3.up * BodyHeight;
                    Vector3 step = to - from;
                    if (step.magnitude < 0.01f)
                    {
                        continue;
                    }

                    foreach (RaycastHit hit in Physics.SphereCastAll(from, BodyRadius, step.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!WalkedThrough(hit.collider))
                        {
                            problems.Add($"{way[i - 1]} -> {way[i]} runs into {Path(hit.collider.transform)}");
                        }
                    }
                }
            }

            var places = new List<Vector3> { layout.Doorman, layout.Counter };
            places.AddRange(layout.Carry);
            places.AddRange(layout.UrnSpots);
            places.AddRange(layout.Booths.Select(booth => booth.Stand));
            foreach (Vector3 place in places)
            {
                foreach (Collider hit in Physics.OverlapSphere(place + Vector3.up * BodyHeight, BodyRadius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!WalkedThrough(hit))
                    {
                        problems.Add($"{place} stands in {Path(hit.transform)}");
                    }
                }
            }

            Assert.IsEmpty(problems, string.Join("\n", problems.Distinct()));
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void TheCrowd_Queues_Votes_AndKeepsItsDistance()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        MenuCrowd.Layout layout;
        try
        {
            layout = MenuExtras.ReadLayout(scene);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }

        var crowd = new MenuCrowd(layout, MenuExtras.Voters, MenuExtras.Passers, 3652);
        crowd.Warm(MenuExtras.WarmSeconds);
        Assert.Greater(crowd.QueuingOutside, 0, "a queue outside from the first picture");
        Assert.Greater(crowd.QueuingInside, 0, "and one inside");

        int maxOutside = 0, maxInside = 0, maxVoting = 0, minOutside = int.MaxValue, waves = 0, ballots = 0;
        float closest = float.MaxValue;
        const float step = 0.05f;
        for (float t = 0f; t < 600f; t += step)
        {
            crowd.Step(step);
            maxOutside = Mathf.Max(maxOutside, crowd.QueuingOutside);
            minOutside = Mathf.Min(minOutside, crowd.QueuingOutside);
            maxInside = Mathf.Max(maxInside, crowd.QueuingInside);
            maxVoting = Mathf.Max(maxVoting, crowd.VotingNow);
            foreach (MenuCrowd.Actor actor in crowd.Actors)
            {
                MenuCrowd.Gesture gesture = actor.TakeGesture();
                waves += gesture == MenuCrowd.Gesture.Wave ? 1 : 0;
                ballots += gesture == MenuCrowd.Gesture.Ballot ? 1 : 0;
            }

            // Standing voters (queues, booths, the box) never stand in each other.
            List<MenuCrowd.Actor> standing = crowd.Actors.Where(a => a.Role == MenuCrowd.Role.Voter && a.Visible && a.Velocity.sqrMagnitude < 0.01f).ToList();
            for (int i = 0; i < standing.Count; i++)
            {
                for (int j = i + 1; j < standing.Count; j++)
                {
                    closest = Mathf.Min(closest, Vector3.Distance(standing[i].Position, standing[j].Position));
                }
            }
        }

        Assert.GreaterOrEqual(maxOutside, 3, "a queue outside");
        Assert.GreaterOrEqual(maxInside, 2, "a queue inside");
        Assert.GreaterOrEqual(maxVoting, 2, "several booths at once");
        Assert.LessOrEqual(maxVoting, MenuCrowd.MaxBooths);
        Assert.Greater(waves, 40, "the guard lets them in");
        Assert.Greater(ballots, 40, "and they vote");
        Assert.Greater(closest, 0.7f, "nobody stands in another one");
    }

    [Test]
    public void Play_FromTheLiveMenu_FindsTheSceneAsItWasLoaded()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        MenuExtras extras = null;
        try
        {
            // The door as the loaded scene has it (Awake has run).
            AutomaticDoor door = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AutomaticDoor>(true)).Single();
            typeof(AutomaticDoor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(door, null);
            Dictionary<string, string> before = Snapshot(scene);

            var dormancy = new SceneDormancy();
            dormancy.Sleep(scene);
            extras = MenuExtras.Create(scene, null);
            Assert.IsNotNull(extras);
            Assert.AreNotEqual(scene, extras.gameObject.scene, "the extras are not the game scene's");
            while (!extras.Build(LiveBackdrop.ExtrasPerFrame))
            {
            }

            Assert.AreEqual(extras.Crowd.Actors.Count, extras.transform.childCount, "a figure for everyone");
            bool opened = false;
            for (int i = 0; i < 2400 && !opened; i++)
            {
                extras.Tick(0.05f);
                opened = door.LeftOpen > 0f || door.RightOpen > 0f;
            }

            Assert.IsTrue(opened, "the extras open the door at the entrance");

            // "Play": the extras go, then the scene wakes (LiveBackdrop.EnterNow).
            extras.Leave();
            dormancy.Wake();
            Assert.IsTrue(extras == null, "the extras are gone");
            Assert.IsEmpty(Object.FindObjectsByType<MenuExtras>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Assert.AreEqual(0f, door.LeftOpen);
            Assert.AreEqual(0f, door.RightOpen);

            Dictionary<string, string> after = Snapshot(scene);
            Assert.AreEqual(before.Count, after.Count, "nothing added to the game scene, nothing taken away");
            foreach (KeyValuePair<string, string> entry in before)
            {
                Assert.IsTrue(after.TryGetValue(entry.Key, out string now), entry.Key);
                Assert.AreEqual(entry.Value, now, entry.Key);
            }
        }
        finally
        {
            if (extras != null)
            {
                Object.DestroyImmediate(extras.gameObject);
            }

            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void Play_TakesTheExtrasAway_BeforeTheLevelIsSetUp()
    {
        string text = File.ReadAllText("Assets/MainMenu/Scripts/LiveBackdrop.cs");
        int enter = text.IndexOf("private void EnterNow()", System.StringComparison.Ordinal);
        Assert.Greater(enter, 0);
        int leave = text.IndexOf("LeaveExtras();", enter, System.StringComparison.Ordinal);
        int setUp = text.IndexOf("m_SetUp?.Invoke(m_Scene);", enter, System.StringComparison.Ordinal);
        int wake = text.IndexOf("m_Dormancy.Wake();", enter, System.StringComparison.Ordinal);
        Assert.Greater(leave, enter);
        Assert.Greater(setUp, leave, "gone before GameManager sets the level up");
        Assert.Greater(wake, leave, "and before the scene wakes");
    }

    [Test]
    public void ThePicture_IsAsBigAsTheFeed_AtMostTheCap()
    {
        var cap = new Vector2Int(1280, 720);
        Assert.AreEqual(cap, LiveBackdrop.PictureSize(new Vector2(1920f, 1080f), cap), "full HD: the cap");
        Assert.AreEqual(new Vector2Int(640, 360), LiveBackdrop.PictureSize(new Vector2(640f, 360f), cap), "small: as small");
        Assert.AreEqual(new Vector2Int(976, 549), LiveBackdrop.PictureSize(new Vector2(970f, 400f), cap), "wide: covers the width, steps of 16");
        Assert.AreEqual(new Vector2Int(1248, 702), LiveBackdrop.PictureSize(new Vector2(800f, 700f), cap), "tall: covers the height");
        Vector2Int tiny = LiveBackdrop.PictureSize(Vector2.zero, cap);
        Assert.AreEqual(64, tiny.x, "never nothing");
    }

    /// <summary>What is open for the extras anyway: the doors (they walk through them), triggers and the figures standing about.</summary>
    private static bool WalkedThrough(Collider collider)
    {
        return collider.GetComponentInParent<AutomaticDoor>() != null
            || collider.GetComponentInParent<Doors.Door>() != null
            || collider.GetComponentInParent<PoliticalShift.Characters.CharacterAppearance>() != null;
    }

    /// <summary>Every object of the scene: where it is, whether it is on, which components are on.</summary>
    private static Dictionary<string, string> Snapshot(Scene scene)
    {
        var state = new Dictionary<string, string>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            int index = 0;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string key = $"{Path(t)}#{index++}";
                string behaviours = string.Join(",", t.GetComponents<Behaviour>().Where(b => b != null).Select(b => b.enabled ? "1" : "0"));
                state[key] = $"{t.localPosition:F4} {t.localRotation:F4} {t.localScale:F4} {t.gameObject.activeSelf} {behaviours}";
            }
        }

        return state;
    }

    private static string Path(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }

        return path;
    }
}
