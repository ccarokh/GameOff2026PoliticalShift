using System;
using Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;

namespace Interaction
{
    /**
     * Something in the world the player can use: look at it within reach and press
     * its button. Needs a collider on this object or one of its children - trigger
     * colliders work as well.
     *
     * The object decides how it is used:
     * - Button: which button (Use = E, Interact = left mouse, Grab = right mouse), see InteractionButton.
     * - What pressing, holding and releasing do. An interaction starts with the press,
     *   gets an update every frame while the button stays down, and ends on release -
     *   or is canceled when the player looks away (unless Keep While Held is on), the
     *   input gets blocked (e.g. a fade) or the object becomes unusable.
     *
     * The hint text is a LocalizedString (pick table and entry in the inspector) and
     * follows language changes on its own.
     *
     * Simple objects need no code: On Interact (press) and On Release in the
     * inspector cover "press once" (a computer) and "do something while held".
     * Anything more - hold for two seconds, drag, carry - derives from this class
     * and overrides OnInteractionStarted / OnInteractionHeld / OnInteractionEnded.
     */
    public class Interactable : MonoBehaviour
    {
        /// <summary>Table of the default hint - shared by all interaction texts.</summary>
        public const string DefaultTable = "Interaction";

        /// <summary>
        /// The action shown in the hint, e.g. "Computer benutzen" -> "[E] Computer benutzen".
        /// Defaults to the generic "Benutzen" / "Use" entry.
        /// </summary>
        [SerializeField]
        private LocalizedString m_Prompt = new(DefaultTable, "use");

        [SerializeField]
        private InteractionButton m_Button = InteractionButton.Use;

        [SerializeField]
        private bool m_IsInteractable = true;

        /// <summary>
        /// Only these colliders trigger the interaction (e.g. just the table of a booth,
        /// not its walls). Empty = every collider of the object and its children counts.
        /// Colliders of the object that are not listed block the view like any wall.
        /// </summary>
        [SerializeField]
        private Collider[] m_InteractionColliders = new Collider[0];

        /// <summary>
        /// These renderers light up while the player looks at the object (see
        /// InteractionHighlight). Empty = every renderer of the object and its children,
        /// except those that already use a property block (e.g. driven by a mini game).
        /// </summary>
        [SerializeField]
        private Renderer[] m_HighlightRenderers = new Renderer[0];

        /// <summary>Switches itself off after the first use (on the press).</summary>
        [SerializeField]
        private bool m_SingleUse = false;

        /// <summary>
        /// While the button is held the interaction continues even when the player
        /// looks away or walks out of reach - for things that are carried or dragged.
        /// </summary>
        [SerializeField]
        private bool m_KeepWhileHeld = false;

        /// <summary>The button was pressed while looking at the object.</summary>
        [SerializeField]
        private UnityEvent<PlayerController> m_OnInteract = new();

        /// <summary>The interaction ended - button released, or canceled.</summary>
        [SerializeField]
        private UnityEvent<PlayerController> m_OnRelease = new();

        /// <summary>The current translation of m_Prompt, updated by the localization system.</summary>
        private string m_PromptText = string.Empty;

        /// <summary>Raised on the press, for code listeners.</summary>
        public event Action<Interactable, PlayerController> Interacted;

        /// <summary>Raised when the interaction ends; the bool is true if it was canceled.</summary>
        public event Action<Interactable, PlayerController, bool> Released;

        /// <summary>Whether the player can currently use this - false hides the hint and cancels a running interaction.</summary>
        public bool IsInteractable
        {
            get => m_IsInteractable;
            set => m_IsInteractable = value;
        }

        public InteractionButton Button
        {
            get => m_Button;
            set => m_Button = value;
        }

        public bool KeepWhileHeld => m_KeepWhileHeld;

        /// <summary>The renderers to highlight; empty = pick them automatically.</summary>
        public Renderer[] HighlightRenderers => m_HighlightRenderers;

        /// <summary>
        /// The text of the hint in the current language, read every frame - override it
        /// for text that depends on state ("Öffnen" / "Schließen") or shows hold
        /// progress (ideally built from LocalizedStrings as well). Empty while the
        /// table is still loading.
        /// </summary>
        public virtual string Prompt => m_PromptText;

        /// <summary>
        /// Why the object can't be used right now, e.g. "Erst umziehen". Not empty
        /// while CanInteract is false keeps the object targetable: the hint shows
        /// this reason without a button, and pressing the button does nothing.
        /// Empty (the default) hides the object as usual while it can't be used.
        /// </summary>
        public virtual string BlockedReason => string.Empty;

