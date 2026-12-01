using System.Collections.Generic;
using Interaction;
using Player;
using PoliticalShift.Health;
using PoliticalShift.Tools;
using TimeSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.Seating
{
    /**
     * A chair to sit down on (#3503): "[E] Hinsetzen". Put it on any chair with a collider.
     *
     * Or on a bench (#3537): with a Half Length the player sits where they look along it
     * (SeatRules.BenchSpot), at least Edge Margin from its ends, and never on a stretch somebody
     * else blocks (Block, #3556 - a figure sitting there; SeatRules.FreeSpot); Both Sides (no backrest)
     * turns them to face the side they stand on, and Front Offset moves them a little
     * towards the side they face - off the wall behind a bench.
     *
     * Sitting: the player is put onto the chair (its colliders are ignored by the player's
     * CharacterController meanwhile), the view drops to sitting height, walking, tools and
     * interactions are off, looking around stays. A hint shows how to stand up: Space or
     * gamepad B (like leaving every focus moment, #3491).
     *
     * The chair no longer runs the game fast (#3521): the time lapse moved to the punch
     * clock (PunchClock), the only place that speeds the game up now. Sitting is sitting.
     *
     * Standing up - back to where the player stood - also happens on its own: whenever a
     * window of the election day opens or closes (GameManager.Schedule: polling station
     * opens, voting ends / counting starts, counting ends - wherever upgrades moved them),
     * when the player is hit or knocked out, when the day is over (end screen) and when the
     * level is left or restarted (the seat is destroyed).
     */
    public class Seat : Interactable
    {
        private const int HintSortingOrder = 50;

        [Header("Sitting")]
        [Tooltip("Where (and facing where) the player sits. Empty = on this object, facing its forward (the way the chair faces).")]
        [SerializeField]
        private Transform m_SitPoint;

        [Header("Bench (#3537)")]
        [Tooltip("Half the length of a bench along the sit point's right (m): the player sits where they look along it. 0 = a chair, one place.")]
        [SerializeField, Min(0f)]
        private float m_HalfLength;

        [Tooltip("Nearest the player sits to an end of the bench (m) - about the width of a body.")]
        [SerializeField, Min(0f)]
        private float m_EdgeMargin = 0.35f;

        [Tooltip("No backrest: the player sits facing the side they stand on, else always the sit point's forward.")]
        [SerializeField]
        private bool m_BothSides;

        [Tooltip("How far (m) the player sits from the sit point towards the side they face - off a wall behind the bench.")]
        [SerializeField, Min(0f)]
        private float m_FrontOffset;

        [Header("Figures (#3611)")]
        [Tooltip("Height (m) of the surface one sits on, above the sit point. 0 = not measured: no figure sits here.")]
        [SerializeField, Min(0f)]
        private float m_SeatHeight;

        [Tooltip("How far (m) behind the sit point the front of the backrest is - a figure sits with its back against it. 0 = no backrest.")]
        [SerializeField, Min(0f)]
        private float m_BackrestDistance;

        [Header("View")]
        [Tooltip("How far (m) the view drops while sitting.")]
        [SerializeField, Min(0f)]
        private float m_ViewDrop = 0.45f;

        [Tooltip("Seconds the view takes to drop and rise (real time).")]
        [SerializeField, Min(0f)]
        private float m_ViewSeconds = 0.3f;

        [SerializeField]
        private LocalizedString m_SitPrompt = new(DefaultTable, "sit_down");

        [SerializeField]
        private LocalizedString m_HintKeyboard = new(DefaultTable, "sit_stand_up");

        [SerializeField]
        private LocalizedString m_HintGamepad = new(DefaultTable, "sit_stand_up_pad");

        private PlayerController m_Player;
        private PlayerHealth m_Health;
        private Collider[] m_Colliders = new Collider[0];
        private CharacterController m_PlayerCollider;
        private Vector3 m_StandPosition;
        private float m_StandYaw;
        private bool m_MovementDisabledBefore;
        private bool m_InteractionDisabledBefore;
        private Transform m_View;
        private Vector3 m_ViewHome;
        private float m_ViewAmount;
        private float m_ViewTarget;
        private readonly List<ScheduledWindow> m_Windows = new();

        private Canvas m_HintCanvas;
        private Text m_HintText;
        private string m_HintKeyboardText = string.Empty;
        private string m_HintGamepadText = string.Empty;

        /// <summary>The seat the player sits on right now, null if standing.</summary>
        public static Seat Occupied { get; private set; }

        public bool IsOccupied => m_Player != null;

        #region Unity Event Functions

        private void Awake()
        {
            SetPrompt(m_SitPrompt);
            m_Colliders = GetComponentsInChildren<Collider>(true);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            m_HintKeyboard.StringChanged += OnHintKeyboardChanged;
            m_HintGamepad.StringChanged += OnHintGamepadChanged;
        }

        protected override void OnDisable()
        {
            m_HintKeyboard.StringChanged -= OnHintKeyboardChanged;
            m_HintGamepad.StringChanged -= OnHintGamepadChanged;
            if (IsOccupied)
            {
                StandUp(false);
            }

            base.OnDisable();
        }

        private void OnDestroy()
        {
            if (m_HintCanvas != null)
            {
                Destroy(m_HintCanvas.gameObject);
            }
        }

        private void Update()
        {
            UpdateView();
            if (!IsOccupied)
            {
                return;
            }

            if (m_Player == null)
            {
                StandUp(false);
                return;
            }

            GameManager manager = GameManager.Instance;
            bool paused = manager != null && manager.IsPaused;
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            bool space = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
            bool padB = gamepad != null && gamepad.buttonEast.wasPressedThisFrame;
            if (SeatRules.StandUpPressed(space, padB, paused))
            {
                StandUp(true);
                return;
            }

            UpdateHint(paused);
        }

        #endregion

        #region Interactable

        public override bool CanInteract(PlayerController player)
        {
            GameManager manager = GameManager.Instance;
            bool knockedOut = player != null && player.TryGetComponent(out PlayerHealth health) && health.IsKnockedOut;
            bool paused = manager != null && manager.IsPaused;
            return base.CanInteract(player) && player != null
                   && SeatRules.CanSitDown(Occupied != null || !HasFreeSpot, knockedOut, paused, player.InputEnabled);
        }

        /// <summary>
        /// Somebody else sits here (#3556, e.g. a figure on a bench): <paramref name="who"/> takes
        /// the stretch <paramref name="halfWidth"/> m to each side of where it sits, along the
        /// bench - the player is never put there. On a chair it takes the whole chair.
        /// </summary>
        public void Block(Transform who, float halfWidth)
        {
            if (who == null)
            {
                return;
            }

            m_Blockers[who] = Mathf.Max(0f, halfWidth);
        }

        /// <summary>Height (m) of the surface one sits on above the sit point (#3611); 0 = no figure sits here.</summary>
        public float SeatHeight => m_SeatHeight;

        /// <summary>How far (m) behind the sit point the backrest is (#3611); 0 = none.</summary>
        public float BackrestDistance => m_BackrestDistance;

        /// <summary>
        /// Where a figure <paramref name="bodyRadius"/> m round, coming from <paramref name="near"/>,
        /// sits on this seat (#3611): the point of the surface right under its hips - on a bench
        /// the stretch along it nearest to where it stands, its back against the backrest - and
        /// the way it faces. False if the seat's surface is not known (SeatHeight 0): then it
        /// doesn't sit.
        /// </summary>
        public bool SitterSpot(Vector3 near, float bodyRadius, out Vector3 hips, out Quaternion facing)
        {
            Transform point = m_SitPoint != null ? m_SitPoint : transform;
            hips = point.position;
            facing = Quaternion.LookRotation(Flat(point.forward), Vector3.up);
            if (!SeatRules.TakesSitters(m_SeatHeight))
            {
                return false;
            }

            Vector3 local = point.InverseTransformPoint(near);

            // Not at the very end (#3611): its body would hide the seat there, over the side panel.
            float limit = SeatRules.SitterReach(m_HalfLength, m_EdgeMargin, bodyRadius);
            float along = m_HalfLength > 0f ? Mathf.Clamp(local.x, -limit, limit) : 0f;
            float side = SeatRules.FacesBack(m_BothSides, local.z) ? -1f : 1f;
            float inset = SeatRules.SitterInset(side > 0f ? m_BackrestDistance : 0f, bodyRadius, m_FrontOffset);
            hips = point.TransformPoint(new Vector3(along, 0f, side * inset));
            hips.y = point.position.y + m_SeatHeight;
            facing = Quaternion.LookRotation(Flat(point.forward * side), Vector3.up);
            return true;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        /// <summary>The stretch of <paramref name="who"/> is free again.</summary>
        public void Unblock(Transform who)
        {
            if (who != null)
            {
                m_Blockers.Remove(who);
            }
        }

        /// <summary>Somebody (not the player) blocks a part of this seat.</summary>
        public bool IsBlocked => BlockedStretches().Count > 0;

        /// <summary>There is room left to sit: a chair nobody blocks, or a bench with a free stretch.</summary>
        public bool HasFreeSpot
        {
            get
            {
                List<Vector2> blocked = BlockedStretches();
                if (blocked.Count == 0)
                {
                    return true;
                }

                return m_HalfLength > 0f && SeatRules.FreeSpot(0f, Mathf.Max(0f, m_HalfLength - m_EdgeMargin), blocked, out _);
            }
        }

        private readonly Dictionary<Transform, float> m_Blockers = new();
        private readonly List<Vector2> m_Blocked = new();

        /// <summary>The blocked stretches along the bench (sit point's x): (middle, half width).</summary>
        private List<Vector2> BlockedStretches()
        {
            m_Blocked.Clear();
            Transform point = m_SitPoint != null ? m_SitPoint : transform;
            foreach (KeyValuePair<Transform, float> blocker in m_Blockers)
            {
                if (blocker.Key != null)
                {
                    m_Blocked.Add(new Vector2(point.InverseTransformPoint(blocker.Key.position).x, blocker.Value));
                }
            }

            return m_Blocked;
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            SitDown(player);
        }

        #endregion

        #region Public Methods

        /// <summary>Puts <paramref name="player"/> onto this seat and speeds the game up.</summary>
        public void SitDown(PlayerController player)
        {
            if (player == null || IsOccupied || Occupied != null)
            {
                return;
            }

            m_Player = player;
            Occupied = this;

            m_StandPosition = player.transform.position;
            m_StandYaw = player.transform.eulerAngles.y;
            m_MovementDisabledBefore = player.MovementDisabled;
            m_InteractionDisabledBefore = player.InteractionDisabled;

            player.Interactor?.CancelInteraction();
            player.MovementDisabled = true;
            player.InteractionDisabled = true;
            if (player.TryGetComponent(out PlayerTools tools))
            {
                tools.Slots.PutAway();
                tools.Blocked = true;
            }

            // Onto the chair: its colliders must not push the player's capsule off it.
            m_PlayerCollider = player.GetComponent<CharacterController>();
            SetIgnoreChair(true);
            PlaceFor(player, out Vector3 seat, out float yaw);
            seat.y = m_StandPosition.y;
            player.Movement.Teleport(seat, yaw);

            m_View = player.Camera != null ? player.Camera.transform : null;
            if (m_View != null && m_ViewAmount <= 0f)
            {
                m_ViewHome = m_View.localPosition;
            }

            m_ViewTarget = 1f;

            Subscribe(true);
            ShowHint(true);
        }

        /// <summary>
        /// Back onto the feet where the player stood. <paramref name="smooth"/>: the view rises
        /// over ViewSeconds (standing up on purpose); else at once (hit, knock-out, end of the
        /// day), so nothing else moving the view has to share it.
        /// </summary>
        public void StandUp(bool smooth)
        {
            if (!IsOccupied && Occupied != this)
            {
                return;
            }

            PlayerController player = m_Player;
            Subscribe(false);
            m_Player = null;
            if (Occupied == this)
            {
                Occupied = null;
            }

            ShowHint(false);
            m_ViewTarget = 0f;
            if (!smooth)
            {
                m_ViewAmount = 0f;
                ApplyView();
            }

            if (player == null)
            {
                SetIgnoreChair(false);
                return;
            }

            player.Movement.Teleport(m_StandPosition, player.transform.eulerAngles.y);
            SetIgnoreChair(false);
            player.MovementDisabled = m_MovementDisabledBefore;
            player.InteractionDisabled = m_InteractionDisabledBefore;
            if (player.TryGetComponent(out PlayerTools tools))
            {
                tools.Blocked = false;
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Where and facing where the player sits: on a chair its sit point; on a bench the spot
        /// along it the player looks at, facing the side they stand on if it has no backrest.
        /// </summary>
        private void PlaceFor(PlayerController player, out Vector3 seat, out float yaw)
        {
            Transform point = m_SitPoint != null ? m_SitPoint : transform;
            seat = point.position;
            yaw = point.eulerAngles.y;
            Vector3 facing = point.forward;

            if (m_HalfLength > 0f)
            {
                Transform eye = player.Camera != null ? player.Camera.transform : player.transform;
                Vector3 origin = point.InverseTransformPoint(eye.position);
                Vector3 direction = point.InverseTransformDirection(eye.forward);
                float along = SeatRules.BenchSpot(new Vector2(origin.x, origin.z), new Vector2(direction.x, direction.z), m_HalfLength, m_EdgeMargin);
                // Away from whoever else sits on the bench (#3556).
                SeatRules.FreeSpot(along, Mathf.Max(0f, m_HalfLength - m_EdgeMargin), BlockedStretches(), out along);
                seat = point.TransformPoint(new Vector3(along, 0f, 0f));
            }

            float front = Vector3.Dot(player.transform.position - point.position, point.forward);
            if (SeatRules.FacesBack(m_BothSides, front))
            {
                yaw += 180f;
                facing = -facing;
            }

            facing.y = 0f;
            seat += facing.normalized * m_FrontOffset;
        }

        private void SetIgnoreChair(bool ignore)
        {
            if (m_PlayerCollider == null)
            {
                return;
            }

            foreach (Collider chairCollider in m_Colliders)
            {
                if (chairCollider != null && chairCollider != m_PlayerCollider)
                {
                    Physics.IgnoreCollision(m_PlayerCollider, chairCollider, ignore);
                }
            }
        }

        /// <summary>Stands up on every shift change, hit, knock-out and the end of the day.</summary>
        private void Subscribe(bool on)
        {
            GameManager manager = GameManager.Instance;
            if (on)
            {
                m_Windows.Clear();
                if (manager != null)
                {
                    m_Windows.Add(manager.Schedule.Voting);
                    m_Windows.Add(manager.Schedule.Counting);
                    manager.Clock.Finished += OnForcedStandUp;
                }

                foreach (ScheduledWindow window in m_Windows)
                {
                    window.Opened += OnWindowChanged;
                    window.Closed += OnWindowChanged;
                }

                m_Health = m_Player != null ? m_Player.GetComponent<PlayerHealth>() : null;
                if (m_Health != null)
                {
                    m_Health.Hit += OnHit;
                    m_Health.KnockedOut += OnForcedStandUp;
                }

                return;
            }

            foreach (ScheduledWindow window in m_Windows)
            {
                if (window != null)
                {
                    window.Opened -= OnWindowChanged;
                    window.Closed -= OnWindowChanged;
                }
            }

            m_Windows.Clear();
            if (manager != null && manager.Clock != null)
            {
                manager.Clock.Finished -= OnForcedStandUp;
            }

            if (m_Health != null)
            {
                m_Health.Hit -= OnHit;
                m_Health.KnockedOut -= OnForcedStandUp;
                m_Health = null;
            }
        }

        private void OnWindowChanged(ScheduledWindow window)
        {
            StandUp(false);
        }

        private void OnHit(int hits)
        {
            StandUp(false);
        }

        private void OnForcedStandUp()
        {
            StandUp(false);
        }

        private void UpdateView()
        {
            if (m_View == null || Mathf.Approximately(m_ViewAmount, m_ViewTarget))
            {
                return;
            }

            float step = m_ViewSeconds > 0f ? Time.unscaledDeltaTime / m_ViewSeconds : 1f;
            m_ViewAmount = Mathf.MoveTowards(m_ViewAmount, m_ViewTarget, step);
            ApplyView();
        }

        private void ApplyView()
        {
            if (m_View == null)
            {
                return;
            }

            float eased = m_ViewAmount * m_ViewAmount * (3f - 2f * m_ViewAmount);
            m_View.localPosition = m_ViewHome + Vector3.down * (m_ViewDrop * eased);
        }

        private void OnHintKeyboardChanged(string value)
        {
            m_HintKeyboardText = value ?? string.Empty;
        }

        private void OnHintGamepadChanged(string value)
        {
            m_HintGamepadText = value ?? string.Empty;
        }

        private void ShowHint(bool show)
        {
            if (show && m_HintCanvas == null)
            {
                BuildHint();
            }

            if (m_HintCanvas != null)
            {
                m_HintCanvas.enabled = show;
            }

            if (show)
            {
                UpdateHint(false);
            }
        }

        private void UpdateHint(bool paused)
        {
            if (m_HintCanvas == null || m_Player == null)
            {
                return;
            }

            m_HintCanvas.enabled = !paused;
            bool gamepad = m_Player.LastUsedDevice is Gamepad;
            m_HintText.text = SeatRules.HintText(gamepad ? m_HintGamepadText : m_HintKeyboardText);
        }

        private void BuildHint()
        {
            var canvasObject = new GameObject("Seat Hint", typeof(Canvas));
            m_HintCanvas = canvasObject.GetComponent<Canvas>();
            m_HintCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_HintCanvas.sortingOrder = HintSortingOrder;
            UiScaling.UiScale.Apply(m_HintCanvas);

            var box = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(canvasObject.transform, false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0f, 110f);
            box.sizeDelta = new Vector2(560f, 64f);
            var background = box.GetComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.6f);
            background.raycastTarget = false;

            m_HintText = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            RectTransform text = m_HintText.rectTransform;
            text.SetParent(box, false);
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(16f, 6f);
            text.offsetMax = new Vector2(-16f, -6f);

            PoliticalShift.Hud.HudSettings hud = GameManager.Instance != null ? GameManager.Instance.HudSettings : null;
            m_HintText.font = hud != null && hud.Font != null ? hud.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_HintText.fontSize = 30;
            m_HintText.color = Color.white;
            m_HintText.alignment = TextAnchor.MiddleCenter;
            m_HintText.horizontalOverflow = HorizontalWrapMode.Overflow;
            m_HintText.raycastTarget = false;
            m_HintCanvas.enabled = false;
        }

        #endregion
    }
}
