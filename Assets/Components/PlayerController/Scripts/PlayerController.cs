using System;
using System.Collections;
using Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Player
{
    /**
     * Entry point of the player: reads the input and hands it to PlayerMovement
     * (walking/sprinting), PlayerCamera (looking around, fading) and
     * PlayerInteractor (using interactables in the world). Other systems
     * talk to the player through this component - switching input off, locking the
     * cursor, fading to black.
     *
     * Esc / gamepad Start raises PauseRequested, except in focus mode (there Esc
     * belongs to the mini game) and during a fade sequence.
     *
     * Input is created in code (keyboard/mouse and gamepad), so the player works
     * without an InputActionAsset in the project.
     */
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField]
        private PlayerCamera m_Camera;

        [SerializeField]
        private bool m_LockCursor = true;

        /// <summary>Starts on black and fades in once the player is spawned.</summary>
        [Header("Fade")]
        [SerializeField]
        private bool m_FadeInOnStart = true;

        [SerializeField, Min(0f)]
        private float m_StartFadeDuration = 1f;

        [SerializeField, Min(0f)]
        private float m_DefaultFadeDuration = 0.5f;

        private PlayerMovement m_Movement;
        private PlayerCrouch m_Crouch;
        private PlayerInteractor m_Interactor;

        private InputAction m_MoveAction;
        private InputAction m_MouseLookAction;
        private InputAction m_GamepadLookAction;
        private InputAction m_SprintAction;
        private InputAction m_PauseAction;
        /// <summary>One action per InteractionButton, indexed by the enum value.</summary>
        private InputAction[] m_InteractionActions;

        /// <summary>Key names per InteractionButton for the last used device, see GetButtonLabel.</summary>
        private string[] m_ButtonLabels;

        private InputDevice m_LastUsedDevice;

        /// <summary>
        /// Whether the cursor is supposed to be captured. The real lock can get lost
        /// without us asking (window lost focus, Escape in the editor, the lock failed
        /// because the game view had no focus at start) - then it is taken back on the
        /// next click into the game or when the window gets the focus back.
        /// </summary>
        private bool m_WantsCursorLocked;

        /// <summary>Whether the cursor was locked at the end of the last frame, see IsClickForCursor.</summary>
        private bool m_CursorLockedLastFrame;

        /// <summary>Whether the browser plugin is armed to take the cursor back with the next click.</summary>
        private bool m_ArmedForCursor;

        /// <summary>
        /// Counts the reasons the input is blocked (a running fade sequence, a menu, ...),
        /// so two systems blocking at once don't unblock each other by accident.
        /// </summary>
        private int m_InputBlockers;

        public PlayerMovement Movement => m_Movement;

        /// <summary>Crouching (#3570): Ctrl held or C toggled.</summary>
        public PlayerCrouch Crouch => m_Crouch;

        public PlayerCamera Camera => m_Camera;

        /// <summary>Null if the player prefab has no PlayerInteractor.</summary>
        public PlayerInteractor Interactor => m_Interactor;

        /// <summary>
        /// The device the player used last - the keyboard for keyboard and mouse
        /// alike. Decides which key names hints show.
        /// </summary>
        public InputDevice LastUsedDevice => m_LastUsedDevice;

        /// <summary>Raised when the player switches between keyboard/mouse and a gamepad.</summary>
        public event Action<InputDevice> LastUsedDeviceChanged;

        /// <summary>
        /// Raised when the player presses Esc / gamepad Start, see CanRequestPause.
        /// Independent of InputEnabled, so an open pause menu can use it to close again.
        /// </summary>
        public event Action PauseRequested;

        /// <summary>
        /// Switches movement and look off without disabling the component, e.g. while
        /// a menu or dialog is open. Gravity keeps working.
        /// </summary>
        public bool InputEnabled { get; set; } = true;

        /// <summary>
        /// The player can't walk or sprint (gravity keeps working). Looking around and
        /// interacting are not affected - see FocusCamera for handing the whole view away.
        /// </summary>
        public bool MovementDisabled { get; set; }

        /// <summary>
        /// The player can't use interactables (no hint, no button) - e.g. while sitting.
        /// Looking around is not affected.
        /// </summary>
        public bool InteractionDisabled { get; set; }

        /// <summary>True while the camera is handed to something in the world (FocusCamera).</summary>
        public bool IsCameraFocused => m_Camera != null && m_Camera.IsFocused;

        /// <summary>
        /// The cursor should be captured but isn't - the next click into the game takes it
        /// back (and does nothing else). In the browser the HUD asks for that click (#3527).
        /// </summary>
        public bool IsWaitingForCursorClick => ShouldRecaptureCursor();

        /// <summary>
        /// Set when the player goes away for another level with a player in it (restart,
        /// next election): disabling then leaves the cursor captured. Freeing it would end
        /// the browser's pointer lock, which only a click gives back - the lock the click
        /// on the button just took is handed on to the next player (#3527).
        /// </summary>
        public bool KeepCursorWhenDisabled { get; set; }

        private bool m_MovementDisabledBeforeFocus;

        private bool CanReceiveInput => InputEnabled && m_InputBlockers == 0;

        #region Unity Event Functions

        private void Awake()
        {
            m_Movement = GetComponent<PlayerMovement>();
            // Crouching comes with every player (#3570) - added here, so no prefab needs it.
            if (!TryGetComponent(out m_Crouch))
            {
                m_Crouch = gameObject.AddComponent<PlayerCrouch>();
            }

            if (m_Camera == null)
            {
                m_Camera = GetComponentInChildren<PlayerCamera>();
            }

            if (m_Camera == null)
            {
                Debug.LogError($"{nameof(PlayerController)}: no {nameof(PlayerCamera)} found on the player.", this);
            }
            else if (m_FadeInOnStart)
            {
                // Black right away, before the first frame is drawn - fading in from
                // Start alone would flash the scene for a frame.
                m_Camera.SetFade(1f);
            }

            CreateInputActions();

            m_Interactor = GetComponent<PlayerInteractor>();

            // Until the first input arrives: keyboard if there is one, otherwise a gamepad.
            m_LastUsedDevice = (InputDevice)Keyboard.current ?? Gamepad.current;
            UpdateKeyLabels();
        }

        private void Start()
        {
            if (m_FadeInOnStart && m_Camera != null)
            {
                m_Camera.FadeIn(m_StartFadeDuration);
            }
        }

        private void OnEnable()
        {
            m_MoveAction.Enable();
            m_MouseLookAction.Enable();
            m_GamepadLookAction.Enable();
            m_SprintAction.Enable();
            m_PauseAction.Enable();
            foreach (InputAction action in m_InteractionActions)
            {
                action.Enable();
            }

            InputSystem.onActionChange += OnActionChange;

            if (m_LockCursor)
            {
                SetCursorLocked(true);
            }
        }

        private void OnDisable()
        {
            m_MoveAction.Disable();
            m_MouseLookAction.Disable();
            m_GamepadLookAction.Disable();
            m_SprintAction.Disable();
            m_PauseAction.Disable();
            foreach (InputAction action in m_InteractionActions)
            {
                action.Disable();
            }

            InputSystem.onActionChange -= OnActionChange;

            if (m_LockCursor && !KeepCursorWhenDisabled)
            {
                // Free the cursor, but keep the wish - re-enabling captures it again.
                ApplyCursorLock(false);
            }

            ArmBrowserLock(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && ShouldRecaptureCursor())
            {
                ApplyCursorLock(true);
            }
        }

        private void OnDestroy()
        {
            m_MoveAction?.Dispose();
            m_MouseLookAction?.Dispose();
            m_GamepadLookAction?.Dispose();
            m_SprintAction?.Dispose();
            m_PauseAction?.Dispose();
            if (m_InteractionActions != null)
            {
                foreach (InputAction action in m_InteractionActions)
                {
                    action.Dispose();
                }
            }
        }

        private void Update()
        {
            // Before the InputEnabled check on purpose - a pause menu that switched the
            // input off still has to hear the request to close.
            if (m_PauseAction.WasPressedThisFrame() && CanRequestPause(IsCameraFocused, m_InputBlockers > 0))
            {
                PauseRequested?.Invoke();
            }

            // Not while the game time stands still either (an explanation card, #3639).
            bool canAct = CanAct(CanReceiveInput, Time.timeScale);

            // Don't spin the view while the cursor is free (e.g. alt-tabbed or in a menu).
            bool canLook = canAct && !IsCameraFocused && (!m_LockCursor || IsCursorLocked);
            if (canLook && m_Camera != null)
            {
                m_Camera.Look(m_MouseLookAction.ReadValue<Vector2>(), m_GamepadLookAction.ReadValue<Vector2>());
            }

            // Always called, also with zero input, so gravity and braking keep working.
            bool canMove = canAct && !MovementDisabled;
            Vector2 move = canMove ? m_MoveAction.ReadValue<Vector2>() : Vector2.zero;
            // Crouching like the rest of the movement: not in a booth, on a seat, in the pause or a fade (#3570).
            m_Crouch.Tick(canMove && !IsCameraFocused, Time.deltaTime);
            bool sprint = canMove && m_SprintAction.IsPressed() && !m_Crouch.IsCrouching;
            m_Movement.StanceMultiplier = PlayerCrouch.SpeedAt(m_Crouch.Blend);
            m_Movement.Move(move, sprint);

            // After look and move, so the ray uses this frame's view.
            if (m_Interactor != null)
            {
                m_Interactor.UpdateInteraction(canLook && !InteractionDisabled);
            }

            // At the end on purpose: this frame ran with canLook = false, so the click
            // that captures the cursor doesn't also look around or use an interactable.
            bool recapture = ShouldRecaptureCursor();
            if (recapture && WasMouseClickedThisFrame())
            {
                ApplyCursorLock(true);
            }

            // In the browser Unity's own lock only comes with the input after this click;
            // the plugin takes it in the browser's handler of the click itself.
            ArmBrowserLock(recapture);
        }

        private void LateUpdate()
        {
            m_CursorLockedLastFrame = IsCursorLocked;
        }

        #endregion

        #region Public Methods

        /// <summary>The pause button: Esc on the keyboard, Start on a gamepad.</summary>
        public static InputAction CreatePauseAction()
        {
            InputAction pause = new InputAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");
            return pause;
        }

        /// <summary>
        /// Whether a pause may be requested: not in focus mode (Esc leaves the mini game
        /// there) and not while the input is blocked by a fade sequence.
        /// </summary>
        public static bool CanRequestPause(bool cameraFocused, bool inputBlocked) => !cameraFocused && !inputBlocked;

        /// <summary>
        /// Whether the player may look around, walk and use things this frame: the input is
        /// his and the game time runs (#3639). While the time stands still (Time.timeScale 0:
        /// an explanation card, the pause) he does nothing - walking would stand still on its
        /// own, but the mouse delta doesn't scale with deltaTime, so the view would still turn
        /// under the card. Whoever stops the time freezes the player with it; no card has to.
        /// The pause request and the click that captures the cursor don't go through this.
        /// </summary>
        public static bool CanAct(bool canReceiveInput, float timeScale) => canReceiveInput && timeScale > 0f;

        /// <summary>
        /// Whether a press this frame only (re)captures the cursor: the cursor should be
        /// locked but isn't yet, or got locked only this frame. In the browser the lock
        /// comes with the click itself (BrowserPointerLock asks for it in the browser's
        /// handler of the click), so the press may already see it locked.
        /// </summary>
        public static bool IsClickForCursor(bool wantsLocked, bool lockedNow, bool lockedLastFrame)
        {
            return wantsLocked && (!lockedNow || !lockedLastFrame);
        }

        public bool IsButtonPressed(InteractionButton button) => m_InteractionActions[(int)button].IsPressed();

        /// <summary>
        /// Whether the button went down this frame. Not for the click that only captures the
        /// cursor (IsClickForCursor) - it must not swing the bat or use something.
        /// </summary>
        public bool WasButtonPressedThisFrame(InteractionButton button)
        {
            return m_InteractionActions[(int)button].WasPressedThisFrame()
                   && !IsClickForCursor(m_LockCursor && m_WantsCursorLocked, IsCursorLocked, m_CursorLockedLastFrame);
        }

        public bool WasButtonReleasedThisFrame(InteractionButton button) => m_InteractionActions[(int)button].WasReleasedThisFrame();

        /// <summary>
        /// The key name of the button on the device the player is using, e.g. "E" /
        /// "LMB" on keyboard and mouse, "A" / "RT" on an Xbox pad.
        /// </summary>
        public string GetButtonLabel(InteractionButton button) => m_ButtonLabels[(int)button];

        /// <summary>
        /// Captures (true) or frees (false) the cursor. Freed with this - e.g. by a menu -
        /// it stays free until it is locked again with this; a lock that was lost on its
        /// own is taken back automatically.
        /// </summary>
        public void SetCursorLocked(bool locked)
        {
            m_WantsCursorLocked = locked;
            ApplyCursorLock(locked);

            // Unity's own lock in the browser waits for the next input; the browser lets the
            // game take the pointer back at once when the game freed it itself (#3696).
            if (locked && m_LockCursor && BrowserPointerLock.IsAvailable && !BrowserPointerLock.IsLocked)
            {
                BrowserPointerLock.Request();
            }
        }

        /// <summary>
        /// Hands the view to something in the world, e.g. a mini game: movement is
        /// disabled, looking around and interacting stop, the cursor is freed (for
        /// clicking in the mini game) and the camera moves smoothly to the view point.
        /// Yield the result to wait until the camera has arrived. Undo with ReleaseCamera.
        /// </summary>
        /// <summary>
        /// Shoves the player <paramref name="offset"/> across the floor over
        /// <paramref name="seconds"/>, eased out - somebody pushed him. It goes through the
        /// CharacterController, so walls stop it exactly like walking does, and it runs on the
        /// player, so it finishes even if whoever pushed is gone.
        ///
        /// Whoever calls it decides how far and in which direction; this only moves.
        /// </summary>
        public Coroutine Push(Vector3 offset, float seconds)
        {
            CharacterController controller = GetComponent<CharacterController>();
            if (controller == null || offset.sqrMagnitude <= 0.000001f)
            {
                return null;
            }

            return StartCoroutine(PushRoutine(controller, offset, seconds));
        }

        private System.Collections.IEnumerator PushRoutine(CharacterController controller, Vector3 offset, float seconds)
        {
            float done = 0f;
            while (done < 1f && controller != null && controller.enabled)
            {
                float step = Time.deltaTime / Mathf.Max(0.01f, seconds);
                float before = PushEase(done);
                done = Mathf.Min(1f, done + step);
                controller.Move(offset * (PushEase(done) - before));
                yield return null;
            }
        }

        private static float PushEase(float t) => 1f - (1f - t) * (1f - t);

        public Coroutine FocusCamera(Transform viewPoint, float fieldOfView, float duration = 0.8f)
        {
            if (!IsCameraFocused)
            {
                m_MovementDisabledBeforeFocus = MovementDisabled;
            }

            MovementDisabled = true;
            if (m_Interactor != null)
            {
                m_Interactor.CancelInteraction();
            }

            SetCursorLocked(false);
            return m_Camera.FocusOn(viewPoint, fieldOfView, duration);
        }

        /// <summary>
        /// Brings the camera back to the player and gives control back once it has
        /// arrived. Yield the result to wait for that.
        /// </summary>
        public Coroutine ReleaseCamera(float duration = 0.8f)
        {
            return StartCoroutine(ReleaseCameraRoutine(duration));
        }

        /// <summary>Fades to black. Negative duration = the default duration.</summary>
        public Coroutine FadeOut(float duration = -1f) => m_Camera.FadeOut(ResolveDuration(duration));

        /// <summary>Fades back from black. Negative duration = the default duration.</summary>
        public Coroutine FadeIn(float duration = -1f) => m_Camera.FadeIn(ResolveDuration(duration));

        /// <summary>
        /// Fades to black, runs onBlack while the screen is fully black (teleport,
        /// swap a room, load something), holds for a moment and fades back in. The
        /// player can't move or look for the whole sequence. Yield the result to wait
        /// for the end.
        /// </summary>
        public Coroutine FadeThroughBlack(Action onBlack, float fadeOutDuration = -1f, float holdDuration = 0.2f, float fadeInDuration = -1f)
        {
            return StartCoroutine(FadeThroughBlackRoutine(onBlack, ResolveDuration(fadeOutDuration), holdDuration, ResolveDuration(fadeInDuration)));
        }

        /// <summary>
        /// Fades through black and puts the player on the given point, facing its
        /// direction and looking straight ahead.
        /// </summary>
        public Coroutine TeleportWithFade(Transform target)
        {
            return FadeThroughBlack(() =>
            {
                m_Movement.Teleport(target.position, target.eulerAngles.y);
                m_Camera.SetPitch(0f);
            });
        }

        #endregion

        #region Private Methods

        private IEnumerator FadeThroughBlackRoutine(Action onBlack, float fadeOutDuration, float holdDuration, float fadeInDuration)
        {
            m_InputBlockers++;
            try
            {
                yield return m_Camera.FadeOut(fadeOutDuration);

                onBlack?.Invoke();

                if (holdDuration > 0f)
                {
                    yield return new WaitForSecondsRealtime(holdDuration);
                }

                yield return m_Camera.FadeIn(fadeInDuration);
            }
            finally
            {
                // finally also runs when the coroutine is stopped or the player destroyed.
                m_InputBlockers--;
            }
        }

        private static void ApplyCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private bool ShouldRecaptureCursor()
        {
            return m_LockCursor && m_WantsCursorLocked && isActiveAndEnabled && CanReceiveInput
                && !IsCursorLocked;
        }

        /// <summary>
        /// Whether the cursor really is captured. In the browser Cursor.lockState stays
        /// Locked when the browser lets go on its own (Esc, focus lost) or refuses the
        /// lock, so the browser itself is asked there (#3527).
        /// </summary>
        private static bool IsCursorLocked => BrowserPointerLock.IsAvailable
            ? BrowserPointerLock.IsLocked
            : Cursor.lockState == CursorLockMode.Locked;

        private void ArmBrowserLock(bool armed)
        {
            if (!BrowserPointerLock.IsAvailable || m_ArmedForCursor == armed)
            {
                return;
            }

            m_ArmedForCursor = armed;
            BrowserPointerLock.SetArmed(armed, false);
        }

        private static bool WasMouseClickedThisFrame()
        {
            Mouse mouse = Mouse.current;
            return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        }

        private IEnumerator ReleaseCameraRoutine(float duration)
        {
            yield return m_Camera.ReturnToPlayer(duration);

            MovementDisabled = m_MovementDisabledBeforeFocus;
            if (m_LockCursor)
            {
                SetCursorLocked(true);
            }
        }

        private float ResolveDuration(float duration) => duration < 0f ? m_DefaultFadeDuration : duration;

        /// <summary>
        /// Watches every performed action to see which device the player is using.
        /// Sticks have a deadzone by default, so a resting gamepad does not steal the
        /// hints from someone playing with keyboard and mouse.
        /// </summary>
        private void OnActionChange(object actionOrMap, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || !(actionOrMap is InputAction action))
            {
                return;
            }

            InputControl control = action.activeControl;
            if (control == null)
            {
                return;
            }

            InputDevice device = control.device;
            // Keyboard and mouse are one setup - moving the mouse must not switch away
            // from the keyboard names.
            if (device is Mouse && Keyboard.current != null)
            {
                device = Keyboard.current;
            }

            if (device == m_LastUsedDevice)
            {
                return;
            }

            m_LastUsedDevice = device;
            UpdateKeyLabels();
            LastUsedDeviceChanged?.Invoke(device);
        }

        private void UpdateKeyLabels()
        {
            m_ButtonLabels ??= new string[m_InteractionActions.Length];
            for (int i = 0; i < m_InteractionActions.Length; i++)
            {
                m_ButtonLabels[i] = GetBindingLabel(m_InteractionActions[i], m_LastUsedDevice);
            }
        }

        /// <summary>
        /// The name of the action's key on the given device, e.g. "E" on the keyboard,
        /// "A" on an Xbox pad, "Cross" on a PlayStation pad. Taken from the binding, so
        /// it stays right after rebinding. The keyboard stands for keyboard and mouse,
        /// so mouse buttons are found as well. Falls back to the first binding.
        /// </summary>
        private static string GetBindingLabel(InputAction action, InputDevice device)
        {
            InputDevice[] devices = device is Keyboard ? new InputDevice[] { device, Mouse.current } : new[] { device };

            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || binding.isPartOfComposite)
                {
                    continue;
                }

                foreach (InputDevice candidate in devices)
                {
                    if (candidate == null)
                    {
                        continue;
                    }

                    InputControl control = InputControlPath.TryFindControl(candidate, binding.effectivePath);
                    if (control != null)
                    {
                        return string.IsNullOrEmpty(control.shortDisplayName) ? control.displayName : control.shortDisplayName;
                    }
                }
            }

            return action.bindings.Count > 0 ? action.GetBindingDisplayString(0) : string.Empty;
        }

        private void CreateInputActions()
        {
            m_MoveAction = new InputAction("Move", InputActionType.Value);
            m_MoveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            m_MoveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            m_MoveAction.AddBinding("<Gamepad>/leftStick");

            // Mouse and stick are separate actions because they need different scaling:
            // mouse delta is already "per frame", the stick is a rate and needs deltaTime.
            m_MouseLookAction = new InputAction("MouseLook", InputActionType.Value, "<Mouse>/delta");
            m_GamepadLookAction = new InputAction("GamepadLook", InputActionType.Value, "<Gamepad>/rightStick");

            m_SprintAction = new InputAction("Sprint", InputActionType.Button);
            m_SprintAction.AddBinding("<Keyboard>/leftShift");
            m_SprintAction.AddBinding("<Gamepad>/leftStickPress");

            m_PauseAction = CreatePauseAction();

            // Keyboard/mouse binding first - it is the fallback name in the hints.
            m_InteractionActions = new InputAction[Enum.GetValues(typeof(InteractionButton)).Length];

            InputAction use = new InputAction(nameof(InteractionButton.Use), InputActionType.Button);
            use.AddBinding("<Keyboard>/e");
            use.AddBinding("<Gamepad>/buttonSouth");
            m_InteractionActions[(int)InteractionButton.Use] = use;

            InputAction interact = new InputAction(nameof(InteractionButton.Interact), InputActionType.Button);
            interact.AddBinding("<Mouse>/leftButton");
            interact.AddBinding("<Gamepad>/rightTrigger");
            m_InteractionActions[(int)InteractionButton.Interact] = interact;

            InputAction grab = new InputAction(nameof(InteractionButton.Grab), InputActionType.Button);
            grab.AddBinding("<Mouse>/rightButton");
            grab.AddBinding("<Gamepad>/leftTrigger");
            m_InteractionActions[(int)InteractionButton.Grab] = grab;
        }

        #endregion
    }
}
