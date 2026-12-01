using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hud;
using NUnit.Framework;
using PoliticalShift.Menus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/**
 * #3636: the main menu's backdrop is chosen when the game is built - the game scene itself, live
 * (default), or the videos. The choice from the command line and the editor, the clips left
 * out of a live build, the six anchors of the feed camera in the game scene, the scene asleep
 * behind the menu, and the hand-over of the loaded level.
 */
public class MenuBackdropTests
{
    private const string GameScenePath = "Assets/Game/Scenes/GameScene.unity";
    private const string MainMenuScenePath = "Assets/MainMenu/Scenes/MainMenu.unity";

    #region The choice

    [Test]
    public void Variants_ParseAndName()
    {
        Assert.IsTrue(MenuBackdrop.TryParse("live", out MenuBackdropKind kind));
        Assert.AreEqual(MenuBackdropKind.Live, kind);
        Assert.IsTrue(MenuBackdrop.TryParse(" VIDEO\n", out kind));
        Assert.AreEqual(MenuBackdropKind.Video, kind);
        Assert.IsFalse(MenuBackdrop.TryParse("3d", out _));
        Assert.IsFalse(MenuBackdrop.TryParse(null, out _));

        Assert.AreEqual("live", MenuBackdrop.Name(MenuBackdropKind.Live));
        Assert.AreEqual("video", MenuBackdrop.Name(MenuBackdropKind.Video));
        Assert.AreEqual(MenuBackdropKind.Live, MenuBackdrop.Default, "the live backdrop is the menu's; the videos only when asked for");
    }

    [Test]
    public void Build_ReadsTheCommandLine_ElseTheSetting()
    {
        string[] none = { "Unity", "-batchmode", "-quit" };
        Assert.IsTrue(MenuBackdropBuild.TryResolve(none, MenuBackdropKind.Live, out MenuBackdropKind kind, out string error));
        Assert.AreEqual(MenuBackdropKind.Live, kind, "without the argument: the checkout's setting");
        Assert.IsNull(error);

        string[] live = { "Unity", "-batchmode", MenuBackdrop.Argument, "live", "-quit" };
        Assert.IsTrue(MenuBackdropBuild.TryResolve(live, MenuBackdropKind.Video, out kind, out error));
        Assert.AreEqual(MenuBackdropKind.Live, kind);

        string[] video = { "Unity", MenuBackdrop.Argument, "Video" };
        Assert.IsTrue(MenuBackdropBuild.TryResolve(video, MenuBackdropKind.Live, out kind, out _));
        Assert.AreEqual(MenuBackdropKind.Video, kind, "the argument beats the setting");

        string[] wrong = { "Unity", MenuBackdrop.Argument, "movie" };
        Assert.IsFalse(MenuBackdropBuild.TryResolve(wrong, MenuBackdropKind.Video, out _, out error), "an unknown value stops the build");
        StringAssert.Contains("movie", error);

        string[] missing = { "Unity", MenuBackdrop.Argument };
        Assert.IsFalse(MenuBackdropBuild.TryResolve(missing, MenuBackdropKind.Video, out _, out error));
        Assert.IsNotNull(error);
    }

    [Test]
    public void AFreshCheckout_IsLive_InPlayModeAndInTheBuilds_VideoOnRequest()
    {
        string saved = EditorUserSettings.GetConfigValue(MenuBackdrop.EditorKey);
        try
        {
            EditorUserSettings.SetConfigValue(MenuBackdrop.EditorKey, string.Empty);
            Assert.AreEqual(MenuBackdropKind.Live, MenuBackdrop.EditorSetting, "play mode without a choice");

            string[] none = { "Unity", "-batchmode", "-quit" };
            Assert.IsTrue(MenuBackdropBuild.TryResolve(none, MenuBackdrop.EditorSetting, out MenuBackdropKind kind, out _));
            Assert.AreEqual(MenuBackdropKind.Live, kind, "a build without -menuBackdrop");
            Assert.IsFalse(MenuBackdropBuild.ShipsVideos(kind), "and without the clips");

            string[] video = { "Unity", "-batchmode", MenuBackdrop.Argument, "video", "-quit" };
            Assert.IsTrue(MenuBackdropBuild.TryResolve(video, MenuBackdrop.EditorSetting, out kind, out _));
            Assert.AreEqual(MenuBackdropKind.Video, kind, "-menuBackdrop video still brings the clips");
            Assert.IsTrue(MenuBackdropBuild.ShipsVideos(kind));
        }
        finally
        {
            EditorUserSettings.SetConfigValue(MenuBackdrop.EditorKey, saved);
        }
    }

