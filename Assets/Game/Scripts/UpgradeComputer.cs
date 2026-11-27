using System.Collections;
using Interaction;
using Player;
using PoliticalShift.Shop;
using UnityEngine;

/**
 * The computer the player buys upgrades and objects at. Used with E
 * (InteractionButton.Use): the camera moves to the monitor like at a voting booth
 * (the player stops, the cursor is free), the shop menu (ShopScreen) opens on the
 * screen, and Space / gamepad B or the back button closes it again - the camera
 * goes back.
 *
 * What is sold comes from the catalog asset (ShopCatalog); buying goes through the
 * GameManager's shop and wallet.
 */
public class UpgradeComputer : Interactable
{
    [Header("Shop")]
    [SerializeField]
    private ShopCatalog m_Catalog;

    [SerializeField]
    private ShopScreen m_Screen;

    /// <summary>Where the camera goes while the shop is open - in front of the monitor.</summary>
    [SerializeField]
    private Transform m_ViewPoint;

    [SerializeField]
    private float m_FieldOfView = 40f;

    [SerializeField]
    private float m_CameraTransitionDuration = 0.6f;

    private PlayerController m_Player;
    private bool m_Closed;

    /// <summary>The player is at the computer (from E until the camera is back).</summary>
    public bool IsInUse => m_Player != null;

    #region Unity Event Functions

    private void Reset()
    {
        Button = InteractionButton.Use;
    }

    #endregion

    #region Public Methods

    public override bool CanInteract(PlayerController player)
    {
        return base.CanInteract(player) && !IsInUse && m_Screen != null && m_ViewPoint != null && GameManager.Instance != null;
    }

    #endregion

    #region Protected Methods

    /// <summary>E was pressed while looking at the computer.</summary>
    protected override void OnInteractionStarted(PlayerController player)
    {
        StartCoroutine(UseRoutine(player));
    }

    #endregion

    #region Private Methods

    private IEnumerator UseRoutine(PlayerController player)
    {
        m_Player = player;
        m_Closed = false;

        yield return player.FocusCamera(m_ViewPoint, m_FieldOfView, m_CameraTransitionDuration);

        GameManager manager = GameManager.Instance;
        m_Screen.Closed += OnScreenClosed;
        m_Screen.Open(m_Catalog, manager.Shop, manager.Wallet, player.Camera.ViewCamera);

        while (!m_Closed)
        {
            yield return null;
        }

        m_Screen.Closed -= OnScreenClosed;

        yield return player.ReleaseCamera(m_CameraTransitionDuration);

        m_Player = null;
    }

    private void OnScreenClosed()
    {
        m_Closed = true;
    }

    #endregion
}
