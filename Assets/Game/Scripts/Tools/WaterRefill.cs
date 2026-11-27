using Interaction;
using Player;
using UnityEngine;
using UnityEngine.Localization;

namespace PoliticalShift.Tools
{
    /**
     * Where the water pistol is refilled (#3548): a water cooler (WaterCooler prefab) or any
     * other object with this component and a collider. Pressing E fills the tank up
     * (PlayerWaterGun.Refill) and the slot bar says so.
     *
     * Only offered once the pistol is bought (in its slot). With a full tank the hint says
     * so instead of the button (BlockedReason) - it doesn't vanish, so the player learns
     * where the water is before it runs out.
     */
    public class WaterRefill : Interactable
    {
        /// <summary>Key of the hint after a refill (Hud table).</summary>
        public const string RefilledHintKey = "watergun_refilled";

        [SerializeField]
        private LocalizedString m_TankFullReason = new(DefaultTable, "water_tank_full");

        private string m_TankFullReasonText = string.Empty;

        public override string BlockedReason => HasGun(LastPlayer, out PlayerWaterGun gun) && gun.Ammo.IsFull ? m_TankFullReasonText : string.Empty;

        /// <summary>The player who looked at it last (BlockedReason has no player of its own).</summary>
        private PlayerController LastPlayer { get; set; }

        #region Public Methods

        public override bool CanInteract(PlayerController player)
        {
            LastPlayer = player;
            return base.CanInteract(player) && HasGun(player, out PlayerWaterGun gun) && !gun.Ammo.IsFull;
        }

        public override void OnFocusEnter(PlayerController player)
        {
            LastPlayer = player;
        }

        /// <summary>Fills the tank of <paramref name="player"/>'s water pistol; false if there is none or it is full.</summary>
        public bool RefillFor(PlayerController player)
        {
            if (!HasGun(player, out PlayerWaterGun gun) || !gun.Refill())
            {
                return false;
            }

            if (player.TryGetComponent(out PlayerTools tools))
            {
                tools.ShowHint(RefilledHintKey);
            }

            return true;
        }

        #endregion

        #region Protected Methods

        protected override void OnInteractionStarted(PlayerController player)
        {
            RefillFor(player);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (m_TankFullReason != null && !m_TankFullReason.IsEmpty)
            {
                m_TankFullReason.StringChanged += OnTankFullReasonChanged;
            }
        }

        protected override void OnDisable()
        {
            if (m_TankFullReason != null)
            {
                m_TankFullReason.StringChanged -= OnTankFullReasonChanged;
            }

            base.OnDisable();
        }

        #endregion

        #region Unity Event Functions

        private void Reset()
        {
            // The hint (Interaction/refill_water) is set on the WaterCooler prefab.
            Button = InteractionButton.Use;
        }

        #endregion

        #region Private Methods

        /// <summary>The player owns the water pistol (it is in its slot).</summary>
        private static bool HasGun(PlayerController player, out PlayerWaterGun gun)
        {
            gun = null;
            return player != null && player.TryGetComponent(out gun) && player.TryGetComponent(out PlayerTools tools)
                   && tools.Holds(gun);
        }

        private void OnTankFullReasonChanged(string text)
        {
            m_TankFullReasonText = text ?? string.Empty;
        }

        #endregion
    }
}