    [Test]
    public void Player_ReadsTheBuildsResource_LiveWithoutIt()
    {
        Assert.AreEqual(MenuBackdropKind.Live, MenuBackdrop.FromResourceText("live"));
        Assert.AreEqual(MenuBackdropKind.Video, MenuBackdrop.FromResourceText("video"));
        Assert.AreEqual(MenuBackdropKind.Live, MenuBackdrop.FromResourceText(null), "a build without the file shows the live scene");
        Assert.AreEqual(MenuBackdropKind.Live, MenuBackdrop.FromResourceText("garbage"));
        Assert.AreEqual(MenuBackdrop.ResourceName + ".txt", Path.GetFileName(MenuBackdropBuild.AssetPath));
        StringAssert.Contains("/Resources", MenuBackdropBuild.Folder);
    }

    [Test]
    public void TheBuildsResource_StaysOutOfGit()
    {
        string ignore = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), ".gitignore"));
        StringAssert.Contains("/[Aa]ssets/MainMenu/Resources/", ignore);
        StringAssert.Contains("/[Aa]ssets/MainMenu/Resources.meta", ignore);
        Assert.IsFalse(AssetDatabase.IsValidFolder(MenuBackdropBuild.Folder), "only there for the duration of a build");
    }

    #endregion

    #region The clips in the build

    [Test]
    public void LiveBuild_LeavesTheClipsOut_EveryPlatform()
    {
        string root = Path.Combine(Path.GetTempPath(), "MenuBackdropTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            // Linux/Windows: <name>_Data/StreamingAssets; WebGL: StreamingAssets next to index.html.
            string desktop = Path.Combine(root, "Desktop");
            Touch(desktop, "PoliticalShift_Data/StreamingAssets/MenuFeeds/01_Outside.webm");
            Touch(desktop, "PoliticalShift_Data/StreamingAssets/MenuFeeds/02_Entrance.webm");
            Touch(desktop, "PoliticalShift_Data/StreamingAssets/Other/keep.txt");
            Touch(desktop, "PoliticalShift_Data/data.unity3d");
            string web = Path.Combine(root, "WebGL");
            Touch(web, "StreamingAssets/MenuFeeds/01_Outside.webm");
            Touch(web, "index.html");

            List<string> deleted = MenuBackdropBuild.StripVideos(desktop);
            CollectionAssert.AreEqual(new[]
            {
                "PoliticalShift_Data/StreamingAssets/MenuFeeds/01_Outside.webm",
                "PoliticalShift_Data/StreamingAssets/MenuFeeds/02_Entrance.webm",
            }, deleted);
            Assert.IsFalse(Directory.Exists(Path.Combine(desktop, "PoliticalShift_Data/StreamingAssets/MenuFeeds")));
            Assert.IsTrue(File.Exists(Path.Combine(desktop, "PoliticalShift_Data/StreamingAssets/Other/keep.txt")), "only the clips go");
            Assert.IsTrue(File.Exists(Path.Combine(desktop, "PoliticalShift_Data/data.unity3d")));

            string line = MenuBackdropBuild.Finish(MenuBackdropKind.Live, web);
            StringAssert.Contains("live", line);
            StringAssert.Contains("1 video", line);
            Assert.IsFalse(Directory.Exists(Path.Combine(web, "StreamingAssets")), "an emptied StreamingAssets goes with them");
            Assert.IsTrue(File.Exists(Path.Combine(web, "index.html")));

            Assert.AreEqual(0, Directory.GetFiles(root, "*.webm", SearchOption.AllDirectories).Length, "no clip in a live build");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Test]
    public void VideoBuild_KeepsTheClips()
    {
        string root = Path.Combine(Path.GetTempPath(), "MenuBackdropTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            Touch(root, "StreamingAssets/MenuFeeds/01_Outside.webm");
            Assert.IsTrue(MenuBackdropBuild.ShipsVideos(MenuBackdropKind.Video));
            Assert.IsFalse(MenuBackdropBuild.ShipsVideos(MenuBackdropKind.Live));
            StringAssert.Contains("video", MenuBackdropBuild.Finish(MenuBackdropKind.Video, root));
            Assert.IsTrue(File.Exists(Path.Combine(root, "StreamingAssets/MenuFeeds/01_Outside.webm")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Test]
    public void TheClips_AreWhereStripVideosLooks()
    {
        Assert.IsTrue(AssetDatabase.IsValidFolder("Assets/StreamingAssets/" + MenuBackdropBuild.VideoFolder));
        foreach (MainMenuController.Feed feed in MenuFeeds())
        {
            if (!string.IsNullOrEmpty(feed.File))
            {
                StringAssert.StartsWith(MenuBackdropBuild.VideoFolder + "/", feed.File, "every clip in the folder a live build leaves out");
            }
        }
    }

    [Test]
    public void BuildScripts_NameTheBackdrop_AndLeaveTheClipsOut()
    {
        foreach (string script in new[] { "Assets/Game/Editor/PlatformBuild.cs", "Assets/Game/Editor/CommitBuild.cs" })
        {
            string text = File.ReadAllText(script);
            StringAssert.Contains("MenuBackdropBuild.TryResolveForThisBuild", text, script);
            StringAssert.Contains("MenuBackdropBuild.Write", text, script);
            StringAssert.Contains("MenuBackdropBuild.Remove", text, script);
            StringAssert.Contains("MenuBackdropBuild.Finish", text, script);
        }
    }

    #endregion

    #region The game scene behind the menu

    [Test]
    public void GameScene_HasAnAnchorForEveryFeed_InFreeSpace_LookingAtSomething()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        try
        {
            Physics.SyncTransforms();
            MenuFeedAnchor[] anchors = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MenuFeedAnchor>(true)).ToArray();
            List<MainMenuController.Feed> feeds = MenuFeeds();
            Assert.AreEqual(6, feeds.Count);
            Assert.AreEqual(feeds.Count, anchors.Length, "one anchor per camera of the broadcast");

            foreach (MainMenuController.Feed feed in feeds)
            {
                MenuFeedAnchor[] matching = anchors.Where(anchor => anchor.CaptionKey == feed.CaptionKey).ToArray();
                Assert.AreEqual(1, matching.Length, feed.CaptionKey);
                MenuFeedAnchor anchor = matching[0];
                Vector3 position = anchor.transform.position;
                Assert.IsTrue(anchor.gameObject.activeInHierarchy, anchor.name);
                Assert.IsFalse(Physics.CheckSphere(position, 0.2f, ~0, QueryTriggerInteraction.Ignore), $"{anchor.name} is stuck in something");

                // Its whole move, start and end, stays out of the walls too.
                anchor.PoseAt(1f, out Vector3 end, out _);
                Assert.IsFalse(Physics.CheckSphere(end, 0.2f, ~0, QueryTriggerInteraction.Ignore), $"{anchor.name} moves into something");
                Assert.IsFalse(Physics.Linecast(position, end, ~0, QueryTriggerInteraction.Ignore), $"{anchor.name} moves through something");
                Assert.IsTrue(Physics.Raycast(position, anchor.transform.forward, 80f, ~0, QueryTriggerInteraction.Ignore), $"{anchor.name} looks at nothing");
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void Anchor_PansAndPushesSoftly()
    {
        Quaternion look = Quaternion.Euler(10f, 90f, 0f);
        MenuFeedAnchor.Pose(Vector3.zero, look, 10f, 2f, 0f, out Vector3 start, out Quaternion startRotation);
        MenuFeedAnchor.Pose(Vector3.zero, look, 10f, 2f, 1f, out Vector3 end, out Quaternion endRotation);
        MenuFeedAnchor.Pose(Vector3.zero, look, 10f, 2f, 0.5f, out Vector3 middle, out Quaternion middleRotation);

        Assert.AreEqual(0f, start.magnitude, 1e-4f);
        Assert.AreEqual(2f, end.x, 1e-3f, "forward along the floor, not into it");
        Assert.AreEqual(0f, end.y, 1e-4f);
        Assert.AreEqual(85f, startRotation.eulerAngles.y, 1e-2f);
        Assert.AreEqual(95f, endRotation.eulerAngles.y, 1e-2f);
        Assert.AreEqual(90f, middleRotation.eulerAngles.y, 1e-2f);
        Assert.AreEqual(1f, middle.x, 1e-3f);
        Assert.AreEqual(10f, endRotation.eulerAngles.x, 1e-2f, "the tilt stays");
    }

    [Test]
    public void Dormancy_SilencesTheGame_KeepsTheSet()
    {
        var holder = new GameObject("Dormancy (#3636 test)");
        try
        {
            Assert.IsTrue(SceneDormancy.Sleeps(holder.AddComponent<AudioSource>()), "no sound");
            Assert.IsTrue(SceneDormancy.Sleeps(holder.AddComponent<Camera>()), "no camera but the feed's");
            Assert.IsTrue(SceneDormancy.Sleeps(holder.AddComponent<PoliticalShift.Sounds.IndoorFloors>()), "the game's scripts sleep");
            Assert.IsTrue(SceneDormancy.Sleeps(holder.AddComponent<UnityEngine.EventSystems.EventSystem>()));
            Assert.IsFalse(SceneDormancy.Sleeps(holder.AddComponent<Light>()), "the set keeps its light");
            Assert.IsFalse(SceneDormancy.Sleeps(holder.AddComponent<Ambience.SimpleMotion>()), "what merely moves keeps moving");
            Assert.IsFalse(SceneDormancy.Sleeps(null));

            var world = new GameObject("World Canvas").AddComponent<Canvas>();
            world.transform.SetParent(holder.transform);
            world.renderMode = RenderMode.WorldSpace;
            Assert.IsFalse(SceneDormancy.Sleeps(world), "signs in the world stay");
            Assert.IsFalse(SceneDormancy.Sleeps(world.gameObject.AddComponent<Image>()));

            var screen = new GameObject("Screen Canvas").AddComponent<Canvas>();
            screen.renderMode = RenderMode.ScreenSpaceOverlay;
            screen.transform.SetParent(holder.transform);
            Assert.IsTrue(SceneDormancy.Sleeps(screen), "nothing of the game over the menu");
        }
        finally
        {
            Object.DestroyImmediate(holder);
        }
    }

    [Test]
    public void WhatKeepsRunning_NeitherPlaysNorReadsTheGame()
    {
        Dictionary<Type, MonoScript> scripts = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(script => script != null && script.GetClass() != null)
            .GroupBy(script => script.GetClass())
            .ToDictionary(group => group.Key, group => group.First());

        foreach (Type type in SceneDormancy.KeepsRunning)
        {
            Assert.IsTrue(scripts.TryGetValue(type, out MonoScript script), type.Name);
            string text = script.text;
            foreach (string forbidden in new[] { "Sfx.", "AudioSource", "GameManager", "Schedule.", "Campaign." })
            {
                Assert.IsFalse(text.Contains(forbidden), $"{type.Name} uses {forbidden} - it would not stay a set");
            }
        }
    }

    [Test]
    public void GameScene_Asleep_HasNoSoundCameraOrGame_AndWakesAsItWas()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        try
        {
            Behaviour[] all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Behaviour>(true)).ToArray();
            Dictionary<Behaviour, bool> before = all.ToDictionary(behaviour => behaviour, behaviour => behaviour.enabled);

            var dormancy = new SceneDormancy();
            dormancy.Sleep(scene);
            Assert.Greater(dormancy.Count, 100);
            Assert.IsFalse(all.OfType<AudioSource>().Any(source => source.enabled), "no sound");
            Assert.IsFalse(all.OfType<Camera>().Any(camera => camera.enabled), "no camera");
            Assert.IsFalse(all.OfType<PoliticalShift.Voters.VoterSpawner>().Any(spawner => spawner.enabled), "no voters");
            Assert.IsFalse(all.OfType<PoliticalShift.Sounds.StreetAmbience>().Any(street => street.enabled));
            Assert.IsFalse(all.OfType<Canvas>().Any(canvas => canvas.enabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace),
                "nothing drawn over the menu");
            Assert.IsTrue(all.OfType<Light>().Where(light => before[light]).All(light => light.enabled), "the lights stay on");
            Assert.IsTrue(all.OfType<PoliticalShift.Characters.CharacterAppearance>().All(look => look.enabled == before[look]), "the figures get their looks");

            dormancy.Wake();
            Assert.AreEqual(0, dormancy.Count);
            foreach (Behaviour behaviour in all)
            {
                Assert.AreEqual(before[behaviour], behaviour.enabled, $"{behaviour.name} ({behaviour.GetType().Name}) wakes as it was");
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    #endregion

    #region The hand-over

    private sealed class FakeLevel : PreloadedLevel.ILevel
    {
        public string SceneName { get; set; } = "GameScene";

        public int Entered;

        public void Enter(Action<Scene> setUp)
        {
            Entered++;
            setUp(default);
        }
    }

    [Test]
    public void PreloadedLevel_IsTakenOnce_ForItsOwnScene()
    {
        var level = new FakeLevel();
        int setUps = 0;
        try
        {
            PreloadedLevel.Offer(level);
            Assert.IsFalse(PreloadedLevel.TryEnter("MainMenu", _ => setUps++), "another scene loads as always");
            Assert.AreEqual(0, level.Entered);

            Assert.IsTrue(PreloadedLevel.TryEnter("GameScene", _ => setUps++));
            Assert.AreEqual(1, level.Entered);
            Assert.AreEqual(1, setUps, "set up like a freshly loaded level");
            Assert.IsNull(PreloadedLevel.Offered, "used up: a restart loads the scene again");
            Assert.IsFalse(PreloadedLevel.TryEnter("GameScene", _ => setUps++));

            var other = new FakeLevel();
            PreloadedLevel.Offer(level);
            PreloadedLevel.Withdraw(other);
            Assert.AreSame(level, PreloadedLevel.Offered, "only the holder takes it back");
            PreloadedLevel.Withdraw(level);
            Assert.IsNull(PreloadedLevel.Offered);
        }
        finally
        {
            PreloadedLevel.Withdraw(level);
        }
    }

    [Test]
    public void GameManager_LoadsThroughThePreloadedLevel()
    {
        string text = File.ReadAllText("Assets/Game/Scripts/GameManager.cs");
        int tryEnter = text.IndexOf("PreloadedLevel.TryEnter(sceneName, SetUpScene)", StringComparison.Ordinal);
        int load = text.IndexOf("SceneManager.LoadScene(sceneName)", StringComparison.Ordinal);
        Assert.Greater(tryEnter, 0);
        Assert.Greater(load, tryEnter, "the loaded level first, a fresh load otherwise");
    }

    #endregion

    #region The feed

    private sealed class FakeSource : UiVideoFeed.ILiveSource
    {
        public Texture Live;
        public int Selected = -1;
        public float Seconds;

        public void Select(int clip, float seconds)
        {
            Selected = clip;
            Seconds = seconds;
        }

        public Texture Picture(int clip) => clip == Selected ? Live : null;
    }

    [Test]
    public void Feed_ShowsTheLivePicture_ElseTheStill()
    {
        var area = new GameObject("Feed (#3636 test)", typeof(RectTransform));
        var still = new Texture2D(16, 9);
        var live = new Texture2D(16, 9);
        try
        {
            UiVideoFeed feed = area.AddComponent<UiVideoFeed>();
            feed.Build((RectTransform)area.transform, new Vector2Int(1280, 720));
            var clips = new[]
            {
                new UiVideoFeed.Clip { Poster = still, StillSeconds = 7f },
                new UiVideoFeed.Clip { Poster = still, StillSeconds = 7f },
            };

            var source = new FakeSource();
            feed.LiveSource = source;
            feed.LiveSeconds = 8f;
            feed.Play(clips, 0);
            Assert.AreEqual(0, source.Selected, "the source hears of every cut");
            Assert.AreEqual(8f, source.Seconds);
            Assert.AreSame(still, feed.Screen.texture, "no live picture yet: the still");
            Assert.IsFalse(feed.ShowsLive);

            source.Live = live;
            feed.CutToNext();
            Assert.AreEqual(1, source.Selected);
            Assert.AreSame(live, feed.Screen.texture, "live once the source has a picture");
            Assert.IsTrue(feed.ShowsLive);
        }
        finally
        {
            Object.DestroyImmediate(area);
            Object.DestroyImmediate(still);
            Object.DestroyImmediate(live);
        }
    }

    [Test]
    public void Cut_GoesFromLiveToLive_TheStillOnlyBeforeTheFirstPicture()
    {
        // #3650: at a cut the feed asked for the new clip's picture before the camera had
        // filmed its anchor, and showed the still for that frame.
        const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var holder = new GameObject("Live (#3650 test)", typeof(RectTransform));
        var target = new RenderTexture(64, 36, 0);
        var still = new Texture2D(16, 9);
        LiveBackdrop live = null;
        void Set(string field, object value) => typeof(LiveBackdrop).GetField(field, Fields).SetValue(live, value);
        object PhaseOf(string name) => Enum.Parse(typeof(LiveBackdrop).GetNestedType("Phase", System.Reflection.BindingFlags.NonPublic), name);
        try
        {
            var a = new GameObject("A").AddComponent<MenuFeedAnchor>();
            var b = new GameObject("B").AddComponent<MenuFeedAnchor>();
            a.transform.SetParent(holder.transform);
            b.transform.SetParent(holder.transform);
            live = holder.AddComponent<LiveBackdrop>();
            Set("m_Shots", new List<MenuFeedAnchor> { a, b, null });
            Set("m_Target", target);
            Set("m_Phase", PhaseOf("OnAir"));

            live.Select(0, 8f);
            Assert.IsNull(live.Picture(0), "nothing filmed yet: the still");
            Set("m_ShownShot", 0);
            Assert.AreSame(target, live.Picture(0));

            live.Select(1, 8f);
            Assert.AreSame(target, live.Picture(1), "the cut: live at once, no still in between");
            Assert.IsNull(live.Picture(0), "only the clip on air");
            live.Select(2, 8f);
            Assert.IsNull(live.Picture(2), "a clip without an anchor keeps its still");

            // In the feed: the frame of the cut shows the live picture.
            UiVideoFeed feed = holder.AddComponent<UiVideoFeed>();
            feed.Build((RectTransform)holder.transform, new Vector2Int(1280, 720));
            var clips = new[]
            {
                new UiVideoFeed.Clip { Poster = still, StillSeconds = 7f },
                new UiVideoFeed.Clip { Poster = still, StillSeconds = 7f },
            };

            feed.LiveSource = live;
            feed.Play(clips, 0);
            Assert.AreSame(target, feed.Screen.texture);
            feed.CutToNext();
            Assert.AreEqual(1, feed.Current);
            Assert.AreSame(target, feed.Screen.texture, "the cut's frame is live");
            Assert.IsTrue(feed.ShowsLive);
        }
        finally
        {
            if (live != null)
            {
                // Nothing of the backdrop to tidy up: it never ran.
                Set("m_Target", null);
                Set("m_Phase", PhaseOf("Gone"));
            }

            Object.DestroyImmediate(holder);
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(still);
        }
    }

    [Test]
    public void MainMenu_LiveFeed_IsCapped()
    {
        var controller = MenuController(out Scene scene);
        try
        {
            var so = new SerializedObject(controller);
            Vector2Int size = so.FindProperty("m_LiveSize").vector2IntValue;
            float fps = so.FindProperty("m_LiveFramesPerSecond").floatValue;
            Assert.LessOrEqual(size.x * size.y, 1280 * 720, "at most 720p, however big the screen (#3652)");
            Assert.GreaterOrEqual(size.x, 1280, "sharp on a full HD screen (#3652)");
            Assert.AreEqual(16f / 9f, size.x / (float)size.y, 0.01f);
            Assert.LessOrEqual(fps, 30f, "a capped frame rate of its own");
            Assert.GreaterOrEqual(fps, 10f);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    #endregion

    private static List<MainMenuController.Feed> MenuFeeds()
    {
        MainMenuController controller = MenuController(out Scene scene);
        try
        {
            var so = new SerializedObject(controller);
            SerializedProperty feeds = so.FindProperty("m_Feeds");
            var list = new List<MainMenuController.Feed>();
            for (int i = 0; i < feeds.arraySize; i++)
            {
                SerializedProperty feed = feeds.GetArrayElementAtIndex(i);
                list.Add(new MainMenuController.Feed
                {
                    File = feed.FindPropertyRelative("File").stringValue,
                    CaptionKey = feed.FindPropertyRelative("CaptionKey").stringValue,
                });
            }

            return list;
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static MainMenuController MenuController(out Scene scene)
    {
        scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Additive);
        MainMenuController controller = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MainMenuController>(true)).FirstOrDefault();
        Assert.IsNotNull(controller, "the main menu has its controller");
        return controller;
    }

    private static void Touch(string root, string relative)
    {
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "x");
    }
}
