using System.Collections.Generic;
using System.IO;
using Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/**
 * Builds the dummy menus: the MainMenu scene, the SettingsMenu and PauseMenu
 * prefabs and the SettingsManager prefab, wires them up, puts the managers into
 * the game scene and sets the build settings.
 *
 * Run it once through Tools > Political Shift > Build Menu Dummies. The results are
 * ordinary assets - style them in the editor afterwards. Running it again rebuilds
 * the scene and the two menu prefabs from scratch and throws such changes away.
 */
public static class MenuDummyBuilder
{
    private const string MainMenuScenePath = "Assets/MainMenu/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Game/Scenes/GameScene.unity";
    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

    private const string GameManagerPrefabPath = "Assets/Game/Prefabs/Common/GameManager.prefab";
    private const string SettingsManagerPrefabPath = "Assets/Components/Settings/Prefabs/SettingsManager.prefab";
    private const string SettingsMenuPrefabPath = "Assets/Components/Settings/Prefabs/SettingsMenu.prefab";
    private const string PauseMenuPrefabPath = "Assets/PauseMenu/Prefabs/PauseMenu.prefab";

    private const string DialogTitle = "Menu Dummies";

    /// <summary>
    /// String table of all menu texts. The key of a text is the name of its object
    /// (see LocalizeTextChildren) - the texts set here are only what the editor shows.
    /// </summary>
    private const string MenuTable = "Menu";

    private const int UiLayer = 5;

