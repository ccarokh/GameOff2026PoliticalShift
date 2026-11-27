using System;
using Player;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Health
{
    /**
     * The player can take a few hits (#3469): every hit (TakeHit, e.g. from a voter who
     * hits back) fades in a red vignette that gets stronger with each hit; the last one
     * knocks the player out: the view tips over and goes black, and in the black the
     * player is moved back to their room (the spawn point of the GameManager, position
     * and facing) while the game clock jumps ahead (GameManager.Clock.Advance - minute,
     * hour and opening-hour events come as if the time had passed, the end of the day as
     * well). Then the view comes back: full health, no vignette, empty hands. The player
     * can't move, interact or swing during the sequence (about 1.7 s). A quiet while
     * without hits also sets the count back.
     *
     * The rules are PlayerHealthState; hits, reset time and the game minutes a knock-out
     * costs come from GameSettings (Player health), the look and length of the sequence
     * are tuned here. The GameManager adds this to the spawned player at runtime.
     *
     * - Real time (unscaled), standing still while the game is paused (the pause menu
     *   stays on top of the black); the game itself keeps running.
     * - No hits in a booth (the view belongs to the booth), while paused or knocked out.
     * - The vignette and the darkening are a uGUI overlay with a texture made in code -
     *   no post-processing, so it works in WebGL as well. Above the HUD and the tool bar,
     *   below the interaction prompt, the pause menu and the camera fade.
     */
    [DefaultExecutionOrder(40)] // Before PlayerTools (50) and PlayerBat (100): input taken this frame counts this frame.
    [RequireComponent(typeof(PlayerController))]
    public class PlayerHealth : MonoBehaviour
    {
        private const int OverlaySortingOrder = 60;
        private const int VignetteTextureSize = 256;

        [Header("Vignette")]
        [Tooltip("Colour of the vignette (its alpha is ignored, see the alphas below).")]
        [SerializeField]
        private Color m_VignetteColor = new(0.7f, 0f, 0f, 1f);

        [Tooltip("Strength of the vignette after the first hit (the weakest) and after the last hit before the knock-out (the strongest).")]
        [SerializeField]
        private Vector2 m_VignetteAlpha = new(0.7f, 0.95f);

        [Tooltip("Size of the vignette after the first and after the last hit before the knock-out: the larger, the nearer the red stays to the screen edge; 1 reaches furthest in (never below 1).")]
        [SerializeField]
        private Vector2 m_VignetteScale = new(1.3f, 1f);

        [Tooltip("A hit flashes the vignette up for this long.")]
        [SerializeField, Min(0.01f)]
        private float m_FlashSeconds = 0.35f;

        [Tooltip("Seconds the vignette takes to fade out after the count was reset.")]
        [SerializeField, Min(0.01f)]
        private float m_FadeOutSeconds = 0.8f;

        [Header("Knock-out")]
        [Tooltip("Seconds the view takes to tip over and go black (real time).")]
        [SerializeField, Min(0.01f)]
        private float m_FallSeconds = PlayerHealthState.DefaultFallSeconds;

        [Tooltip("Seconds the screen stays black after the player was moved to their room.")]
        [SerializeField, Min(0f)]
        private float m_BlackSeconds = 0.3f;

        [Tooltip("Seconds the view takes to come back from black in the room.")]
        [SerializeField, Min(0.01f)]
        private float m_WakeFadeSeconds = 0.6f;

        [Tooltip("How far the view tips to the side (degrees of roll).")]
        [SerializeField, Range(0f, 90f)]
        private float m_FallRoll = 75f;

        [Tooltip("How far the view sinks towards the floor (metres).")]
        [SerializeField, Min(0f)]
        private float m_FallDrop = 1.1f;

        private PlayerController m_Player;
        private PlayerHealthState m_State;

        private Canvas m_Overlay;
        private RawImage m_Vignette;
        private Image m_Dark;
        private Texture2D m_VignetteTexture;

        private float m_ShownSeverity;
        private float m_Flash;

        private float m_KnockOutGameMinutes = PlayerHealthState.DefaultKnockOutGameMinutes;
        private bool m_InputTaken;
        private Transform m_View;
        private Vector3 m_ViewHomePosition;
        private float m_ViewPitch;

        /// <summary>The rules behind it: hits, knock-out, the timers.</summary>
        public PlayerHealthState State => m_State;

        public int Hits => m_State.Hits;

        public bool IsKnockedOut => m_State.IsKnockedOut;

        /// <summary>Whether a hit would land right now (not knocked out, not in a booth, not paused).</summary>
        public bool CanBeHit => PlayerHealthState.CanBeHit(m_State.IsKnockedOut, m_Player.IsCameraFocused, IsPaused);

        /// <summary>Raised for every hit that lands, with the count after it.</summary>
        public event Action<int> Hit;

        /// <summary>Raised when the last hit knocks the player out.</summary>
        public event Action KnockedOut;

        /// <summary>Raised in the black of the knock-out, right after the player was moved to their room and the clock jumped.</summary>
        public event Action BlackedOut;

        /// <summary>Raised when the player stands up after the knock-out.</summary>
        public event Action StoodUp;

        /// <summary>Game minutes the clock jumps ahead at a knock-out (GameSettings).</summary>
        public float KnockOutGameMinutes => m_KnockOutGameMinutes;

        #region Unity Event Functions

        private void Awake()
        {
            m_Player = GetComponent<PlayerController>();

            GameSettings settings = GameManager.Instance != null ? GameManager.Instance.Settings : null;
            int hits = settings != null ? settings.PlayerHitsToKnockOut : PlayerHealthState.DefaultHitsToKnockOut;
            float reset = settings != null ? settings.PlayerHitResetSeconds : PlayerHealthState.DefaultResetSeconds;
            m_KnockOutGameMinutes = settings != null ? settings.PlayerKnockOutGameMinutes : PlayerHealthState.DefaultKnockOutGameMinutes;
            m_State = new PlayerHealthState(hits, reset, m_FallSeconds, m_BlackSeconds + m_WakeFadeSeconds);

            m_State.Hit += OnHit;
            m_State.KnockedOut += OnKnockedOut;
            m_State.BlackedOut += OnBlackedOut;
            m_State.StoodUp += OnStoodUp;

            BuildOverlay();
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Hit -= OnHit;
                m_State.KnockedOut -= OnKnockedOut;
                m_State.BlackedOut -= OnBlackedOut;
                m_State.StoodUp -= OnStoodUp;
            }

            if (m_Overlay != null)
            {
                Destroy(m_Overlay.gameObject);
            }

            if (m_VignetteTexture != null)
            {
                Destroy(m_VignetteTexture);
            }
        }

        private void Update()
        {
            if (IsPaused)
            {
                return;
            }

            float seconds = Time.unscaledDeltaTime;
            m_State.Tick(seconds);
            UpdateVignette(seconds);
        }

        private void LateUpdate()
        {
            // After the player and the camera: the fall owns the view while it lasts.
            if (m_State.IsKnockedOut && !m_State.IsWaking)
            {
                ApplyKnockOutView(KnockOutAmount());
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// One hit on the player. False if it doesn't land: knocked out already, in a
        /// booth or while paused.
        /// </summary>
        public bool TakeHit()
        {
            if (!CanBeHit || !m_State.TakeHit())
            {
                return false;
            }

            WasTasered = false;
            return true;
        }

        /// <summary>
        /// The guard's taser (#3539): straight to the floor, whatever the hit count was. Costs
        /// the same hour on the clock as any other knock-out - that hour IS the punishment,
        /// which is why being caught no longer ends the election. False when it doesn't land
        /// (down already, in a booth, paused).
        /// </summary>
        public bool Taser()
        {
            if (!CanBeHit || !m_State.KnockOutNow())
            {
                return false;
            }

            WasTasered = true;
            return true;
        }

        /// <summary>The knock-out the player is in (or just woke from) was the guard's taser, not a beating.</summary>
        public bool WasTasered { get; private set; }

        #endregion

        #region Private Methods

        private static bool IsPaused => Time.timeScale <= 0f || (GameManager.Instance != null && GameManager.Instance.IsPaused);

        private void OnHit(int hits)
        {
            m_Flash = 1f;
            Hit?.Invoke(hits);
        }

        private void OnKnockedOut()
        {
            // Hands empty and whatever was being used let go - lying on the floor.
            if (TryGetComponent(out Tools.PlayerTools tools))
            {
                tools.Slots.PutAway();
            }

            if (m_Player.Interactor != null)
            {
                m_Player.Interactor.CancelInteraction();
            }

            // Only taken if it was there; the pause menu remembers and restores it on its own.
            m_InputTaken = m_Player.InputEnabled;
            m_Player.InputEnabled = false;

            m_View = m_Player.Camera != null ? m_Player.Camera.transform : null;
            if (m_View != null)
            {
                m_ViewHomePosition = m_View.localPosition;
                m_ViewPitch = NormalizeAngle(m_View.localEulerAngles.x);
            }

            KnockedOut?.Invoke();
        }

        /// <summary>The screen is black: view upright, back in the room, the clock jumps ahead.</summary>
        private void OnBlackedOut()
        {
            if (m_View != null)
            {
                m_View.localPosition = m_ViewHomePosition;
                m_View = null;
            }

            // Nothing in the world keeps the view or the hands.
            if (m_Player.IsCameraFocused)
            {
                m_Player.ReleaseCamera(0f);
            }

            if (m_Player.Interactor != null)
            {
                m_Player.Interactor.CancelInteraction();
            }

            GameManager manager = GameManager.Instance;
            Transform room = manager != null ? manager.PlayerSpawnPoint : null;
            if (room != null && m_Player.Movement != null)
            {
                // Movement.Teleport switches the CharacterController off around the move, so it doesn't snap back.
                m_Player.Movement.Teleport(room.position, room.eulerAngles.y);
            }

            m_Player.Camera.SetPitch(0f);

            m_ShownSeverity = 0f;
            m_Flash = 0f;

            // Last: the jump may open or close the polling station or end the day right here.
            if (manager != null && m_KnockOutGameMinutes > 0f)
            {
                manager.Clock.Advance(m_KnockOutGameMinutes);
            }

            BlackedOut?.Invoke();
        }

        private void OnStoodUp()
        {
            if (m_InputTaken)
            {
                m_Player.InputEnabled = true;
                m_InputTaken = false;
            }

            // Standing up clean: no vignette left to fade out.
            m_ShownSeverity = 0f;
            m_Flash = 0f;
            ApplyOverlay(0f, 0f, 0f);
            StoodUp?.Invoke();
        }

        /// <summary>0 = standing, 1 = down: rises over the fall; 0 again once blacked out (the view is back upright).</summary>
        private float KnockOutAmount()
        {
            return m_State.IsWaking ? 0f : Mathf.SmoothStep(0f, 1f, m_State.KnockedOutFor / m_FallSeconds);
        }

        /// <summary>The black: rises with the fall, stays for BlackSeconds in the room, then fades out.</summary>
        private float KnockOutBlack()
        {
            if (!m_State.IsKnockedOut)
            {
                return 0f;
            }

            if (!m_State.IsWaking)
            {
                return KnockOutAmount();
            }

            float sinceBlack = m_State.KnockedOutFor - m_State.FallSeconds;
            return 1f - Mathf.SmoothStep(0f, 1f, (sinceBlack - m_BlackSeconds) / m_WakeFadeSeconds);
        }

        private void ApplyKnockOutView(float amount)
        {
            if (m_View == null)
            {
                return;
            }

            m_View.localPosition = m_ViewHomePosition + Vector3.down * (m_FallDrop * amount);
            m_View.localRotation = Quaternion.Euler(Mathf.Lerp(m_ViewPitch, 0f, amount), 0f, m_FallRoll * amount);
        }

        private void UpdateVignette(float seconds)
        {
            float target = m_State.Severity;

            // Up quickly with a hit, down slowly after the reset.
            float speed = target > m_ShownSeverity ? 1f / 0.15f : 1f / m_FadeOutSeconds;
            m_ShownSeverity = Mathf.MoveTowards(m_ShownSeverity, target, speed * seconds);
            m_Flash = Mathf.MoveTowards(m_Flash, 0f, seconds / m_FlashSeconds);

            ApplyOverlay(m_ShownSeverity, m_Flash, KnockOutBlack());
        }

        private void ApplyOverlay(float severity, float flash, float dark)
        {
            if (m_Vignette == null)
            {
                return;
            }

            float alpha = severity > 0f ? Mathf.Lerp(m_VignetteAlpha.x, m_VignetteAlpha.y, SeverityStep(severity)) * Mathf.Clamp01(severity / FirstSeverity) : 0f;
            alpha = Mathf.Clamp01(alpha + flash * 0.35f * (severity > 0f ? 1f : 0f));
            // Not below 1: a smaller image would leave the screen edges without red.
            float scale = Mathf.Max(1f, Mathf.Lerp(m_VignetteScale.x, m_VignetteScale.y, SeverityStep(severity)) - flash * 0.15f);

            Color color = m_VignetteColor;
            color.a = alpha;
            m_Vignette.color = color;
            m_Vignette.enabled = alpha > 0.001f;
            m_Vignette.rectTransform.localScale = new Vector3(scale, scale, 1f);

            m_Dark.color = new Color(0f, 0f, 0f, dark);
            m_Dark.enabled = dark > 0.001f;
        }

        /// <summary>The severity of the first hit (the weakest vignette).</summary>
        private float FirstSeverity => Mathf.Max(0.001f, PlayerHealthState.SeverityFor(1, m_State.HitsToKnockOut));

        /// <summary>Severity mapped so the first hit is 0 and the last before the knock-out is 1.</summary>
        private float SeverityStep(float severity)
        {
            float first = FirstSeverity;
            return first >= 1f ? 1f : Mathf.Clamp01((severity - first) / (1f - first));
        }

        private void BuildOverlay()
        {
            var overlayObject = new GameObject("Player Health Overlay", typeof(Canvas));
            m_Overlay = overlayObject.GetComponent<Canvas>();
            m_Overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Overlay.sortingOrder = OverlaySortingOrder;
            UiScaling.UiScale.Apply(m_Overlay);

            m_VignetteTexture = CreateVignetteTexture();
            m_Vignette = CreateFullScreen<RawImage>("Vignette", overlayObject.transform);
            m_Vignette.texture = m_VignetteTexture;

            m_Dark = CreateFullScreen<Image>("Dark", overlayObject.transform);

            ApplyOverlay(0f, 0f, 0f);
        }

        private static T CreateFullScreen<T>(string name, Transform parent) where T : Graphic
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
            RectTransform rect = graphic.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            graphic.raycastTarget = false;
            return graphic;
        }

        /// <summary>White with alpha rising from a clear middle to the edges (an ellipse that fits the screen).</summary>
        private static Texture2D CreateVignetteTexture()
        {
            var texture = new Texture2D(VignetteTextureSize, VignetteTextureSize, TextureFormat.RGBA32, false)
            {
                name = "Player Health Vignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            var pixels = new Color32[VignetteTextureSize * VignetteTextureSize];
            float half = (VignetteTextureSize - 1) * 0.5f;
            for (int y = 0; y < VignetteTextureSize; y++)
            {
                for (int x = 0; x < VignetteTextureSize; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    // 1 at the middle of each edge, about 1.4 in the corners.
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.25f, distance));
                    pixels[y * VignetteTextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            return angle > 180f ? angle - 360f : angle;
        }

        #endregion
    }
}
