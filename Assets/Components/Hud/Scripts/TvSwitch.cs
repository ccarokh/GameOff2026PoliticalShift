using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hud
{
    /// <summary>The picture of an old TV at one moment of switching: its width and height (0..1) and the white over it.</summary>
    public readonly struct TvPicture
    {
        public readonly float Width;
        public readonly float Height;
        public readonly float White;

        public TvPicture(float width, float height, float white)
        {
            Width = width;
            Height = height;
            White = white;
        }

        /// <summary>The picture is not there at all: the screen is black.</summary>
        public bool IsGone => Width <= 0f;

        /// <summary>
        /// The scale of a full-screen picture squashed into this shape. The height never goes
        /// below 0.4 % - a picture that has collapsed is still the bright line of the tube.
        /// </summary>
        public Vector3 Scale => new(Mathf.Max(0.0001f, Width), Mathf.Lerp(0.004f, 1f, Height), 1f);
    }

    /**
     * How an old TV switches off and on (#3688) - the shapes of the main menu (#3634), in one
     * place, so every switch in the game looks the same. Pure, measured in TvSwitchTests.
     *
     * - Off: the picture stands a moment, goes white while it collapses into a line, and the
     *   line shrinks into nothing (the menu's way into a level).
     * - On: a white line grows across the screen, opens into the picture, the white fades
     *   (the menu coming back from a level, the shift screens, the way back into the game).
     * - TitleOn: the same, slower and after a short dark moment - the very first switch-on
     *   of the title screen.
     */
    public static class TvSwitchMotion
    {
        /// <summary>From the full picture to black.</summary>
        public const float OffSeconds = 0.5f;

        /// <summary>From black to the full picture.</summary>
        public const float OnSeconds = 0.6f;

        /// <summary>The title screen's switch-on, from black to the full picture.</summary>
        public const float TitleOnSeconds = 0.95f;

        public static TvPicture Off(float t)
        {
            float collapse = Phase(t, 0.1f, 0.32f);
            float shrink = Phase(t, 0.32f, 0.44f);
            float white = t < 0.1f ? 0f : Mathf.Min(1f, Phase(t, 0.1f, 0.26f) * 1.2f);
            return new TvPicture(1f - shrink * shrink, 1f - collapse * collapse, white);
        }

        public static TvPicture On(float t)
        {
            float line = EaseOut(Phase(t, 0.05f, 0.2f));
            float open = EaseOut(Phase(t, 0.2f, 0.45f));
            float white = t < 0.05f ? 0f : 1f - Phase(t, 0.25f, 0.6f);
            return new TvPicture(line, open, white);
        }

        public static TvPicture TitleOn(float t)
        {
            float line = EaseOut(Phase(t, 0.25f, 0.42f));
            float open = EaseOut(Phase(t, 0.42f, 0.72f));
            float white = t < 0.25f ? 0f : 1f - Phase(t, 0.5f, 0.95f);
            return new TvPicture(line, open, white);
        }

        /// <summary>0 before <paramref name="from"/>, 1 after <paramref name="to"/>, linear between.</summary>
        public static float Phase(float t, float from, float to)
        {
            return to <= from ? (t >= to ? 1f : 0f) : Mathf.Clamp01((t - from) / (to - from));
        }

        public static float EaseOut(float p)
        {
            p = Mathf.Clamp01(p);
            return 1f - (1f - p) * (1f - p) * (1f - p);
        }
    }

    /**
     * The TV switching off and on over the whole screen (#3688): one overlay above every
     * canvas, kept across scene loads, that lets the picture behind it through a hole of the
     * picture's shape (TvSwitchMotion) and is black around it.
     *
     * - SwitchOff(picture): the screen goes black. With a <paramref name="picture"/> (a
     *   full-screen rect of the caller's own canvas, pivot in the middle) that rect is
     *   squashed itself, as the main menu squashes its picture. Without one, the frame on
     *   screen is photographed at its end and the photo is squashed - the game's 3D view and
     *   HUD can't be squashed live. If no photo comes (a frame that is never drawn), the hole
     *   closes over the live picture instead.
     * - The screen then stays black - over a scene load as well - until SwitchOn or Clear.
     *   Nobody asking for 1.5 s after the black came or a scene loaded: it switches on by
     *   itself, so a forgotten switch can't leave the game black.
     * - SwitchOn(picture): from black the hole opens - squashing the caller's picture with it
     *   if there is one, else over the live screen. Between off and on the screen is black for
     *   at least BlackSeconds: a switch-on asked for sooner waits in the black (a scene load in
     *   between counts as black time).
     *
     * Runs on unscaled time, so it switches while the game time stands still. While it is not
     * idle it swallows clicks. A new switch replaces one that is running; its callback is
     * dropped.
     */
    public sealed class TvSwitch : MonoBehaviour
    {
        /// <summary>Above every other canvas of the game (end screen 1100, pause, settings).</summary>
        public const int SortingOrder = 30000;

        /// <summary>Black that nobody switches on again goes on by itself after this long (s).</summary>
        public const float AutoOnSeconds = 1.5f;

        /// <summary>The least time the screen stays black between off and on (s, #3688).</summary>
        public const float BlackSeconds = 0.5f;

        /// <summary>A photo that does not come in this long is given up for the live picture (s).</summary>
        private const float CaptureTimeout = 0.3f;

        /// <summary>
        /// The longest step a switch takes in one frame (s): the first frames of a freshly loaded
        /// level are long, and would otherwise skip the switch-on in one or two frames.
        /// </summary>
        public const float MaxStep = 0.05f;

        private enum Mode
        {
            Idle,
            Capturing,
            Off,
            Black,

            /// <summary>Black, the switch-on asked for, waiting for BlackSeconds to pass.</summary>
            Waiting,
            On,
        }

        private static TvSwitch s_Instance;

        private Canvas m_Canvas;
        private RectTransform m_Root;
        private RectTransform m_Hole;
        private RectTransform m_Top;
        private RectTransform m_Bottom;
        private RectTransform m_Left;
        private RectTransform m_Right;
        private RawImage m_Shot;
        private Image m_White;
        private Texture2D m_ShotTexture;
        private RectTransform m_Picture;
        private Mode m_Mode;
        private float m_T;
        private float m_BlackSince;

        /// <summary>When the screen went black (unscaled time) - not moved by a scene load, unlike m_BlackSince.</summary>
        private float m_BlackStart;
        private Action m_Done;
        private Coroutine m_Capture;

        /// <summary>The overlay, made on first use.</summary>
        public static TvSwitch Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    s_Instance = Create();
                }

                return s_Instance;
            }
        }

        /// <summary>Whether the overlay has been made (without making it).</summary>
        public static bool Exists => s_Instance != null;

        /// <summary>A switch runs or the screen is black.</summary>
        public static bool IsBusy => s_Instance != null && s_Instance.m_Mode != Mode.Idle;

        /// <summary>The screen is black - waiting to be switched on, or for its black time to pass.</summary>
        public static bool IsBlack => s_Instance != null && s_Instance.m_Mode is Mode.Black or Mode.Waiting;

        /// <summary>How long the screen has been black now (s); 0 while it is not.</summary>
        public float BlackFor => m_Mode is Mode.Black or Mode.Waiting ? Mathf.Max(0f, Time.unscaledTime - m_BlackStart) : 0f;

        /// <summary>The picture is going off (photo taken or being taken).</summary>
        public static bool IsSwitchingOff => s_Instance != null && s_Instance.m_Mode is Mode.Capturing or Mode.Off;

        #region Unity Event Functions

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Instance = null;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Update()
        {
            Step(Mathf.Min(Time.unscaledDeltaTime, MaxStep), Time.unscaledTime);
        }

        private void OnDestroy()
        {
            DropShot();
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Switches the screen off: <paramref name="picture"/> squashed, or a photo of the screen
        /// without one. <paramref name="done"/> comes once the screen is black.
        /// </summary>
        public void SwitchOff(RectTransform picture, Action done)
        {
            Begin(picture, done);
            if (picture != null)
            {
                m_Mode = Mode.Off;
                Apply(TvSwitchMotion.Off(0f));
                return;
            }

            // The photo is taken at the end of this frame - without the overlay on it.
            m_Mode = Mode.Capturing;
            m_Canvas.enabled = false;
            if (Application.isPlaying)
            {
                m_Capture = StartCoroutine(Capture());
            }
        }

        /// <summary>
        /// Switches the screen on from black: <paramref name="picture"/> opened out of the line,
        /// or the live screen behind a growing hole. <paramref name="done"/> comes once the
        /// picture is whole.
        /// </summary>
        public void SwitchOn(RectTransform picture, Action done)
        {
            SwitchOn(picture, done, Time.unscaledTime);
        }

        /// <summary>As above, at the unscaled time <paramref name="now"/> (for tests).</summary>
        public void SwitchOn(RectTransform picture, Action done, float now)
        {
            bool black = m_Mode is Mode.Black or Mode.Waiting;
            Begin(picture, done);
            DropShot();
            if (black && now - m_BlackStart < BlackSeconds)
            {
                // Just gone off: it stays black a moment before it comes on again (#3688).
                m_Mode = Mode.Waiting;
                Apply(new TvPicture(0f, 0f, 0f));
                return;
            }

            m_Mode = Mode.On;
            Apply(TvSwitchMotion.On(0f));
        }

        /// <summary>The screen black at once, e.g. when the caller's own picture has just gone off.</summary>
        public void HoldBlack()
        {
            Begin(null, null);
            DropShot();
            GoBlack(Time.unscaledTime);
        }

        /// <summary>Gone at once, nothing black left - for a screen that switches itself on (the main menu).</summary>
        public void Clear()
        {
            if (m_Picture != null)
            {
                m_Picture.localScale = Vector3.one;
            }

            StopCapture();
            DropShot();
            m_Picture = null;
            m_Done = null;
            m_Mode = Mode.Idle;
            m_Canvas.enabled = false;
        }

        /// <summary>Moves the switch on by <paramref name="dt"/> seconds; <paramref name="now"/> is the unscaled time (for tests).</summary>
        public void Step(float dt, float now)
        {
            switch (m_Mode)
            {
                case Mode.Capturing:
                    m_T += dt;
                    if (m_T >= CaptureTimeout)
                    {
                        // No frame was drawn to photograph: the hole closes over the live picture.
                        StopCapture();
                        StartOff();
                    }

                    break;

                case Mode.Off:
                    m_T += dt;
                    Apply(TvSwitchMotion.Off(m_T));
                    if (m_T >= TvSwitchMotion.OffSeconds)
                    {
                        Action done = m_Done;
                        m_Done = null;
                        GoBlack(now);
                        done?.Invoke();
                    }

                    break;

                case Mode.Black:
                    if (now - m_BlackSince >= AutoOnSeconds)
                    {
                        SwitchOn(null, null, now);
                    }

                    break;

                case Mode.Waiting:
                    if (now - m_BlackStart >= BlackSeconds)
                    {
                        m_Mode = Mode.On;
                        m_T = 0f;
                        Apply(TvSwitchMotion.On(0f));
                    }

                    break;

                case Mode.On:
                    m_T += dt;
                    Apply(TvSwitchMotion.On(m_T));
                    if (m_T >= TvSwitchMotion.OnSeconds)
                    {
                        Action done = m_Done;
                        if (m_Picture != null)
                        {
                            m_Picture.localScale = Vector3.one;
                        }

                        m_Picture = null;
                        m_Done = null;
                        m_Mode = Mode.Idle;
                        m_Canvas.enabled = false;
                        done?.Invoke();
                    }

                    break;
            }
        }

        #endregion

        #region Private Methods

        private static TvSwitch Create()
        {
            var go = new GameObject("TV Switch");
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(go);
            }

            var tv = go.AddComponent<TvSwitch>();
            tv.Build();
            return tv;
        }

        private void Build()
        {
            m_Canvas = HudUi.Canvas("TV Switch Canvas", SortingOrder, transform, true);
            m_Root = (RectTransform)m_Canvas.transform;

            // Swallows every click while a switch runs - through the hole as well.
            Image blocker = HudUi.Image("Blocker", m_Root, Color.clear);
            blocker.raycastTarget = true;
            HudUi.Fill(blocker.rectTransform);

            m_Hole = HudUi.Rect("Hole", m_Root);
            m_Hole.pivot = new Vector2(0.5f, 0.5f);

            m_Shot = new GameObject("Photo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            m_Shot.transform.SetParent(m_Hole, false);
            m_Shot.raycastTarget = false;
            HudUi.Fill(m_Shot.rectTransform);
            m_Shot.enabled = false;

            m_White = HudUi.Image("White", m_Hole, new Color(1f, 1f, 1f, 0f));
            HudUi.Fill(m_White.rectTransform);

            m_Top = Bar("Top");
            m_Bottom = Bar("Bottom");
            m_Left = Bar("Left");
            m_Right = Bar("Right");
            m_Canvas.enabled = false;
        }

        private RectTransform Bar(string name)
        {
            Image bar = HudUi.Image(name, m_Root, Color.black);
            bar.raycastTarget = true;
            return bar.rectTransform;
        }

        private void Begin(RectTransform picture, Action done)
        {
            StopCapture();
            if (m_Picture != null && m_Picture != picture)
            {
                m_Picture.localScale = Vector3.one;
            }

            m_Picture = picture;
            m_Done = done;
            m_T = 0f;
            m_Canvas.enabled = true;

            // A switch takes the keyboard's selection away: no Enter may press a button behind it.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void StartOff()
        {
            m_Mode = Mode.Off;
            m_T = 0f;
            m_Canvas.enabled = true;
            m_Shot.texture = m_ShotTexture;
            m_Shot.enabled = m_ShotTexture != null;
            Apply(TvSwitchMotion.Off(0f));
        }

        private void GoBlack(float now)
        {
            m_Mode = Mode.Black;
            m_BlackSince = now;
            m_BlackStart = now;
            m_Canvas.enabled = true;
            m_Shot.enabled = false;
            Apply(new TvPicture(0f, 0f, 0f));
        }

        private IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            m_Capture = null;
            if (m_Mode != Mode.Capturing)
            {
                yield break;
            }

            DropShot();
            m_ShotTexture = ScreenCapture.CaptureScreenshotAsTexture();
            if (m_ShotTexture != null)
            {
                m_ShotTexture.name = "TV Switch Photo";
                m_ShotTexture.hideFlags = HideFlags.DontSave;
            }

            StartOff();
        }

        private void StopCapture()
        {
            if (m_Capture != null)
            {
                StopCoroutine(m_Capture);
                m_Capture = null;
            }
        }

        private void DropShot()
        {
            if (m_ShotTexture != null)
            {
                Destroy(m_ShotTexture);
                m_ShotTexture = null;
            }

            if (m_Shot != null)
            {
                m_Shot.texture = null;
                m_Shot.enabled = false;
            }
        }

        /// <summary>
        /// The hole in the shape of <paramref name="picture"/>, black around it, the white in it.
        /// Everything is placed by anchors (shares of the screen), so it is right from the very
        /// first frame, before the canvas has its size.
        /// </summary>
        private void Apply(TvPicture picture)
        {
            Vector3 scale = picture.Scale;
            float width = picture.IsGone ? 0f : scale.x;
            float height = picture.IsGone ? 0f : scale.y;
            float left = 0.5f - width * 0.5f, right = 0.5f + width * 0.5f;
            float bottom = 0.5f - height * 0.5f, top = 0.5f + height * 0.5f;

            Span(m_Hole, left, bottom, right, top);
            Span(m_Top, 0f, top, 1f, 1f);
            Span(m_Bottom, 0f, 0f, 1f, bottom);
            Span(m_Left, 0f, bottom, left, top);
            Span(m_Right, right, bottom, 1f, top);

            m_White.color = new Color(1f, 1f, 1f, picture.White);
            m_White.enabled = picture.White > 0.001f;
            if (m_Picture != null)
            {
                m_Picture.localScale = scale;
            }
        }

        /// <summary>
        /// Stretches <paramref name="rect"/> between the anchors. A bar that has any size grows
        /// by half a unit all round, so no seam of the picture shows between it and the hole.
        /// </summary>
        private void Span(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            float grow = rect != m_Hole && xMax > xMin && yMax > yMin ? 0.5f : 0f;
            rect.offsetMin = new Vector2(-grow, -grow);
            rect.offsetMax = new Vector2(grow, grow);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // The black waits for the new scene to say how it comes in.
            if (m_Mode == Mode.Black)
            {
                m_BlackSince = Time.unscaledTime;
            }
        }

        #endregion
    }
}