        /// <summary>
        /// The object writes its hint itself, somewhere of its own: a display on it, a panel of
        /// the HUD. The overlay then keeps the crosshair and stays quiet, so the two never lie
        /// on top of each other - the text is still read from <see cref="Prompt"/> and
        /// <see cref="BlockedReason"/> as usual (PlayerInteractor.CurrentPrompt).
        /// </summary>
        public virtual bool ShowsOwnPrompt => false;

        /// <summary>Switches the hint to another localized text, e.g. after the object changed state.</summary>
        public void SetPrompt(LocalizedString prompt)
        {
            if (isActiveAndEnabled && m_Prompt != null)
            {
                m_Prompt.StringChanged -= OnPromptChanged;
            }

            m_Prompt = prompt;
            m_PromptText = string.Empty;

            if (isActiveAndEnabled && m_Prompt != null && !m_Prompt.IsEmpty)
            {
                m_Prompt.StringChanged += OnPromptChanged;
            }
        }

        /// <summary>The player currently interacting with this object, null if none.</summary>
        public PlayerController ActivePlayer { get; private set; }

        public bool IsBeingInteractedWith => ActivePlayer != null;

        #region Public Methods

        /// <summary>Whether looking at this collider (one of the object's own) counts as looking at the object.</summary>
        public bool AcceptsCollider(Collider hitCollider)
        {
            if (m_InteractionColliders == null || m_InteractionColliders.Length == 0)
            {
                return true;
            }

            return System.Array.IndexOf(m_InteractionColliders, hitCollider) >= 0;
        }

        public virtual bool CanInteract(PlayerController player)
        {
            return isActiveAndEnabled && m_IsInteractable;
        }

        /// <summary>Start of an interaction - called by the PlayerInteractor on the press.</summary>
        public bool StartInteraction(PlayerController player)
        {
            if (ActivePlayer != null || !CanInteract(player))
            {
                return false;
            }

            // Set before the callbacks, so single use / CanInteract changes made in them
            // don't hide the object from its own interaction.
            ActivePlayer = player;

            if (m_SingleUse)
            {
                m_IsInteractable = false;
            }

            OnInteractionStarted(player);
            m_OnInteract.Invoke(player);
            Interacted?.Invoke(this, player);
            return true;
        }

        /// <summary>Called every frame while the button stays down.</summary>
        public void HoldInteraction(PlayerController player, float heldTime)
        {
            if (ActivePlayer == player)
            {
                OnInteractionHeld(player, heldTime);
            }
        }

        /// <summary>End of an interaction: released (canceled = false) or broken off (canceled = true).</summary>
        public void EndInteraction(PlayerController player, bool canceled)
        {
            if (ActivePlayer != player)
            {
                return;
            }

            ActivePlayer = null;
            OnInteractionEnded(player, canceled);
            m_OnRelease.Invoke(player);
            Released?.Invoke(this, player, canceled);
        }

        /// <summary>Uses the object once from code (e.g. a scripted sequence): press and immediate release.</summary>
        public void Interact(PlayerController player)
        {
            if (StartInteraction(player))
            {
                EndInteraction(player, false);
            }
        }

        /// <summary>The player started looking at this object (within reach).</summary>
        public virtual void OnFocusEnter(PlayerController player) { }

        /// <summary>The player stopped looking at this object, or it became unusable.</summary>
        public virtual void OnFocusExit(PlayerController player) { }

        #endregion

        #region Protected Methods

        /// <summary>The button was pressed. Runs before the On Interact event.</summary>
        protected virtual void OnInteractionStarted(PlayerController player) { }

        /// <summary>Every frame while the button is held, with the seconds since the press.</summary>
        protected virtual void OnInteractionHeld(PlayerController player, float heldTime) { }

        /// <summary>Released or canceled. Runs before the On Release event.</summary>
        protected virtual void OnInteractionEnded(PlayerController player, bool canceled) { }

        #endregion

        #region Unity Event Functions

        protected virtual void OnEnable()
        {
            // Subscribing loads the text (async) and keeps it updated on language changes.
            if (m_Prompt != null && !m_Prompt.IsEmpty)
            {
                m_Prompt.StringChanged += OnPromptChanged;
            }
        }

        protected virtual void OnDisable()
        {
            if (m_Prompt != null)
            {
                m_Prompt.StringChanged -= OnPromptChanged;
            }

            if (ActivePlayer != null)
            {
                EndInteraction(ActivePlayer, true);
            }
        }

        #endregion

        #region Private Methods

        private void OnPromptChanged(string value)
        {
            m_PromptText = value ?? string.Empty;
        }

        #endregion
    }
}
