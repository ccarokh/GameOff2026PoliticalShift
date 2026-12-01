using System;
using System.Collections.Generic;
using Hud;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PoliticalShift.Menus
{
    /**
     * The live backdrop of the main menu (#3636, MenuBackdrop.Live): the game scene itself,
     * loaded behind the menu and filmed by one camera - the pattern of a background map that
     * shows a still until it has loaded.
     *
     * 1. Loading: once the menu's texts can load, the game scene is loaded additively and in
     *    the background (low priority). It is let in (its objects created - the one big
     *    hitch) only while MayActivate: the menu allows it during the switch-on, the title and
     *    the cuts, never in the middle of its rows. Right after it has loaded the scene is put
     *    to sleep (SceneDormancy): no clock, voters, player, HUD or sounds - a set. Extras of
     *    the menu's own walk about it instead (MenuExtras, #3652): voters queuing, voting and
     *    leaving, guards, helpers counting, people passing by.
     * 2. Warming up: the extras are built, a few a frame; then the feed camera films every
     *    anchor once, a frame each, so the shaders of every position are ready before the
     *    first one is on air.
     * 3. On air (UiVideoFeed.ILiveSource): the feed asks for clip after clip; the camera jumps
     *    to the anchor with that clip's caption (MenuFeedAnchor), moves with it slowly and
     *    renders into a RenderTexture at its own capped frame rate - as big as the feed is on
     *    the screen (Fit), at most the size Begin was given (#3652). A cut goes from live
     *    to live (#3650); a clip without an anchor keeps its still. The camera is the only one rendering the scene: the menu's
     *    own cameras only clear the screen while the scene is there.
     * 4. Starting the level (PreloadedLevel): "Play" makes the loaded scene the running one
     *    instead of loading it again - the extras go and the door they opened is shut, the menu
     *    goes at once, GameManager sets the level up, the scene wakes and starts, and the menu
     *    scene is unloaded. Asked before the scene has
     *    loaded, it waits for it (at full priority) and starts then.
     *
     * The lighting (ambient, fog, sun) of the active scene counts; the menu stays the active
     * scene while it runs, so it takes the game scene's for as long as the backdrop is there.
     * Dispose takes everything back (the editor's switch to the videos).
     */
    public class LiveBackdrop : MonoBehaviour, UiVideoFeed.ILiveSource, PreloadedLevel.ILevel
    {
        private struct Lighting
        {
            public UnityEngine.Rendering.AmbientMode AmbientMode;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public float AmbientIntensity;
            public UnityEngine.Rendering.SphericalHarmonicsL2 AmbientProbe;
            public bool Fog;
            public Color FogColor;
            public FogMode FogMode;
            public float FogDensity;
            public float FogStart;
            public float FogEnd;
            public Material Skybox;
            public Light Sun;
            public float ReflectionIntensity;
            public UnityEngine.Rendering.DefaultReflectionMode ReflectionMode;
            public Texture CustomReflection;
            public Color ShadowColor;

            public static Lighting Take()
            {
                return new Lighting
                {
                    AmbientMode = RenderSettings.ambientMode,
                    AmbientSky = RenderSettings.ambientSkyColor,
                    AmbientEquator = RenderSettings.ambientEquatorColor,
                    AmbientGround = RenderSettings.ambientGroundColor,
                    AmbientIntensity = RenderSettings.ambientIntensity,
                    AmbientProbe = RenderSettings.ambientProbe,
                    Fog = RenderSettings.fog,
                    FogColor = RenderSettings.fogColor,
                    FogMode = RenderSettings.fogMode,
                    FogDensity = RenderSettings.fogDensity,
                    FogStart = RenderSettings.fogStartDistance,
                    FogEnd = RenderSettings.fogEndDistance,
                    Skybox = RenderSettings.skybox,
                    Sun = RenderSettings.sun,
                    ReflectionIntensity = RenderSettings.reflectionIntensity,
                    ReflectionMode = RenderSettings.defaultReflectionMode,
                    CustomReflection = RenderSettings.customReflectionTexture,
                    ShadowColor = RenderSettings.subtractiveShadowColor,
                };
            }

            public void Apply()
            {
                RenderSettings.ambientMode = AmbientMode;
                RenderSettings.ambientSkyColor = AmbientSky;
                RenderSettings.ambientEquatorColor = AmbientEquator;
                RenderSettings.ambientGroundColor = AmbientGround;
                RenderSettings.ambientIntensity = AmbientIntensity;
                RenderSettings.ambientProbe = AmbientProbe;
                RenderSettings.fog = Fog;
                RenderSettings.fogColor = FogColor;
                RenderSettings.fogMode = FogMode;
                RenderSettings.fogDensity = FogDensity;
                RenderSettings.fogStartDistance = FogStart;
                RenderSettings.fogEndDistance = FogEnd;
                RenderSettings.skybox = Skybox;
                RenderSettings.sun = Sun;
                RenderSettings.reflectionIntensity = ReflectionIntensity;
                RenderSettings.defaultReflectionMode = ReflectionMode;
                RenderSettings.customReflectionTexture = CustomReflection;
                RenderSettings.subtractiveShadowColor = ShadowColor;
            }
        }

        private enum Phase
        {
            Idle,
            WaitingForTexts,
            Loading,
            WarmingUp,
            OnAir,
            Entering,
            Gone,
        }

        /// <summary>Loading in the background takes this much of a frame (Low: about 2 ms).</summary>
        private const ThreadPriority LoadingPriority = ThreadPriority.Low;

        /// <summary>Extras built per frame while warming up (#3652).</summary>
        public const int ExtrasPerFrame = 3;

        private readonly SceneDormancy m_Dormancy = new();
        private readonly List<MenuFeedAnchor> m_Shots = new();
        private readonly List<(Camera camera, int mask)> m_MenuCameras = new();

        private string m_SceneName = string.Empty;
        private string[] m_CaptionKeys = Array.Empty<string>();
        private Vector2Int m_Size = new(640, 360);
        private Vector2Int m_MaxSize = new(1280, 720);
        private float m_FramesPerSecond = 15f;
        private MenuExtras m_Extras;

        private Phase m_Phase = Phase.Idle;
        private AsyncOperation m_Loading;
        private Scene m_Scene;
        private ThreadPriority m_Priority;
        private Lighting m_MenuLighting;
        private bool m_LightingTaken;

        private Camera m_Camera;
        private RenderTexture m_Target;
        private RenderTexture m_Looked;
        private bool m_Rendering;
        private int m_RenderingShot = -1;
        private int m_ShownShot = -1;
        private int m_WarmUp;
        private float m_NextFrame;

        private int m_Clip = -1;
        private float m_OnAirSince;
        private float m_OnAirSeconds = 8f;

        private Action<Scene> m_SetUp;

        /// <summary>The menu allows the hitch of letting the loaded scene in now.</summary>
        public bool MayActivate { get; set; }

        /// <summary>The scene has loaded and sleeps behind the menu.</summary>
        public bool IsLoaded => m_Phase is Phase.WarmingUp or Phase.OnAir;

        /// <summary>Every anchor has been filmed once: the live pictures are on.</summary>
        public bool IsLive => m_Phase == Phase.OnAir;

        /// <summary>The loaded game scene (invalid before).</summary>
        public Scene Scene => m_Scene;

        /// <summary>The feed camera's picture.</summary>
        public RenderTexture Target => m_Target;

        /// <summary>
        /// The look every picture of the feed camera gets before it is shown (#3663), e.g. that of a
        /// surveillance camera like the videos have it: one blit of each picture, at the camera's
        /// size and frame rate - not every frame on the whole screen. Null: the clean picture.
        /// </summary>
        public Material Look { get; set; }

        /// <summary>What the feed shows: the picture through the Look, or the clean one without.</summary>
        public RenderTexture Shown => Look != null && m_Looked != null ? m_Looked : m_Target;

        /// <summary>How many of the feed's clips have an anchor in the scene.</summary>
        public int AnchorCount
        {
            get
            {
                int count = 0;
                foreach (MenuFeedAnchor shot in m_Shots)
                {
                    count += shot != null ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>How many components of the scene sleep.</summary>
        public int Sleeping => m_Dormancy.Count;

        /// <summary>The extras walking about the scene (#3652), null before it has loaded and once it is entered.</summary>
        public MenuExtras Extras => m_Extras;

        /// <summary>The size the feed camera renders in now.</summary>
        public Vector2Int Size => m_Size;

        public string SceneName => m_SceneName;

        /// <summary>
        /// Starts the backdrop: <paramref name="sceneName"/> is loaded as soon as the texts can
        /// load; <paramref name="captionKeys"/> are the captions of the feed's clips in order.
        /// </summary>
        public void Begin(string sceneName, IReadOnlyList<string> captionKeys, Vector2Int size, float framesPerSecond)
        {
            if (m_Phase != Phase.Idle)
            {
                return;
            }

            m_SceneName = sceneName ?? string.Empty;
            m_CaptionKeys = new string[captionKeys?.Count ?? 0];
            for (int i = 0; i < m_CaptionKeys.Length; i++)
            {
                m_CaptionKeys[i] = captionKeys[i] ?? string.Empty;
            }

            m_MaxSize = new Vector2Int(Mathf.Max(64, size.x), Mathf.Max(36, size.y));
            m_Size = m_MaxSize;
            m_FramesPerSecond = Mathf.Max(1f, framesPerSecond);
            if (string.IsNullOrEmpty(m_SceneName) || !Application.CanStreamedLevelBeLoaded(m_SceneName))
            {
                Debug.LogError($"{nameof(LiveBackdrop)}: scene '{m_SceneName}' can't be loaded - the menu keeps its stills.", this);
                m_Phase = Phase.Gone;
                return;
            }

            // No game scene loaded twice: one that is there already (a level started from the
            // editor with the menu added) is not this backdrop's.
            m_Phase = Phase.WaitingForTexts;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>
        /// Takes the backdrop away (the editor switching to the videos): the scene is unloaded,
        /// the menu's lighting and cameras are as before.
        /// </summary>
        public void Dispose()
        {
            if (m_Phase == Phase.Entering)
            {
                return;
            }

            PreloadedLevel.Withdraw(this);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            LeaveExtras();
            DestroyCamera();
            RestoreMenu();
            if (m_Loading != null && !m_Loading.isDone)
            {
                // A scene can only be unloaded once it is in: let it in, then it goes.
                m_Loading.allowSceneActivation = true;
                m_Loading.completed += _ => UnloadScene();
            }
            else
            {
                UnloadScene();
            }

            RestorePriority();
            m_Phase = Phase.Gone;
            Destroy(this);
        }

        /// <summary>
        /// The feed is <paramref name="pixels"/> big on the screen (#3652): the camera renders
        /// in that size from its next picture on - 16:9, enough to cover the feed, at most the
        /// size Begin was given.
        /// </summary>
        public void Fit(Vector2 pixels)
        {
            Vector2Int size = PictureSize(pixels, m_MaxSize);
            if (size == m_Size)
            {
                return;
            }

            m_Size = size;
            if (m_Target != null)
            {
                MakeTarget();
            }
        }

        /// <summary>
        /// The picture for a feed of <paramref name="pixels"/> on the screen: 16:9, wide and high
        /// enough to cover it without stretching, in steps of 16 pixels, at most
        /// <paramref name="max"/>.
        /// </summary>
        public static Vector2Int PictureSize(Vector2 pixels, Vector2Int max)
        {
            float wide = Mathf.Max(pixels.x, pixels.y * 16f / 9f);
            int width = Mathf.Clamp(Mathf.CeilToInt(wide / 16f) * 16, 64, Mathf.Max(64, max.x));
            int height = Mathf.Min(Mathf.RoundToInt(width * 9f / 16f), Mathf.Max(36, max.y));
            return new Vector2Int(width, height);
        }

        #region UiVideoFeed.ILiveSource

        public void Select(int clip, float seconds)
        {
            m_Clip = clip;
            m_OnAirSince = Time.unscaledTime;
            m_OnAirSeconds = Mathf.Max(0.1f, seconds);

            // The new shot at once - shown when it has been rendered there.
            m_NextFrame = 0f;
        }

        /// <summary>
        /// The live picture of <paramref name="clip"/>: once the camera has filmed anything on
        /// air, a cut goes from live to live (#3650) - the picture of the shot before stands
        /// for the frame until the new anchor is rendered, under the cut's noise. The still
        /// only before the first live picture, and for a clip without an anchor.
        /// </summary>
        public Texture Picture(int clip)
        {
            return m_Phase == Phase.OnAir && clip == m_Clip && m_ShownShot >= 0 && Shot(clip) != null ? Shown : null;
        }

        #endregion

        #region PreloadedLevel.ILevel

        public void Enter(Action<Scene> setUp)
        {
            m_SetUp = setUp;
            m_Phase = IsLoaded ? m_Phase : Phase.Entering;
            if (IsLoaded)
            {
                EnterNow();
                return;
            }

            // Still loading: as fast as it goes now, and in as soon as it is ready.
            Application.backgroundLoadingPriority = ThreadPriority.High;
            if (m_Loading != null)
            {
                m_Loading.allowSceneActivation = true;
            }
        }

        #endregion

        #region Unity Event Functions

        private void Update()
        {
            switch (m_Phase)
            {
                case Phase.WaitingForTexts:
                    if (LocalizationSettings.InitializationOperation.IsDone)
                    {
                        StartLoading();
                    }

                    break;

                case Phase.Loading:
                    if (m_Loading != null)
                    {
                        m_Loading.allowSceneActivation = MayActivate;
                    }

                    break;

                case Phase.Entering:
                    if (m_Loading == null)
                    {
                        // The menu wants the level before the backdrop even began: load it now.
                        StartLoading();
                    }

                    if (m_Loading != null)
                    {
                        m_Loading.allowSceneActivation = true;
                    }

                    break;

                case Phase.WarmingUp:
                case Phase.OnAir:
                    UpdateCamera();
                    break;
            }
        }

        private void OnDestroy()
        {
            PreloadedLevel.Withdraw(this);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            LeaveExtras();
            DestroyCamera();
            if (m_Phase != Phase.Entering && m_Phase != Phase.Gone)
            {
                RestorePriority();
            }
        }

        #endregion

        #region Loading

        private void StartLoading()
        {
            m_Priority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = m_Phase == Phase.Entering ? ThreadPriority.High : LoadingPriority;
            m_Loading = SceneManager.LoadSceneAsync(m_SceneName, LoadSceneMode.Additive);
            if (m_Loading == null)
            {
                Debug.LogError($"{nameof(LiveBackdrop)}: loading '{m_SceneName}' did not start - the menu keeps its stills.", this);
                RestorePriority();
                m_Phase = Phase.Gone;
                return;
            }

            m_Loading.allowSceneActivation = m_Phase == Phase.Entering || MayActivate;
            if (m_Phase != Phase.Entering)
            {
                // From now on "Play" takes this scene instead of loading it again.
                m_Phase = Phase.Loading;
                PreloadedLevel.Offer(this);
            }
        }

        /// <summary>
        /// The scene is in: its objects have woken (Awake, OnEnable), none has started yet - it
        /// goes to sleep now.
        /// </summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.name != m_SceneName || m_Loading == null || m_Scene.IsValid())
            {
                return;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;
            m_Scene = scene;
            m_Dormancy.Sleep(scene);
            FindShots(scene);
            TakeLighting(scene);
            QuietMenuCameras();

            if (m_Phase == Phase.Entering)
            {
                EnterNow();
                return;
            }

            RestorePriority();
            m_Extras = MenuExtras.Create(scene, transform);
            MakeCamera();
            m_WarmUp = 0;
            m_Phase = Phase.WarmingUp;
        }

        private void FindShots(Scene scene)
        {
            var anchors = new List<MenuFeedAnchor>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                anchors.AddRange(root.GetComponentsInChildren<MenuFeedAnchor>(true));
            }

            m_Shots.Clear();
            foreach (string key in m_CaptionKeys)
            {
                m_Shots.Add(anchors.Find(anchor => !string.IsNullOrEmpty(key) && anchor.CaptionKey == key));
            }
        }

        private MenuFeedAnchor Shot(int clip)
        {
            return clip >= 0 && clip < m_Shots.Count ? m_Shots[clip] : null;
        }

        private void UnloadScene()
        {
            if (m_Scene.IsValid() && m_Scene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(m_Scene);
            }
        }

        private void RestorePriority()
        {
            Application.backgroundLoadingPriority = m_Priority;
        }

        #endregion

        #region The level starts

        private void EnterNow()
        {
            m_Phase = Phase.Entering;
            PreloadedLevel.Withdraw(this);
            Scene menu = gameObject.scene;
            LeaveExtras();
            DestroyCamera();
            RestorePriority();

            // The menu goes at once - its canvases, its camera, its event system - so the first
            // frame of the level is the level's.
            foreach (GameObject root in menu.GetRootGameObjects())
            {
                root.SetActive(false);
            }

            SceneManager.SetActiveScene(m_Scene);
            m_SetUp?.Invoke(m_Scene);
            m_Dormancy.Wake();
            m_Phase = Phase.Gone;
            SceneManager.UnloadSceneAsync(menu);
        }

        #endregion

        #region The feed camera

        private void MakeCamera()
        {
            MakeTarget();
            var holder = new GameObject("Live Backdrop Camera");
            holder.transform.SetParent(transform, false);
            m_Camera = holder.AddComponent<Camera>();
            m_Camera.enabled = false;
            m_Camera.targetTexture = m_Target;
            m_Camera.nearClipPlane = 0.1f;
            m_Camera.farClipPlane = 1000f;
            m_Camera.clearFlags = CameraClearFlags.Skybox;
            UniversalAdditionalCameraData data = m_Camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = true;
        }

        /// <summary>The camera's picture in the size of now; the one before goes.</summary>
        private void MakeTarget()
        {
            RenderTexture old = m_Target;
            m_Target = new RenderTexture(m_Size.x, m_Size.y, 24, RenderTextureFormat.Default)
            {
                name = "Live Backdrop",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
            };
            m_Target.Create();
            if (m_Camera != null)
            {
                m_Camera.targetTexture = m_Target;
            }

            RenderTexture oldLooked = m_Looked;
            m_Looked = new RenderTexture(m_Size.x, m_Size.y, 0, RenderTextureFormat.Default)
            {
                name = "Live Backdrop (look)",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
            };
            m_Looked.Create();

            if (old != null)
            {
                // The new size starts with the picture of the old one, never black (#3650).
                Graphics.Blit(old, m_Target);
                old.Release();
                Destroy(old);
            }

            if (oldLooked != null)
            {
                Graphics.Blit(oldLooked, m_Looked);
                oldLooked.Release();
                Destroy(oldLooked);
            }
        }

        /// <summary>The picture just rendered through the Look (#3663).</summary>
        private void ApplyLook()
        {
            if (Look != null && m_Target != null && m_Looked != null)
            {
                Graphics.Blit(m_Target, m_Looked, Look);
            }
        }

        /// <summary>The extras go at once, the door they opened shut (#3652).</summary>
        private void LeaveExtras()
        {
            if (m_Extras != null)
            {
                m_Extras.Leave();
            }

            m_Extras = null;
        }

        private void DestroyCamera()
        {
            if (m_Camera != null)
            {
                Destroy(m_Camera.gameObject);
            }

            m_Camera = null;
            m_Rendering = false;
            if (m_Target != null)
            {
                m_Target.Release();
                Destroy(m_Target);
            }

            m_Target = null;
            if (m_Looked != null)
            {
                m_Looked.Release();
                Destroy(m_Looked);
            }

            m_Looked = null;
        }

        /// <summary>One shot per frame at most: the camera switched on in one frame has rendered by the next.</summary>
        private void UpdateCamera()
        {
            if (m_Camera == null)
            {
                return;
            }

            if (m_Rendering)
            {
                m_Rendering = false;
                m_Camera.enabled = false;
                m_ShownShot = m_RenderingShot;
                ApplyLook();
            }

            if (m_Phase == Phase.WarmingUp)
            {
                // The extras first, a few a frame (#3652) - then they are in the pictures below.
                if (m_Extras != null && !m_Extras.Build(ExtrasPerFrame))
                {
                    return;
                }

                // Every anchor once, so no shader compiles while a shot is on air.
                while (m_WarmUp < m_Shots.Count && m_Shots[m_WarmUp] == null)
                {
                    m_WarmUp++;
                }

                if (m_WarmUp < m_Shots.Count)
                {
                    RenderShot(m_WarmUp, 0f);
                    m_WarmUp++;
                    return;
                }

                m_Phase = Phase.OnAir;
                m_ShownShot = -1;
            }

            float now = Time.unscaledTime;
            if (now < m_NextFrame || Shot(m_Clip) == null)
            {
                return;
            }

            m_NextFrame = Mathf.Max(m_NextFrame + 1f / m_FramesPerSecond, now);
            RenderShot(m_Clip, (now - m_OnAirSince) / m_OnAirSeconds);
        }

        private void RenderShot(int clip, float progress)
        {
            MenuFeedAnchor shot = Shot(clip);
            shot.PoseAt(progress, out Vector3 position, out Quaternion rotation);
            m_Camera.transform.SetPositionAndRotation(position, rotation);
            m_Camera.fieldOfView = shot.FieldOfView;
            m_Camera.aspect = m_Size.x / (float)m_Size.y;
            m_Camera.enabled = true;
            m_Rendering = true;
            m_RenderingShot = clip;
        }

        #endregion

        #region The menu meanwhile

        /// <summary>The game scene's ambient light, fog and sun for the menu scene, which stays the active one.</summary>
        private void TakeLighting(Scene scene)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active == scene)
            {
                return;
            }

            m_MenuLighting = Lighting.Take();
            m_LightingTaken = true;
            SceneManager.SetActiveScene(scene);
            Lighting game = Lighting.Take();
            SceneManager.SetActiveScene(active);
            game.Apply();
        }

        /// <summary>The menu's own cameras draw nothing of the scene: they only clear the screen.</summary>
        private void QuietMenuCameras()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    m_MenuCameras.Add((camera, camera.cullingMask));
                    camera.cullingMask = 0;
                }
            }
        }

        private void RestoreMenu()
        {
            foreach ((Camera camera, int mask) in m_MenuCameras)
            {
                if (camera != null)
                {
                    camera.cullingMask = mask;
                }
            }

            m_MenuCameras.Clear();
            if (m_LightingTaken)
            {
                m_MenuLighting.Apply();
                m_LightingTaken = false;
            }
        }

        #endregion
    }
}
