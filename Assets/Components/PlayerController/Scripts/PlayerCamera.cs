using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Player
{
    /**
     * The player's view: looking around and fading the screen to black.
     *
     * Sits on the camera pivot (a child of the player at eye height). Left/right
     * turns the whole player body, so movement follows the view; up/down only tilts
     * the pivot, so the CharacterController capsule always stays upright.
     *
     * The view can be handed to something in the world: FocusOn moves the camera
     * smoothly to a given pose (e.g. above the table of a mini game), ReturnToPlayer
     * brings it back to the eyes. Looking around is ignored while focused.
     *
     * The fade is a black screen-space overlay that is created on first use, so the
     * prefab needs no UI hierarchy. It runs on unscaled time and keeps working while
     * the game is paused (Time.timeScale = 0).
     */
    public class PlayerCamera : MonoBehaviour
    {
        [Header("Look")]
        [SerializeField]
        private Transform m_Body;

        [SerializeField, Min(0f)]
        private float m_MouseSensitivity = 0.1f;

        /// <summary>Degrees per second at full stick deflection.</summary>
        [SerializeField, Min(0f)]
        private float m_GamepadSensitivity = 180f;

        [SerializeField]
        private bool m_InvertY = false;

        [SerializeField, Range(0f, 90f)]
        private float m_MaxPitch = 85f;

        [Header("Fade")]
        [SerializeField]
        private Color m_FadeColor = Color.black;

        /// <summary>
        /// Sorting order of the fade overlay - above every other screen-space canvas,
        /// so menus and HUD are faded out too.
        /// </summary>
        [SerializeField]
        private int m_FadeSortingOrder = 1000;

        /// <summary>
        /// Longest time step a fade advances per frame. The first frames after loading
        /// a scene take very long (unscaled time is not capped), which would otherwise
        /// skip the fade-in on start entirely.
        /// </summary>
        private const float MaxFadeStep = 1f / 30f;

        private float m_Pitch;
        private float m_EyeDrop;

        private Camera m_ViewCamera;
        private Vector3 m_HomeLocalPosition;
        private float m_HomeFieldOfView;
        private Coroutine m_FocusRoutine;
        private Transform m_FocusTarget;
        private float m_FocusFieldOfView;
        private bool m_FocusArrived;

        private CanvasGroup m_FadeGroup;
        private Coroutine m_FadeRoutine;

        /// <summary>The eye height above the player's origin (the feet) standing, as placed in the prefab.</summary>
        public float HomeEyeHeight => m_HomeLocalPosition.y;

        /// <summary>
        /// How far (m) the eye sits below its home height, e.g. crouched (#3570, PlayerCrouch).
        /// Applied at once unless the view belongs to something else (FocusOn) - then on the way back.
        /// </summary>
        public float EyeDrop
        {
            get => m_EyeDrop;
            set
            {
                m_EyeDrop = Mathf.Max(0f, value);
                if (!IsFocused && m_FocusRoutine == null)
                {
                    transform.localPosition = HomeLocalPosition;
                }
            }
        }

        /// <summary>Where the camera sits on the player right now: home, lowered by EyeDrop.</summary>
        private Vector3 HomeLocalPosition => m_HomeLocalPosition + Vector3.down * m_EyeDrop;

        /// <summary>The camera the player sees through.</summary>
        public Camera ViewCamera => m_ViewCamera;

        /// <summary>True from FocusOn until ReturnToPlayer has finished - the view belongs to something else.</summary>
        public bool IsFocused { get; private set; }

        /// <summary>0 = fully visible, 1 = fully black.</summary>
        public float FadeAlpha => m_FadeGroup != null ? m_FadeGroup.alpha : 0f;

        public bool IsFading => m_FadeRoutine != null;

        #region Unity Event Functions

        private void Awake()
        {
            if (m_Body == null)
            {
                m_Body = transform.parent != null ? transform.parent : transform;
            }

            m_Pitch = NormalizeAngle(transform.localEulerAngles.x);

            m_ViewCamera = GetComponent<Camera>();
            m_HomeLocalPosition = transform.localPosition;
            m_HomeFieldOfView = m_ViewCamera != null ? m_ViewCamera.fieldOfView : 60f;

            EnsureFadeOverlay();
        }

        private void LateUpdate()
        {
            // Arrived: stay on the target (it may move) until ReturnToPlayer.
            if (IsFocused && m_FocusArrived && m_FocusTarget != null)
            {
                ApplyPose(m_FocusTarget.position, m_FocusTarget.rotation, m_FocusFieldOfView);
            }
        }

        private void OnDestroy()
        {
            if (m_FadeGroup != null)
            {
                Destroy(m_FadeGroup.gameObject);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Applies one frame of look input.
        /// </summary>
        /// <param name="mouseDelta">Raw mouse delta of this frame (already "per frame").</param>
        /// <param name="stick">Stick value -1..1 (a rate, scaled with deltaTime here).</param>
        public void Look(Vector2 mouseDelta, Vector2 stick)
        {
            if (IsFocused)
            {
                return;
            }

            Vector2 look = mouseDelta * m_MouseSensitivity + stick * (m_GamepadSensitivity * Time.deltaTime);

            m_Body.Rotate(0f, look.x, 0f, Space.Self);

            float pitchDelta = m_InvertY ? look.y : -look.y;
            m_Pitch = Mathf.Clamp(m_Pitch + pitchDelta, -m_MaxPitch, m_MaxPitch);
            transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        /// <summary>
        /// Moves the eye's home height (m above the player's origin), e.g. to the eyes of the
        /// figure the player chose (#3698). Applied at once unless the view belongs to something
        /// else (FocusOn) - then on the way back, like EyeDrop.
        /// </summary>
        public void SetHomeEyeHeight(float eyeHeight)
        {
            m_HomeLocalPosition.y = eyeHeight;
            if (!IsFocused && m_FocusRoutine == null)
            {
                transform.localPosition = HomeLocalPosition;
            }
        }

        /// <summary>Sets the view tilt directly, e.g. to look straight ahead after a teleport.</summary>
        public void SetPitch(float pitch)
        {
            m_Pitch = Mathf.Clamp(pitch, -m_MaxPitch, m_MaxPitch);
            transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        /// <summary>
        /// Moves the camera smoothly to the target's pose and field of view and keeps it
        /// there (following the target if it moves) until ReturnToPlayer. Yield the
        /// result to wait until it has arrived.
        /// </summary>
        public Coroutine FocusOn(Transform target, float fieldOfView, float duration)
        {
            IsFocused = true;
            m_FocusTarget = target;
            m_FocusFieldOfView = fieldOfView;
            m_FocusArrived = false;
            StopFocus();
            m_FocusRoutine = StartCoroutine(FocusRoutine(target, fieldOfView, duration));
            return m_FocusRoutine;
        }

        /// <summary>Moves the camera back to the eyes, with the view it had before. Yield the result to wait.</summary>
        public Coroutine ReturnToPlayer(float duration)
        {
            m_FocusTarget = null;
            m_FocusArrived = false;
            StopFocus();
            m_FocusRoutine = StartCoroutine(ReturnRoutine(duration));
            return m_FocusRoutine;
        }

        /// <summary>Fades the screen to black. Yield the result to wait for it.</summary>
        public Coroutine FadeOut(float duration) => FadeTo(1f, duration);

        /// <summary>Fades back from black. Yield the result to wait for it.</summary>
        public Coroutine FadeIn(float duration) => FadeTo(0f, duration);

        /// <summary>
        /// Fades from the current alpha to the target. A fade that is still running is
        /// replaced, so calling FadeIn in the middle of a FadeOut turns it around
        /// smoothly instead of jumping.
        /// </summary>
        public Coroutine FadeTo(float alpha, float duration)
        {
            EnsureFadeOverlay();
            StopFade();
            m_FadeRoutine = StartCoroutine(FadeRoutine(Mathf.Clamp01(alpha), duration));
            return m_FadeRoutine;
        }

        /// <summary>Sets the fade instantly, e.g. to start a scene on black.</summary>
        public void SetFade(float alpha)
        {
            EnsureFadeOverlay();
            StopFade();
            ApplyFade(Mathf.Clamp01(alpha));
        }

        #endregion

        #region Private Methods

        private IEnumerator FocusRoutine(Transform target, float fieldOfView, float duration)
        {
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float startFov = m_ViewCamera != null ? m_ViewCamera.fieldOfView : fieldOfView;

            for (float t = 0f; t < duration; t += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep))
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                ApplyPose(Vector3.Lerp(startPosition, target.position, k), Quaternion.Slerp(startRotation, target.rotation, k), Mathf.Lerp(startFov, fieldOfView, k));
                yield return null;
            }

            ApplyPose(target.position, target.rotation, fieldOfView);
            // Ends here so callers can wait for the arrival - LateUpdate keeps the camera on the target.
            m_FocusArrived = true;
            m_FocusRoutine = null;
        }

        private IEnumerator ReturnRoutine(float duration)
        {
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float startFov = m_ViewCamera != null ? m_ViewCamera.fieldOfView : m_HomeFieldOfView;
            Transform parent = transform.parent;

            for (float t = 0f; t < duration; t += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep))
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                // The home pose is re-read every frame - it hangs on the player.
                Vector3 homePosition = parent != null ? parent.TransformPoint(HomeLocalPosition) : HomeLocalPosition;
                Quaternion homeRotation = (parent != null ? parent.rotation : Quaternion.identity) * Quaternion.Euler(m_Pitch, 0f, 0f);
                ApplyPose(Vector3.Lerp(startPosition, homePosition, k), Quaternion.Slerp(startRotation, homeRotation, k), Mathf.Lerp(startFov, m_HomeFieldOfView, k));
                yield return null;
            }

            transform.localPosition = HomeLocalPosition;
            transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
            if (m_ViewCamera != null)
            {
                m_ViewCamera.fieldOfView = m_HomeFieldOfView;
            }

            m_FocusRoutine = null;
            IsFocused = false;
        }

        private void ApplyPose(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            transform.SetPositionAndRotation(position, rotation);
            if (m_ViewCamera != null)
            {
                m_ViewCamera.fieldOfView = fieldOfView;
            }
        }

        private void StopFocus()
        {
            if (m_FocusRoutine != null)
            {
                StopCoroutine(m_FocusRoutine);
                m_FocusRoutine = null;
            }
        }

        private IEnumerator FadeRoutine(float target, float duration)
        {
            float start = m_FadeGroup.alpha;

            if (duration > 0f)
            {
                // Scale the time with the distance still to go, so turning a half-done
                // fade around takes half the time instead of crawling.
                float time = duration * Mathf.Abs(target - start);
                for (float t = 0f; t < time; t += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep))
                {
                    ApplyFade(Mathf.Lerp(start, target, t / time));
                    yield return null;
                }
            }

            ApplyFade(target);
            m_FadeRoutine = null;
        }

        private void StopFade()
        {
            if (m_FadeRoutine != null)
            {
                StopCoroutine(m_FadeRoutine);
                m_FadeRoutine = null;
            }
        }

        private void ApplyFade(float alpha)
        {
            m_FadeGroup.alpha = alpha;
            // Only draw the overlay when something is visible - a fully transparent
            // full-screen canvas still costs fill rate.
            m_FadeGroup.gameObject.SetActive(alpha > 0f);
        }

        /// <summary>
        /// Builds the overlay the first time it is needed. Lazy on purpose: other
        /// components may ask for a fade before this Awake has run (Awake order on one
        /// prefab is not guaranteed).
        /// </summary>
        private void EnsureFadeOverlay()
        {
            if (m_FadeGroup != null)
            {
                return;
            }

            // Deliberately NOT parented to the camera: an overlay canvas below a rotated
            // transform inherits the rotation, so tilting the view tilted the black
            // overlay with it and the scene showed past its edges. As a root object it
            // stays screen-aligned; OnDestroy removes it together with the player.
            var canvasObject = new GameObject("PlayerFadeOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = m_FadeSortingOrder;
            UiScaling.UiScale.Apply(canvas);

            m_FadeGroup = canvasObject.GetComponent<CanvasGroup>();
            m_FadeGroup.interactable = false;
            m_FadeGroup.blocksRaycasts = false;

            var imageObject = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(canvasObject.transform, false);

            var rect = (RectTransform)imageObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var image = imageObject.GetComponent<Image>();
            image.color = m_FadeColor;
            image.raycastTarget = false;

            ApplyFade(0f);
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            return angle > 180f ? angle - 360f : angle;
        }

        #endregion
    }
}
