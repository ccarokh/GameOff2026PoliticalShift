using Interaction;
using UnityEngine;

namespace Player
{
    /**
     * Finds the interactable the player is looking at and runs the interaction with
     * it. Casts a ray from the camera through the middle of the screen; the first
     * thing it hits within reach counts - an interactable behind a wall can't be used.
     *
     * Each interactable picks its own button. Pressing it starts the interaction,
     * every frame it stays down is a hold update, releasing it ends the interaction.
     * Looking away (unless the object keeps the interaction while held), blocked
     * input or the object turning unusable cancel it.
     *
     * The usable object looked at is brightened (InteractionHighlight); a blocked
     * one only shows its reason. The crosshair is up whenever the player can look
     * around, i.e. not in focus mode, during a fade or with a free cursor.
     *
     * Driven by PlayerController (which owns the input); shows hint and crosshair
     * through an InteractionPrompt instance it spawns from the assigned prefab.
     */
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField]
        private Transform m_RayOrigin;

        [SerializeField, Min(0.1f)]
        private float m_Range = 2.5f;

        [SerializeField]
        private LayerMask m_LayerMask = ~0;

        [SerializeField]
        private InteractionPrompt m_PromptPrefab;

        /// <summary>Factor on the material colors of the object looked at; 1 = no highlight.</summary>
        [SerializeField, Min(1f)]
        private float m_HighlightBrightness = InteractionHighlight.DefaultBrightness;

        private readonly RaycastHit[] m_Hits = new RaycastHit[16];

        private PlayerController m_Player;
        private InteractionPrompt m_Prompt;
        private string m_ShownPrompt;

        private readonly InteractionHighlight m_Highlight = new();

        private float m_HoldStartTime;

        /// <summary>The interactable currently looked at, null if none.</summary>
        public Interactable Current { get; private set; }

        /// <summary>The interactable whose button is currently held, null if none.</summary>
        public Interactable Active { get; private set; }

        /// <summary>
        /// The hint for the object in view as one line ("[E] Punch in"), or its blocked reason
        /// without a key; empty while there is nothing to show. The overlay writes exactly this -
        /// an object that shows the hint itself (Interactable.ShowsOwnPrompt) reads it from here.
        /// </summary>
        public string CurrentPrompt { get; private set; } = string.Empty;

        /// <summary>
        /// Whether the overlay writes the hint (on by default). Off, it only shows the crosshair -
        /// for a game that puts every hint into a display of its own and reads CurrentPrompt
        /// (Political Shift: the yellow box of its ShiftHud, #3627).
        /// </summary>
        public bool ShowsPromptLabel { get; set; } = true;

        #region Unity Event Functions

        private void Awake()
        {
            m_Player = GetComponent<PlayerController>();

            if (m_PromptPrefab != null)
            {
                // A root object on purpose, like the fade overlay: an overlay canvas below
                // the (rotating) player would rotate with it.
                m_Prompt = Instantiate(m_PromptPrefab);
                m_Prompt.name = m_PromptPrefab.name;
                m_Prompt.Hide();
            }
        }

        private void OnDisable()
        {
            CancelInteraction();
            SetCurrent(null);
            UpdateHighlight();
            UpdatePrompt();

            if (m_Prompt != null)
            {
                m_Prompt.SetCrosshairVisible(false);
            }
        }

        private void OnDestroy()
        {
            if (m_Prompt != null)
            {
                Destroy(m_Prompt.gameObject);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// One frame of interaction. Called by the PlayerController; with
        /// canInteract = false (input blocked, e.g. during a fade) a running
        /// interaction is canceled, nothing is focused and the hint is hidden.
        /// </summary>
        public void UpdateInteraction(bool canInteract)
        {
            Interactable target = canInteract ? FindTarget() : null;

            UpdateActive(canInteract, target);

            // An interaction that keeps going while held stays the focus, wherever the
            // player looks - its hint stays up too.
            SetCurrent(Active != null ? Active : target);

            if (Active == null && Current != null && m_Player.WasButtonPressedThisFrame(Current.Button))
            {
                if (Current.StartInteraction(m_Player))
                {
                    Active = Current;
                    m_HoldStartTime = Time.time;
                    // The press may have changed the object (single use, new prompt text).
                    m_ShownPrompt = null;
                }
            }

            UpdateHighlight();
            UpdatePrompt();

            if (m_Prompt != null)
            {
                m_Prompt.SetCrosshairVisible(canInteract);
            }
        }

        /// <summary>Breaks off the running interaction, e.g. when a cutscene takes over.</summary>
        public void CancelInteraction()
        {
            EndActive(true);
        }

        #endregion

        #region Private Methods

        private void UpdateActive(bool canInteract, Interactable target)
        {
            if (Active == null)
            {
                return;
            }

            // Destroyed, switched off or made unusable during the interaction.
            if (!canInteract || !Active.isActiveAndEnabled)
            {
                EndActive(true);
                return;
            }

            if (!m_Player.IsButtonPressed(Active.Button))
            {
                EndActive(false);
                return;
            }

            if (!Active.KeepWhileHeld && target != Active)
            {
                EndActive(true);
                return;
            }

            Active.HoldInteraction(m_Player, Time.time - m_HoldStartTime);
        }

        private void EndActive(bool canceled)
        {
            if (Active == null)
            {
                return;
            }

            Interactable ended = Active;
            Active = null;
            ended.EndInteraction(m_Player, canceled);
            m_ShownPrompt = null;
        }

        private Interactable FindTarget()
        {
            if (m_RayOrigin == null)
            {
                return null;
            }

            int count = Physics.RaycastNonAlloc(m_RayOrigin.position, m_RayOrigin.forward, m_Hits, m_Range, m_LayerMask, QueryTriggerInteraction.Collide);

            // RaycastNonAlloc doesn't sort, so walk the hits nearest first.
            System.Array.Sort(m_Hits, 0, count, RaycastHitDistanceComparer.Instance);

            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = m_Hits[i].collider;

                // The player's own colliders.
                if (hitCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                Interactable interactable = hitCollider.GetComponentInParent<Interactable>();
                if (interactable != null && interactable.AcceptsCollider(hitCollider))
                {
                    // The running interaction stays valid even though single use already
                    // switched the object off on the press. A blocked object with a reason
                    // stays targetable so its hint can tell the player why.
                    return interactable == Active || interactable.CanInteract(m_Player) || IsBlockedWithReason(interactable) ? interactable : null;
                }

                // Plain triggers (room volumes, ...) don't block the view; anything solid does.
                if (!hitCollider.isTrigger)
                {
                    return null;
                }
            }

            return null;
        }

        private void SetCurrent(Interactable target)
        {
            if (target == Current)
            {
                return;
            }

            if (Current != null)
            {
                Current.OnFocusExit(m_Player);
            }

            Current = target;
            m_ShownPrompt = null;

            if (Current != null)
            {
                Current.OnFocusEnter(m_Player);
            }
        }

        /// <summary>
        /// Highlights Current while it can be used; checked every frame, so an object
        /// that becomes unusable (blocked) while looked at loses its highlight.
        /// </summary>
        private void UpdateHighlight()
        {
            Interactable usable = IsCurrentUsable() ? Current : null;
            if (usable == m_Highlight.Target)
            {
                return;
            }

            m_Highlight.Clear();
            if (usable != null)
            {
                m_Highlight.Brightness = m_HighlightBrightness;
                m_Highlight.Apply(usable, true);
            }
        }

        private void UpdatePrompt()
        {
            bool usable = IsCurrentUsable();
            bool blocked = !usable && Current != null && IsBlockedWithReason(Current);
            if (!usable && !blocked)
            {
                CurrentPrompt = string.Empty;
                HidePrompt();
                return;
            }

            // Key and text are read every frame: the device can change (keyboard ->
            // gamepad) and the object can change its text (state, hold progress).
            // A blocked object shows only its reason - there is no button to press.
            string key = blocked ? string.Empty : m_Player.GetButtonLabel(Current.Button);
            string text = blocked ? Current.BlockedReason : Current.Prompt;
            CurrentPrompt = Compose(key, text);

            // The object writes the line itself (its own display, a panel of the HUD): the
            // overlay would only lie on top of it.
            if (m_Prompt == null || Current.ShowsOwnPrompt || !ShowsPromptLabel)
            {
                HidePrompt();
                return;
            }

            string combined = key + "\n" + text;
            if (combined != m_ShownPrompt)
            {
                m_Prompt.Show(key, text);
                m_ShownPrompt = combined;
            }
        }

        /// <summary>Puts key and text together the way the overlay writes them: "[E] Use".</summary>
        private string Compose(string key, string text)
        {
            text ??= string.Empty;
            if (m_Prompt != null)
            {
                return m_Prompt.Compose(key, text);
            }

            return string.IsNullOrEmpty(key) ? text : "[" + key + "] " + text;
        }

        private void HidePrompt()
        {
            if (m_Prompt != null && (m_ShownPrompt != null || m_Prompt.IsShown))
            {
                m_Prompt.Hide();
                m_ShownPrompt = null;
            }
        }

        private bool IsCurrentUsable()
        {
            return Current != null && (Current == Active || Current.CanInteract(m_Player));
        }

        private bool IsBlockedWithReason(Interactable interactable)
        {
            return interactable.isActiveAndEnabled && !interactable.CanInteract(m_Player) && !string.IsNullOrEmpty(interactable.BlockedReason);
        }

        private sealed class RaycastHitDistanceComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly RaycastHitDistanceComparer Instance = new();

            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        #endregion
    }
}