    private static readonly Color BackgroundColor = new Color(0.10f, 0.11f, 0.14f, 1f);
    private static readonly Color WindowColor = new Color(0.17f, 0.18f, 0.22f, 1f);
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.75f);
    private static readonly Color TextColor = new Color(0.92f, 0.92f, 0.92f, 1f);

    private static DefaultControls.Resources s_Resources;
    private static Font s_Font;

    [MenuItem("Tools/Political Shift/Build Menu Dummies")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(DialogTitle, "Stop play mode first.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(GameManagerPrefabPath) == null)
        {
            EditorUtility.DisplayDialog(DialogTitle, $"GameManager prefab not found at {GameManagerPrefabPath}.", "OK");
            return;
        }

        if (File.Exists(MainMenuScenePath) && !EditorUtility.DisplayDialog(
                DialogTitle,
                "The MainMenu scene and the SettingsMenu / PauseMenu prefabs already exist. Rebuilding replaces them - changes made to them in the editor are lost.",
                "Rebuild",
                "Cancel"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Run();
    }

    /// <summary>
    /// The same build without any dialog, for automation. Replaces what is there and
    /// throws away unsaved changes of the open scene - the caller has to make sure
    /// that is fine.
    /// </summary>
    public static void BuildWithoutPrompt()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Run();
        }
    }

    private static void Run()
    {
        LoadSharedResources();

        // The prefabs are assembled in a fresh scene, which then becomes the main menu.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject settingsManagerPrefab = BuildSettingsManagerPrefab();
        GameObject settingsMenuPrefab = BuildSettingsMenuPrefab();
        GameObject pauseMenuPrefab = BuildPauseMenuPrefab(settingsMenuPrefab);
        GameObject gameManagerPrefab = AssignPauseMenu(pauseMenuPrefab);

        BuildMainMenuScene(gameManagerPrefab, settingsManagerPrefab, settingsMenuPrefab);
        EnsureFolder(MainMenuScenePath);
        EditorSceneManager.SaveScene(scene, MainMenuScenePath);

        AddManagersToGameScene(gameManagerPrefab, settingsManagerPrefab);
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

        Debug.Log($"{nameof(MenuDummyBuilder)}: main menu, settings menu and pause menu built.");
    }

    #region Assets

    /// <summary>
    /// Kept if it already exists: the audio mixer is assigned on this prefab by hand
    /// and must survive a rebuild.
    /// </summary>
    private static GameObject BuildSettingsManagerPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsManagerPrefabPath);
        if (existing != null)
        {
            return existing;
        }

        var root = new GameObject("SettingsManager", typeof(SettingsManager));

        return SavePrefab(root, SettingsManagerPrefabPath);
    }

    private static GameObject BuildSettingsMenuPrefab()
    {
        GameObject root = CreateStretchedImage(null, "SettingsMenu", DimColor);
        var controller = root.AddComponent<SettingsMenuController>();

        RectTransform window = CreateColumn(root.transform, "Window", 760f, 40);
        window.gameObject.AddComponent<Image>().color = WindowColor;

        CreateLabel(window, "SettingsTitle", "Settings", 48, TextAnchor.MiddleCenter, 90f);

        Slider master = CreateSliderRow(window, "MasterVolume", "Master Volume");
        Slider music = CreateSliderRow(window, "MusicVolume", "Music Volume");
        Slider sfx = CreateSliderRow(window, "SfxVolume", "SFX Volume");
        Slider ui = CreateSliderRow(window, "UiVolume", "UI Volume");
        Dropdown language = CreateDropdownRow(window, "Language", "Language", new[] { "Deutsch", "English" });

        CreateSpacer(window, 20f);
        Button back = CreateButton(window, "BackButton", "Back");

        SetReference(controller, "m_MasterSlider", master);
        SetReference(controller, "m_MusicSlider", music);
        SetReference(controller, "m_SfxSlider", sfx);
        SetReference(controller, "m_UiSlider", ui);
        SetReference(controller, "m_LanguageDropdown", language);
        SetReference(controller, "m_BackButton", back);

        return SavePrefab(root, SettingsMenuPrefabPath);
    }

    private static GameObject BuildPauseMenuPrefab(GameObject settingsMenuPrefab)
    {
        // Above the interaction prompt and HUD, below the player's fade overlay (1000).
        GameObject root = CreateCanvas("PauseMenu", 500);
        var controller = root.AddComponent<PauseMenuController>();

        GameObject panel = CreateStretchedImage(root.transform, "Panel", DimColor);

        RectTransform buttons = CreateColumn(panel.transform, "ButtonPanel", 500f, 0);
        CreateLabel(buttons, "PauseTitle", "Pause", 72, TextAnchor.MiddleCenter, 140f);
        Button resume = CreateButton(buttons, "ResumeButton", "Resume");
        Button restart = CreateButton(buttons, "RestartButton", "Restart");
        Button settings = CreateButton(buttons, "SettingsButton", "Settings");
        Button mainMenu = CreateButton(buttons, "MainMenuButton", "Main Menu");
        Button closeGame = CreateButton(buttons, "CloseGameButton", "Close Game");

        SettingsMenuController settingsMenu = InstantiateSettingsMenu(settingsMenuPrefab, panel.transform);

        EventSystem eventSystem = CreateEventSystem(root.transform);

        // Closed until the game is paused.
        panel.SetActive(false);

        AddLocalization(root, DropdownTexts(settingsMenu));

        SetReference(controller, "m_Panel", panel);
        SetReference(controller, "m_ButtonPanel", buttons.gameObject);
        SetReference(controller, "m_ResumeButton", resume);
        SetReference(controller, "m_RestartButton", restart);
        SetReference(controller, "m_SettingsButton", settings);
        SetReference(controller, "m_MainMenuButton", mainMenu);
        SetReference(controller, "m_CloseGameButton", closeGame);
        SetReference(controller, "m_SettingsMenu", settingsMenu);
        SetReference(controller, "m_EventSystem", eventSystem);

        return SavePrefab(root, PauseMenuPrefabPath);
    }

    private static GameObject AssignPauseMenu(GameObject pauseMenuPrefab)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameManagerPrefabPath);
        GameManager manager = prefab.GetComponent<GameManager>();

        SetReference(manager, "m_PauseMenuPrefab", pauseMenuPrefab.GetComponent<PauseMenuController>());

        EditorUtility.SetDirty(manager);
        PrefabUtility.SavePrefabAsset(prefab);

        return prefab;
    }

    #endregion

    #region Scenes

    private static void BuildMainMenuScene(GameObject gameManagerPrefab, GameObject settingsManagerPrefab, GameObject settingsMenuPrefab)
    {
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 1f, -10f);

        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = BackgroundColor;

        PrefabUtility.InstantiatePrefab(gameManagerPrefab);
        PrefabUtility.InstantiatePrefab(settingsManagerPrefab);

        CreateEventSystem(null);

        GameObject canvas = CreateCanvas("MainMenuCanvas", 0);
        var controller = canvas.AddComponent<MainMenuController>();

        CreateStretchedImage(canvas.transform, "Background", BackgroundColor);

        RectTransform buttons = CreateColumn(canvas.transform, "ButtonPanel", 500f, 0);
        Text title = CreateLabel(buttons, "GameTitle", "Political Shift", 72, TextAnchor.MiddleCenter, 160f);
        Button play = CreateButton(buttons, "PlayButton", "Play Game");
        Button settings = CreateButton(buttons, "SettingsButton", "Settings");
        Button exit = CreateButton(buttons, "ExitButton", "Exit");

        SettingsMenuController settingsMenu = InstantiateSettingsMenu(settingsMenuPrefab, canvas.transform);

        // The title is the name of the game and stays as it is in every language.
        var ignored = new List<Text> { title };
        ignored.AddRange(DropdownTexts(settingsMenu));
        AddLocalization(canvas, ignored);

        Finish(canvas);

        SetReference(controller, "m_ButtonPanel", buttons.gameObject);
        SetReference(controller, "m_PlayButton", play);
        SetReference(controller, "m_SettingsButton", settings);
        SetReference(controller, "m_ExitButton", exit);
        SetReference(controller, "m_SettingsMenu", settingsMenu);
    }

    /// <summary>
    /// The game scene carries its own managers so it can be started directly in the
    /// editor; coming from the menu the duplicates remove themselves.
    /// </summary>
    private static void AddManagersToGameScene(GameObject gameManagerPrefab, GameObject settingsManagerPrefab)
    {
        if (!File.Exists(GameScenePath))
        {
            Debug.LogWarning($"{nameof(MenuDummyBuilder)}: {GameScenePath} not found - add the GameManager prefab to the game scene by hand.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        bool changed = false;

        if (!SceneContains<GameManager>(scene))
        {
            PrefabUtility.InstantiatePrefab(gameManagerPrefab, scene);
            changed = true;
        }

        if (!SceneContains<SettingsManager>(scene))
        {
            PrefabUtility.InstantiatePrefab(settingsManagerPrefab, scene);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>Main menu first, the game scene second; the unused sample scene goes.</summary>
    private static void UpdateBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MainMenuScenePath, true),
        };

        if (File.Exists(GameScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(GameScenePath, true));
        }

        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path != MainMenuScenePath && existing.path != GameScenePath && existing.path != SampleScenePath)
            {
                scenes.Add(existing);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static bool SceneContains<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<T>(true) != null)
            {
                return true;
            }
        }

        return false;
    }

    #endregion

    #region UI Building Blocks

    private static void LoadSharedResources()
    {
        s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        s_Resources = new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
            knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
            checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
            dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
            mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
        };
    }

    private static GameObject CreateCanvas(string name, int sortingOrder)
    {
        var canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        UiScaling.UiScale.Configure(canvasObject.GetComponent<CanvasScaler>());

        return canvasObject;
    }

    private static EventSystem CreateEventSystem(Transform parent)
    {
        var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        if (parent != null)
        {
            eventSystemObject.transform.SetParent(parent, false);
        }

        // Adding the module in the editor assigns default actions that only exist in
        // memory and can't be saved. Cleared, the module assigns them itself at runtime.
        eventSystemObject.GetComponent<InputSystemUIInputModule>().UnassignActions();

        return eventSystemObject.GetComponent<EventSystem>();
    }

    private static GameObject CreateStretchedImage(Transform parent, string name, Color color)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));

        if (parent != null)
        {
            imageObject.transform.SetParent(parent, false);
        }

        var rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        imageObject.GetComponent<Image>().color = color;

        return imageObject;
    }

    /// <summary>A centered column of the given width that grows with its content.</summary>
    private static RectTransform CreateColumn(Transform parent, string name, float width, int padding)
    {
        var columnObject = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        columnObject.transform.SetParent(parent, false);

        var rect = (RectTransform)columnObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, 0f);

        var layout = columnObject.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        columnObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return rect;
    }

    private static Text CreateLabel(Transform parent, string name, string text, int fontSize, TextAnchor alignment, float height)
    {
        var labelObject = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        labelObject.transform.SetParent(parent, false);

        var label = labelObject.GetComponent<Text>();
        label.text = text;
        label.font = s_Font;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = TextColor;
        label.raycastTarget = false;

        labelObject.GetComponent<LayoutElement>().preferredHeight = height;

        return label;
    }

    private static void CreateSpacer(Transform parent, float height)
    {
        var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        spacer.transform.SetParent(parent, false);
        spacer.GetComponent<LayoutElement>().preferredHeight = height;
    }

    private static Button CreateButton(Transform parent, string name, string label)
    {
        GameObject buttonObject = DefaultControls.CreateButton(s_Resources);
        buttonObject.name = name;
        buttonObject.transform.SetParent(parent, false);

        buttonObject.AddComponent<LayoutElement>().preferredHeight = 70f;

        var text = buttonObject.GetComponentInChildren<Text>();
        text.gameObject.name = name + "Text";
        text.text = label;
        text.font = s_Font;
        text.fontSize = 30;

        return buttonObject.GetComponent<Button>();
    }

    /// <summary>A row with a label on the left; the control is added by the caller.</summary>
    private static Transform CreateRow(Transform parent, string name, string label)
    {
        var rowObject = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        rowObject.transform.SetParent(parent, false);

        var layout = rowObject.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 20f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        rowObject.GetComponent<LayoutElement>().preferredHeight = 56f;

        Text text = CreateLabel(rowObject.transform, name + "Label", label, 28, TextAnchor.MiddleLeft, 44f);
        text.GetComponent<LayoutElement>().preferredWidth = 260f;

        return rowObject.transform;
    }

    private static Slider CreateSliderRow(Transform parent, string name, string label)
    {
        Transform row = CreateRow(parent, name, label);

        GameObject sliderObject = DefaultControls.CreateSlider(s_Resources);
        sliderObject.name = name + "Slider";
        sliderObject.transform.SetParent(row, false);

        var element = sliderObject.AddComponent<LayoutElement>();
        element.flexibleWidth = 1f;
        element.preferredHeight = 24f;

        var slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;

        return slider;
    }

    private static Dropdown CreateDropdownRow(Transform parent, string name, string label, string[] options)
    {
        Transform row = CreateRow(parent, name, label);

        GameObject dropdownObject = DefaultControls.CreateDropdown(s_Resources);
        dropdownObject.name = name + "Dropdown";
        dropdownObject.transform.SetParent(row, false);

        var element = dropdownObject.AddComponent<LayoutElement>();
        element.flexibleWidth = 1f;
        element.preferredHeight = 44f;

        var dropdown = dropdownObject.GetComponent<Dropdown>();
        dropdown.ClearOptions();
        dropdown.AddOptions(new List<string>(options));

        // The default control is laid out for 14 px text; make the list readable at
        // the reference resolution.
        dropdown.captionText.fontSize = 22;
        dropdown.itemText.fontSize = 22;

        RectTransform template = dropdown.template;
        template.sizeDelta = new Vector2(0f, 200f);

        if (template.Find("Viewport/Content") is RectTransform content)
        {
            content.sizeDelta = new Vector2(0f, 48f);
        }

        if (template.Find("Viewport/Content/Item") is RectTransform item)
        {
            item.sizeDelta = new Vector2(0f, 40f);
        }

        return dropdown;
    }

    private static SettingsMenuController InstantiateSettingsMenu(GameObject settingsMenuPrefab, Transform parent)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(settingsMenuPrefab, parent);

        // Closed until its menu opens it.
        instance.SetActive(false);

        return instance.GetComponent<SettingsMenuController>();
    }

    #endregion

    #region Localization

    /// <summary>
    /// Translates every text below the root by its object name. The listed texts are
    /// left alone - without that the component would report them as missing keys.
    /// </summary>
    private static void AddLocalization(GameObject root, List<Text> ignored)
    {
        var localization = root.AddComponent<LocalizeTextChildren>();

        var serializedObject = new SerializedObject(localization);

        serializedObject.FindProperty("m_Table.m_TableReference.m_TableCollectionName").stringValue = MenuTable;

        SerializedProperty ignoredProperty = serializedObject.FindProperty("m_ChildrenToIgnore");
        ignoredProperty.arraySize = ignored.Count;
        for (int i = 0; i < ignored.Count; i++)
        {
            ignoredProperty.GetArrayElementAtIndex(i).objectReferenceValue = ignored[i];
        }

        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>The language names in the dropdown are shown in their own language.</summary>
    private static List<Text> DropdownTexts(SettingsMenuController settingsMenu)
    {
        var texts = new List<Text>();

        foreach (Dropdown dropdown in settingsMenu.GetComponentsInChildren<Dropdown>(true))
        {
            texts.Add(dropdown.captionText);
            texts.Add(dropdown.itemText);
        }

        return texts;
    }

    #endregion

    #region Helpers

    /// <summary>Same font and the UI layer on everything below the root.</summary>
    private static void Finish(GameObject root)
    {
        foreach (Text text in root.GetComponentsInChildren<Text>(true))
        {
            text.font = s_Font;
        }

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            // Objects inside a nested prefab keep what their own prefab says.
            if (!PrefabUtility.IsPartOfPrefabInstance(child.gameObject))
            {
                child.gameObject.layer = UiLayer;
            }
        }
    }

    private static GameObject SavePrefab(GameObject root, string path)
    {
        Finish(root);
        EnsureFolder(path);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);

        return prefab;
    }

    private static void EnsureFolder(string assetPath)
    {
        string folder = Path.GetDirectoryName(assetPath);

        if (!Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }
    }

    private static void SetReference(Object target, string propertyName, Object value)
    {
        var serializedObject = new SerializedObject(target);
        SerializedProperty property = serializedObject.FindProperty(propertyName);

        if (property == null)
        {
            Debug.LogError($"{nameof(MenuDummyBuilder)}: {target.GetType().Name} has no field '{propertyName}'.");
            return;
        }

        property.objectReferenceValue = value;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    #endregion
}
