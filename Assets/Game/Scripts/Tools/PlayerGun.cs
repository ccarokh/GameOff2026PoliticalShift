using System;
using Interaction;
using Player;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PoliticalShift.Tools
{
    /**
     * The base of the player's guns (#3548): the water pistol now, the dart blaster later
     * (#3550). A gun is a tool of the slot bar (PlayerTools) and a weapon (IPlayerWeapon):
     * drawn, the guards turn stern.
     *
     * What every gun shares, so a new one only says what a shot does (Fire):
     * - The model (ModelPrefab) in the lower right of the view, a child of the player camera,
     *   without colliders or shadows; taking and putting away slide it in from below.
     * - The Interact button (left mouse button / right trigger) shoots - under the same
     *   conditions as the hammer swings (BonkRules.CanSwing: in hand, not in a booth, not
     *   paused or fading, not looking at something used with that button), with Cooldown
     *   between two shots.
     * - The ammo (WeaponAmmo, Capacity shots): a shot takes one; empty, the gun clicks and
     *   raises DryFired (the gun says how to get more). Refill fills it up at once.
     * - Or a stream instead of shots, for a gun with StreamPerSecond > 0 (the water pistol):
     *   a press starts it, it runs for as long as the button is held and drains that much
     *   charge per second; Fire is called every frame of it. It stops on release, when the
     *   gun can't shoot any more (put away, paused, ...) or when the tank runs dry - then
     *   DryFired, as for a press on an empty tank.
     * - Reloading (#3550), for a gun with ReloadSeconds > 0: R / gamepad X (west) starts it
     *   (TryReload, WeaponReload), the gun dips and tilts for that long and can't shoot, then
     *   the magazine is full. Putting the gun away cancels it.
     * - A small kick upwards on every shot.
     * - Muzzle: a transform at the end of the barrel, aimed at what the crosshair is on (along
     *   the view if the barrel already sticks through that surface).
     * - A ball hand with the arm in the sleeve colour holds it round the grip (#3579,
     *   WeaponHand, HandGrip).
     * - Model and hand are on the first-person layer (#3552): the dressing mirror shows the
     *   figure holding its own copy instead, just where this one is (MirrorFigureWeapons).
     *
     * Hits are reported like the hammer's (PlayerWeapons.ReportAttack), so the guards see a
     * shot just like a swing.
     */
    [DefaultExecutionOrder(100)] // After the PlayerController (this frame's view) and PlayerTools (50).
    [RequireComponent(typeof(PlayerController))]
    public abstract class PlayerGun : MonoBehaviour, IPlayerWeapon
    {
        private const float KickDegrees = 7f;
        private const float KickSeconds = 0.18f;

        /// <summary>How far the gun dips while reloading (camera space) and how far it tilts (degrees round x and z).</summary>
        private static readonly Vector3 ReloadDip = new(-0.04f, -0.12f, -0.05f);
        private static readonly Vector3 ReloadTilt = new(28f, 0f, 35f);

        /// <summary>How far ahead the muzzle aims when the crosshair is on nothing (m).</summary>
        private const float AimDistance = 12f;

        private readonly RaycastHit[] m_Hits = new RaycastHit[16];

        private PlayerController m_Player;
        private Transform m_Pivot;
        private Transform m_Muzzle;
        private float m_LastShotTime = float.NegativeInfinity;
        private float m_KickLeft;
        private bool m_Streaming;
        private bool m_Drawn;
        private float m_DrawAmount;
        private WeaponReload m_Reload;
        private InputAction m_ReloadAction;
        private WeaponHand m_Hand;

        public abstract string ToolName { get; }

        /// <summary>Shots per tank or magazine.</summary>
        public abstract int Capacity { get; }

        /// <summary>Seconds between two shots.</summary>
        public abstract float Cooldown { get; }

        public WeaponAmmo Ammo { get; private set; }

        /// <summary>A gun in the hand is something a guard reacts to (#3539).</summary>
        public bool Conspicuous => true;

        public bool IsDrawn => m_Drawn;

        /// <summary>In hand all the way and not reloading - only then it shoots.</summary>
        public bool IsReady => m_Drawn && m_DrawAmount >= 1f && !IsReloading;

        /// <summary>A reload runs right now (#3550).</summary>
        public bool IsReloading => m_Reload != null && m_Reload.IsRunning;

        /// <summary>0..1 through the running reload, 0 while none runs.</summary>
        public float ReloadProgress => m_Reload != null ? m_Reload.Progress : 0f;

        /// <summary>The stream runs right now (only a gun with StreamPerSecond > 0).</summary>
        public bool IsStreaming => m_Streaming;

        /// <summary>The end of the barrel (a child of the model), null before the model is built.</summary>
        public Transform Muzzle => m_Muzzle;

        /// <summary>
        /// What holds the model in the view (#3579): moved with drawing, the kick and the reload,
        /// active only while the gun shows. Null before it is built. The mirror figure's gun hangs from it.
        /// </summary>
        public Transform HeldPivot => m_Pivot;

        /// <summary>The model in hand (ToolModels); null = an empty hand.</summary>
        public GameObject HeldModel => ModelPrefab;

        /// <summary>Where the hand holds the gun (#3579), in the pivot's space: round the grip, below the top of it (the model's origin).</summary>
        public abstract Vector3 HandGrip { get; }

        /// <summary>The hand on the grip in the view (#3579), null before the model is built.</summary>
        public WeaponHand Hand => m_Hand;

        protected PlayerController Player => m_Player;

        /// <summary>The model, from ToolModels; null = an empty hand (the gun still works).</summary>
        protected abstract GameObject ModelPrefab { get; }

        /// <summary>Where the model sits in hand, in camera space (the model's origin).</summary>
        protected abstract Vector3 HoldPosition { get; }

        /// <summary>Where it sits put away - out of sight below the view.</summary>
        protected abstract Vector3 PutAwayPosition { get; }

        /// <summary>How the model is turned in hand, in camera space.</summary>
        protected abstract Quaternion HoldRotation { get; }

        /// <summary>The end of the barrel in model space.</summary>
        protected abstract Vector3 MuzzleOffset { get; }

        /// <summary>Seconds to take or put away the gun.</summary>
        protected virtual float DrawDuration => 0.2f;

        /// <summary>Seconds a reload takes (R); 0 = this gun is not reloaded by hand (the water pistol).</summary>
        protected virtual float ReloadSeconds => 0f;

        /// <summary>Charge the stream drains per second while the button is held; 0 = one shot per press (the dart blaster).</summary>
        protected virtual float StreamPerSecond => 0f;

        /// <summary>Raised with the new state when the gun is taken in hand (true) or put away (false).</summary>
        public event Action<bool> DrawnChanged;

        /// <summary>Raised on every shot - for a stream when it starts.</summary>
        public event Action Fired;

        /// <summary>Raised when the button is pressed with an empty tank or magazine.</summary>
        public event Action DryFired;

        /// <summary>Raised when a reload starts.</summary>
        public event Action ReloadStarted;

        /// <summary>Raised when a reload is done and the magazine is full.</summary>
        public event Action Reloaded;

        #region Unity Event Functions

        protected virtual void Awake()
        {
            m_Player = GetComponent<PlayerController>();
            // A tank (stream) shows its fill level, a magazine its shots of all: "73" / "4/6".
            Ammo = new WeaponAmmo(Capacity, StreamPerSecond <= 0f);
            if (ReloadSeconds > 0f)
            {
                m_Reload = new WeaponReload(ReloadSeconds);
                m_ReloadAction = new InputAction($"{ToolName}Reload", InputActionType.Button);
                m_ReloadAction.AddBinding("<Keyboard>/r");
                m_ReloadAction.AddBinding("<Gamepad>/buttonWest");
            }
        }

        protected virtual void OnEnable()
        {
            m_ReloadAction?.Enable();
        }

        protected virtual void OnDisable()
        {
            m_ReloadAction?.Disable();
            StopStream();
        }

        protected virtual void Start()
        {
            BuildModel();
        }

        protected virtual void OnDestroy()
        {
            m_ReloadAction?.Dispose();
            m_Hand?.Destroy();
            if (m_Pivot != null)
            {
                Destroy(m_Pivot.gameObject);
            }
        }

        protected virtual void Update()
        {
            m_DrawAmount = Mathf.MoveTowards(m_DrawAmount, m_Drawn ? 1f : 0f, Time.deltaTime / DrawDuration);
            m_KickLeft = Mathf.Max(0f, m_KickLeft - Time.deltaTime);
            if (m_Reload != null && m_Reload.Tick(Time.deltaTime, Ammo))
            {
                Reloaded?.Invoke();
            }

            if (m_Pivot != null)
            {
                // Put away, or in a booth (the view belongs to the mini game): no gun in view.
                m_Pivot.gameObject.SetActive(m_DrawAmount > 0f && !m_Player.IsCameraFocused);
                float kick = KickDegrees * Mathf.Sin(m_KickLeft / KickSeconds * Mathf.PI * 0.5f);
                // Reloading: down and tilted inwards, back up at the end.
                float dip = Mathf.Sin(ReloadProgress * Mathf.PI);
                m_Pivot.localPosition = Vector3.Lerp(PutAwayPosition, HoldPosition, Mathf.SmoothStep(0f, 1f, m_DrawAmount))
                                        + ReloadDip * dip;
                m_Pivot.localRotation = HoldRotation * Quaternion.Euler(-kick + ReloadTilt.x * dip, 0f, ReloadTilt.z * dip);
                // The hand goes along with the gun (#3579).
                if (m_Hand != null && m_Pivot.gameObject.activeSelf)
                {
                    m_Hand.Lay();
                }
            }

            if (m_ReloadAction != null && m_ReloadAction.WasPressedThisFrame() && CanReloadNow())
            {
                TryReload();
            }

            if (StreamPerSecond > 0f)
            {
                UpdateStream();
            }
            else if (m_Player.WasButtonPressedThisFrame(InteractionButton.Interact) && CanFireNow())
            {
                TryFire();
            }
        }

        #endregion

        #region Public Methods

        /// <summary>Whether a press of the button would shoot (or click empty) right now.</summary>
        public bool CanFireNow()
        {
            return BonkRules.CanSwing(IsReady, m_Player.InputEnabled, m_Player.IsCameraFocused, PlayerWeapons.IsFading(m_Player),
                PlayerWeapons.IsPaused, PlayerWeapons.LooksAtUsable(m_Player), Time.time - m_LastShotTime, Cooldown);
        }

        /// <summary>Whether R would start a reload right now: in hand, magazine not full, nothing in the way.</summary>
        public bool CanReloadNow()
        {
            return m_Reload != null && m_Drawn && m_DrawAmount >= 1f && !m_Reload.IsRunning && !Ammo.IsFull
                   && m_Player.InputEnabled && !m_Player.IsCameraFocused && !PlayerWeapons.IsFading(m_Player) && !PlayerWeapons.IsPaused;
        }

        /// <summary>Starts a reload (without the input checks of CanReloadNow); false if it can't (full, running, no reload).</summary>
        public bool TryReload()
        {
            if (m_Reload == null || !m_Reload.TryStart(Ammo))
            {
                return false;
            }

            ReloadStarted?.Invoke();
            return true;
        }

        /// <summary>Taken in hand (true) or put away (false) - called by PlayerTools.</summary>
        public void SetEquipped(bool equipped)
        {
            SetDrawn(equipped);
        }

        /// <summary>Takes the gun in hand (true) or puts it away (false) right away, without any checks.</summary>
        public void SetDrawn(bool drawn)
        {
            if (m_Drawn == drawn)
            {
                return;
            }

            m_Drawn = drawn;
            if (drawn)
            {
                // Today's clothes may be other ones than the last time it was in hand.
                m_Hand?.MarkDirty();
            }
            else
            {
                // Put away in the middle of a reload: the magazine stays as it was.
                m_Reload?.Cancel();
                StopStream();
            }

            DrawnChanged?.Invoke(drawn);
        }

        /// <summary>
        /// Shoots once (without checking CanFireNow): takes a shot of ammo and fires, or clicks
        /// empty (DryFired). Never while reloading. True if it fired.
        /// </summary>
        public bool TryFire()
        {
            if (IsReloading)
            {
                return false;
            }

            m_LastShotTime = Time.time;
            if (!Ammo.TryUse())
            {
                DryFired?.Invoke();
                return false;
            }

            m_KickLeft = KickSeconds;
            Transform view = m_Player.Camera != null ? m_Player.Camera.transform : transform;
            AimMuzzle(view);
            Fire(view);
            Fired?.Invoke();
            return true;
        }

        /// <summary>
        /// Starts the stream (without checking CanFireNow), for a gun with StreamPerSecond > 0:
        /// false and DryFired if the tank is empty. Running already: true, nothing changes.
        /// </summary>
        public bool StartStream()
        {
            if (StreamPerSecond <= 0f || IsReloading)
            {
                return false;
            }

            if (m_Streaming)
            {
                return true;
            }

            m_LastShotTime = Time.time;
            if (Ammo.IsEmpty)
            {
                DryFired?.Invoke();
                return false;
            }

            m_Streaming = true;
            OnStreamChanged(true);
            Fired?.Invoke();
            return true;
        }

        /// <summary>
        /// One frame of the running stream, <paramref name="deltaTime"/> seconds long: drains
        /// StreamPerSecond for that long and fires along the view. Runs the tank dry: the stream
        /// stops and DryFired. False if no stream runs (any more).
        /// </summary>
        public bool Spray(float deltaTime)
        {
            if (!m_Streaming)
            {
                return false;
            }

            Ammo.Drain(StreamPerSecond * Mathf.Max(0f, deltaTime));
            Transform view = m_Player != null && m_Player.Camera != null ? m_Player.Camera.transform : transform;
            AimMuzzle(view);
            Fire(view);
            if (Ammo.IsEmpty)
            {
                StopStream();
                DryFired?.Invoke();
                return false;
            }

            return true;
        }

        /// <summary>Stops the stream, if it runs.</summary>
        public void StopStream()
        {
            if (!m_Streaming)
            {
                return;
            }

            m_Streaming = false;
            m_LastShotTime = Time.time; // The cooldown runs from the end of a stream.
            OnStreamChanged(false);
        }

        /// <summary>
        /// Whether <paramref name="target"/> lies behind the <paramref name="muzzle"/> (or right at
        /// it) seen along the view <paramref name="forward"/> - the muzzle sticks through the
        /// surface the crosshair is on (#3552).
        /// </summary>
        public static bool AimsBehind(Vector3 muzzle, Vector3 target, Vector3 forward)
        {
            return Vector3.Dot(target - muzzle, forward) < 0.05f;
        }

        /// <summary>Fills the ammo up (water cooler, reload). False if it was full already.</summary>
        public bool Refill()
        {
            return Ammo.Refill();
        }

        public abstract void BuildIcon(RectTransform box);

        #endregion

        #region Protected Methods

        /// <summary>One shot along the view (the crosshair) - or one frame of the stream. The ammo is already taken.</summary>
        protected abstract void Fire(Transform view);

        /// <summary>
        /// The first voter along the view within <paramref name="range"/> (sphere cast of
        /// <paramref name="radius"/>), null if none or something else is in the way;
        /// <paramref name="hit"/> is the first thing hit, if any.
        /// </summary>
        protected VoterNpc FindVoter(Transform view, float radius, float range, out RaycastHit hit, out bool hitSomething)
        {
            return FindVoter(view, radius, range, out hit, out hitSomething, out _);
        }

        /// <summary>As above; <paramref name="lying"/> is the first knocked-out voter passed on the way (#3658, PlayerWeapons.FindVoter).</summary>
        protected VoterNpc FindVoter(Transform view, float radius, float range, out RaycastHit hit, out bool hitSomething, out VoterNpc lying)
        {
            return PlayerWeapons.FindVoter(transform, view.position, view.forward, radius, range, m_Hits, out hit, out hitSomething, out lying);
        }

        /// <summary>The stream started (true) or stopped (false) - only a gun with StreamPerSecond > 0.</summary>
        protected virtual void OnStreamChanged(bool streaming)
        {
        }

        /// <summary>The model and the muzzle are there - add effects at the muzzle.</summary>
        protected virtual void OnModelBuilt(Transform muzzle)
        {
        }

        /// <summary>The player's eye, for the guards (PlayerWeapons.ReportAttack).</summary>
        protected Vector3 EyePosition => m_Player.Camera != null ? m_Player.Camera.transform.position : transform.position;

        #endregion

        #region Private Methods

        /// <summary>The stream: a press starts it, it runs while the button is held and the gun can shoot.</summary>
        private void UpdateStream()
        {
            if (!m_Streaming)
            {
                if (m_Player.WasButtonPressedThisFrame(InteractionButton.Interact) && CanFireNow())
                {
                    StartStream();
                }
            }
            else if (!m_Player.IsButtonPressed(InteractionButton.Interact) || !CanKeepStreaming())
            {
                StopStream();
            }

            if (m_Streaming)
            {
                Spray(Time.deltaTime);
            }
        }

        /// <summary>CanFireNow without the cooldown: that is the pause between two streams, not within one.</summary>
        private bool CanKeepStreaming()
        {
            return BonkRules.CanSwing(IsReady, m_Player.InputEnabled, m_Player.IsCameraFocused, PlayerWeapons.IsFading(m_Player),
                PlayerWeapons.IsPaused, PlayerWeapons.LooksAtUsable(m_Player), 0f, 0f);
        }

        /// <summary>Turns the muzzle to what the crosshair is on, so the shot meets it.</summary>
        private void AimMuzzle(Transform view)
        {
            if (m_Muzzle == null)
            {
                return;
            }

            Vector3 target = view.position + view.forward * AimDistance;
            if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, AimDistance, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
            {
                target = hit.point;
            }

            // Right at a wall or the mirror the muzzle may already be beyond what the crosshair is
            // on: then it shoots along the view, never back out of the surface at the player (#3552).
            Vector3 direction = AimsBehind(m_Muzzle.position, target, view.forward) ? view.forward : target - m_Muzzle.position;
            if (direction.sqrMagnitude > 1e-4f)
            {
                m_Muzzle.rotation = Quaternion.LookRotation(direction, view.up);
            }
        }

        private void BuildModel()
        {
            PlayerCamera playerCamera = m_Player.Camera;
            if (playerCamera == null)
            {
                Debug.LogWarning($"{GetType().Name}: the player has no camera, no gun in view.", this);
                return;
            }

            m_Pivot = new GameObject(ToolName).transform;
            m_Pivot.SetParent(playerCamera.transform, false);
            m_Pivot.localPosition = PutAwayPosition;
            m_Pivot.localRotation = HoldRotation;
            m_Pivot.gameObject.SetActive(false);

            // Only in the player's own view, not in the mirror (#3552) - the muzzle and its effects stay in the world.
            int firstPerson = ToolModels.FirstPersonLayer(playerCamera.gameObject.layer);
            ToolModels.SetLayer(ToolModels.CreateHeld(ModelPrefab, m_Pivot, false, null), firstPerson);

            // A hand holds it (#3579), on the same layer: the mirror figure holds its own.
            m_Hand = new WeaponHand(playerCamera.transform, m_Pivot, HandGrip, firstPerson);

            m_Muzzle = new GameObject("Muzzle").transform;
            m_Muzzle.SetParent(m_Pivot, false);
            m_Muzzle.localPosition = MuzzleOffset;
            OnModelBuilt(m_Muzzle);
        }

        #endregion
    }
}
