using Interaction;
using Player;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * Base of the stations in the counting room (delivery platforms, counting table,
     * collection bin): used with E, only during the counting night, with a hint
     * built from the string table "Hud" (CountingCentre.Texts) every frame, since it
     * depends on what the player carries. Prompt is what pressing does; Reason (not empty)
     * keeps the station in view but tells why nothing happens.
     */
    public abstract class CountingStation : Interactable
    {
        [Tooltip("#3691: the yellow arrow over the station (a HintArrow), shown while the station is where the player has to go next (ShowsArrow). Empty = no arrow.")]
        [SerializeField]
        private GameObject m_Arrow;

        protected static CountingCentre Centre => CountingCentre.Instance;

        /// <summary>The arrow is up (for tests and probes).</summary>
        public bool ArrowShown => m_Arrow != null && m_Arrow.activeSelf;

        /// <summary>The text of <paramref name="key"/> from the "Hud" table; empty while it loads.</summary>
        protected static string T(string key, params object[] args)
        {
            return Centre != null ? Centre.Texts.Get(key, args) : string.Empty;
        }

        protected static UrnCarrier CarrierOf(PlayerController player) => UrnCarrier.For(player);

        protected static PlayerController LocalPlayer => GameManager.Instance != null ? GameManager.Instance.Player : null;

        /// <summary>Night only - by day the counting room is closed anyway.</summary>
        protected static bool IsNight => Centre != null && Centre.IsNight && GameManager.Instance != null && !GameManager.Instance.IsElectionOver;

        public override string Prompt => IsNight ? ActionText(CarrierOf(LocalPlayer)) : string.Empty;

        public override string BlockedReason => IsNight ? ReasonText(CarrierOf(LocalPlayer)) : string.Empty;

        public override bool CanInteract(PlayerController player)
        {
            return base.CanInteract(player) && IsNight && CanUse(CarrierOf(player));
        }

        protected virtual void Reset()
        {
            Button = InteractionButton.Use;
        }

        /// <summary>The arrow follows ShowsArrow, at night only - by day there is nowhere to go here.</summary>
        protected virtual void Update()
        {
            if (m_Arrow == null)
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            bool show = IsNight && !manager.IsPaused && ShowsArrow(CarrierOf(LocalPlayer));
            if (m_Arrow.activeSelf != show)
            {
                m_Arrow.SetActive(show);
            }
        }

        /// <summary>This station is where the player has to go next (#3691): its arrow shows. None by default.</summary>
        protected virtual bool ShowsArrow(UrnCarrier carrier) => false;

        /// <summary>Pressing E does something now.</summary>
        protected abstract bool CanUse(UrnCarrier carrier);

        /// <summary>What pressing E does, e.g. "Take ballot box 3".</summary>
        protected abstract string ActionText(UrnCarrier carrier);

        /// <summary>Why nothing happens (shown while CanUse is false); empty hides the station.</summary>
        protected virtual string ReasonText(UrnCarrier carrier) => string.Empty;

        public static void Place(GameObject view, Transform parent, Vector3 localPosition)
        {
            if (view == null)
            {
                return;
            }

            view.transform.SetParent(parent, false);
            view.transform.localPosition = localPosition;
            view.transform.localRotation = Quaternion.identity;
            view.transform.localScale = Vector3.one;
            foreach (Renderer r in view.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }
    }
}
