using System;
using Interaction;
using Player;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.UI;

/**
 * The player's bat, the first tool of the tool slots (IPlayerTool, slot 1 of
 * PlayerTools, which the GameManager adds to the spawned player at runtime - the
 * PlayerController in Components stays free of the game). Since #3547 it is the
 * squeaky hammer (ToolModels.SqueakyHammer); the code keeps the name bat.
 *
 * The hammer is held in the lower right of the view (a child of the player camera,
 * without colliders or shadows), its head in the upper right, and chops down
 * through the middle of the view with the head's face first. PlayerTools takes it
 * in hand and puts it away (SetEquipped); a level starts with empty hands. Put away it
 * is invisible and doesn't swing, so the left mouse button is plain Interact again.
 * Taking it and putting it away slide it in from below the view (DrawDuration). A ball
 * hand with the arm in the sleeve colour holds it at the end of the handle (#3579, WeaponHand).
 *
 * In hand, the Interact button
 * (left mouse button / gamepad right trigger) swings it - but only while the player
 * doesn't look at anything usable with that same button (then the button belongs to
 * that; a booth used with E doesn't count, so a voter in front of its table can be
 * hit), and never in a booth (the camera is handed away), in the pause menu or during
 * a fade (BonkRules.CanSwing). Between two swings lies Cooldown.
 *
 * A swing hits at most one voter: a sphere cast from the camera, Range long, takes
 * the first voter it touches - unless something else (a wall, a booth) comes first,
 * so nobody gets hit through a wall. What the hit does is up to the voter
 * (VoterNpc.TakeHit).
 *
 * Every hit is announced to the whole scene (PlayerWeapons.VoterAttacked, #3526), one on a
 * voter who takes no notice any more too - and a blow at one lying on the floor, which the
 * bat goes past (#3658): by day the election supervisor watches for it and catches the
 * player brawling in his corridor. It is one of the player's weapons (IPlayerWeapon): drawn, a guard who sees
 * the player turns stern.
 */
[DefaultExecutionOrder(100)] // After the PlayerController: this frame's view and focused interactable.
[RequireComponent(typeof(PlayerController))]
public class PlayerBat : MonoBehaviour, IPlayerWeapon
{
    [Tooltip("How far the bat reaches from the camera (m).")]
    [SerializeField, Min(0.1f)]
    private float m_Range = 2f;

    [Tooltip("Radius of the sphere cast (m) - how forgiving the aim is.")]
    [SerializeField, Min(0.01f)]
    private float m_Radius = 0.3f;

    [Tooltip("Seconds between two swings.")]
    [SerializeField, Min(0f)]
    private float m_Cooldown = 0.5f;

    [Tooltip("Seconds of the swing animation.")]
    [SerializeField, Min(0.05f)]
    private float m_SwingDuration = 0.3f;

    [Tooltip("Seconds to draw or put away the bat (it slides in from below the view).")]
    [SerializeField, Min(0.01f)]
    private float m_DrawDuration = 0.2f;

    /// <summary>Share of the swing spent swinging forward; the rest goes back.</summary>
    private const float ForwardShare = 0.35f;

    // Held low in the right hand and a little away, upright and leaning slightly forward, so
    // the big head sits whole in the upper right of the view; the strike brings it forward
    // and down to the left, through the middle of the view. The hammer pivots at its grip
    // end, the handle along its up axis, the head striking along its forward axis - a turn
    // round the right axis swings the face first. Put away, it is out of sight below.
    // Public for the tests (PlayerBatPoseTests).
    public static readonly Vector3 HoldPosition = new(0.28f, -0.45f, 0.7f);
    public static readonly Vector3 PutAwayPosition = new(0.28f, -1.6f, 0.6f);
    public static readonly Quaternion RestRotation = Quaternion.Euler(12f, 0f, -25f);
    public static readonly Quaternion StrikeRotation = Quaternion.Euler(70f, 0f, 35f);

    // Slot icon colours, as the model's.
    private static readonly Color HeadColor = new(0.78f, 0.16f, 0.14f);
    private static readonly Color BandColor = new(0.95f, 0.8f, 0.22f);
    private static readonly Color HandleColor = new(0.22f, 0.36f, 0.72f);
    private static readonly Color GripColor = new(0.13f, 0.21f, 0.48f);

    private readonly RaycastHit[] m_Hits = new RaycastHit[16];

    private PlayerController m_Player;
    private Transform m_Pivot;
    private WeaponHand m_Hand;
    private float m_LastSwingTime = float.NegativeInfinity;
    private float m_SwingTime = -1f;
    private bool m_Drawn;
    private float m_DrawAmount;

    /// <summary>Where the hand holds the hammer (#3579), in the pivot's space: round the grip at the end of the handle (+Y).</summary>
    public static readonly Vector3 HandGrip = new(0f, 0.07f, 0f);

    /// <summary>
    /// What holds the hammer in the view (#3579): moved with drawing and the swing, active only
    /// while it shows. Null before it is built. The mirror figure's hammer hangs from it.
    /// </summary>
    public Transform HeldPivot => m_Pivot;

    /// <summary>The hand on the handle in the view (#3579), null before the hammer is built.</summary>
    public WeaponHand Hand => m_Hand;

    public float Cooldown
    {
        get => m_Cooldown;
        set => m_Cooldown = Mathf.Max(0f, value);
    }

    /// <summary>True while the swing animation runs.</summary>
    public bool IsSwinging => m_SwingTime >= 0f;

    /// <summary>The bat is in hand (or being taken); false while put away (or being put away).</summary>
    /// <summary>A hammer in the hand is something a guard reacts to (#3539).</summary>
    public bool Conspicuous => true;

    public bool IsDrawn => m_Drawn;

    /// <summary>In hand all the way - only then it swings.</summary>
    public bool IsReady => m_Drawn && m_DrawAmount >= 1f;

    public string ToolName => "Bat";

    /// <summary>The hammer needs no ammo.</summary>
    public WeaponAmmo Ammo => null;

    /// <summary>Raised with the new state when the bat is taken in hand (true) or put away (false).</summary>
    public event Action<bool> DrawnChanged;

    /// <summary>Raised with the voter after a swing hit one (also when the hit was ignored).</summary>
    public event Action<VoterNpc, HitReaction> HitVoter;

    /// <summary>Raised on every swing, hit or not.</summary>
    public event Action Swung;

    #region Unity Event Functions

    private void Awake()
    {
        m_Player = GetComponent<PlayerController>();
    }

    private void Start()
    {
        BuildBat();
    }

    private void OnDestroy()
    {
        m_Hand?.Destroy();
        if (m_Pivot != null)
        {
            Destroy(m_Pivot.gameObject);
        }
    }

    private void Update()
    {
        m_DrawAmount = Mathf.MoveTowards(m_DrawAmount, m_Drawn ? 1f : 0f, Time.deltaTime / m_DrawDuration);

        if (m_Pivot != null)
        {
            // Put away, or in a booth (the view belongs to the mini game): no bat in view.
            m_Pivot.gameObject.SetActive(m_DrawAmount > 0f && !m_Player.IsCameraFocused);
            m_Pivot.localPosition = Vector3.Lerp(PutAwayPosition, HoldPosition, Mathf.SmoothStep(0f, 1f, m_DrawAmount));
            AnimateSwing();
            // The hand goes along with the hammer, swing and all (#3579).
            if (m_Hand != null && m_Pivot.gameObject.activeSelf)
            {
                m_Hand.Lay();
            }
        }

        if (m_Player.WasButtonPressedThisFrame(InteractionButton.Interact) && CanSwingNow())
        {
            Swing();
        }
    }

    #endregion

    #region Public Methods

    /// <summary>Whether a press of the button would swing the bat right now.</summary>
    public bool CanSwingNow()
    {
        return BonkRules.CanSwing(IsReady, m_Player.InputEnabled, m_Player.IsCameraFocused, PlayerWeapons.IsFading(m_Player),
            PlayerWeapons.IsPaused, PlayerWeapons.LooksAtUsable(m_Player), Time.time - m_LastSwingTime, m_Cooldown * PoliticalShift.Tools.PlayerWeapons.CooldownFactor);
    }

    /// <summary>Taken in hand (true) or put away (false) - called by PlayerTools.</summary>
    public void SetEquipped(bool equipped)
    {
        SetDrawn(equipped);
    }

    /// <summary>Slot bar icon: a little squeaky hammer, handle at the lower left, head at the upper right.</summary>
    public void BuildIcon(RectTransform box)
    {
        var icon = new GameObject("Bat Icon", typeof(RectTransform)).GetComponent<RectTransform>();
        icon.SetParent(box, false);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.sizeDelta = Vector2.zero;
        icon.localRotation = Quaternion.Euler(0f, 0f, -45f);

        AddIconPart(icon, "Handle", new Vector2(0f, -4f), new Vector2(5f, 30f), HandleColor);
        AddIconPart(icon, "Grip", new Vector2(0f, -17f), new Vector2(7f, 12f), GripColor);
        AddIconPart(icon, "Head", new Vector2(0f, 13f), new Vector2(30f, 14f), HeadColor);
        AddIconPart(icon, "Band", new Vector2(0f, 13f), new Vector2(6f, 16f), BandColor);
    }

    /// <summary>Takes the bat in hand (true) or puts it away (false) right away, without any checks.</summary>
    public void SetDrawn(bool drawn)
    {
        if (m_Drawn == drawn)
        {
            return;
        }

        m_Drawn = drawn;
        if (drawn)
        {
            // Today's clothes may be other ones than the last time it was in hand (#3579).
            m_Hand?.MarkDirty();
        }
        else
        {
            m_SwingTime = -1f;
        }

        DrawnChanged?.Invoke(drawn);
    }

    /// <summary>Swings the bat (without checking CanSwingNow) and hits the first voter in reach.</summary>
    public VoterNpc Swing()
    {
        m_LastSwingTime = Time.time;
        m_SwingTime = 0f;
        Swung?.Invoke();

        VoterNpc voter = FindTarget(out RaycastHit hit, out bool hitSomething, out VoterNpc lying);
        bool hitGuard = false;
        if (voter == null && hitSomething)
        {
            // Not a voter: maybe a guard himself (#3561).
            PlayerCamera playerEye = m_Player.Camera;
            hitGuard = PlayerWeapons.AttackTarget(hit.collider, PlayerAttack.Hammer,
                playerEye != null ? playerEye.transform.position : transform.position, hit.point);
        }

        // The squeaky hammer squeaks where it hit somebody (#3569); into thin air it is silent.
        if (HammerSqueak.Squeaks(voter != null, hitGuard))
        {
            PlayerCamera ear = m_Player.Camera;
            Vector3 from = ear != null ? ear.transform.position : transform.position;
            HammerSqueak.Play(hit.collider != null ? hit.collider.ClosestPoint(from) : from);
        }

        PlayerCamera eye = m_Player.Camera;
        Vector3 eyePosition = eye != null ? eye.transform.position : transform.position;
        if (voter != null)
        {
            // The damage of a blow is with every weapon's in the ToolModels asset (#3678, WeaponDamage).
            HitReaction reaction = voter.TakeHit(transform.position, WeaponDamage.Current.Hammer);
            HitVoter?.Invoke(voter, reaction);

            // Somebody was hit: the supervisor may have seen it (#3526) - also one who takes no notice any more (#3658).
            PlayerWeapons.ReportAttack(voter, reaction, eyePosition, PlayerAttack.Hammer);
        }
        else if (lying != null && !hitGuard)
        {
            // A blow at one lying on the floor: the bat goes past him, but a guard who sees it counts it (#3658).
            PlayerWeapons.ReportAttack(lying, HitReaction.Ignored, eyePosition, PlayerAttack.Hammer);
        }

        return voter;
    }

    #endregion

    #region Private Methods

    /// <summary>The first voter along the sphere cast, null if none or something else is in the way (<paramref name="hit"/>).</summary>
    private VoterNpc FindTarget(out RaycastHit hit, out bool hitSomething, out VoterNpc lying)
    {
        hit = default;
        hitSomething = false;
        lying = null;
        PlayerCamera playerCamera = m_Player.Camera;
        if (playerCamera == null)
        {
            return null;
        }

        // A knocked-out voter's ragdoll (#3495) lies on the floor: the bat reaches past it. The
        // first thing in the way decides: a voter is hit, anything else shields what is behind it.
        Transform view = playerCamera.transform;
        return PlayerWeapons.FindVoter(transform, view.position, view.forward, m_Radius, m_Range, m_Hits, out hit, out hitSomething, out lying);
    }

    private void AnimateSwing()
    {
        if (m_SwingTime < 0f)
        {
            m_Pivot.localRotation = RestRotation;
            return;
        }

        // Scaled time: a swing freezes in the pause like everything else.
        m_SwingTime += Time.deltaTime;
        float t = m_SwingTime / m_SwingDuration;
        if (t >= 1f)
        {
            m_SwingTime = -1f;
            m_Pivot.localRotation = RestRotation;
            return;
        }

        m_Pivot.localRotation = t < ForwardShare
            ? Quaternion.Slerp(RestRotation, StrikeRotation, 1f - (1f - t / ForwardShare) * (1f - t / ForwardShare))
            : Quaternion.Slerp(StrikeRotation, RestRotation, Mathf.SmoothStep(0f, 1f, (t - ForwardShare) / (1f - ForwardShare)));
    }

    private void BuildBat()
    {
        PlayerCamera playerCamera = m_Player.Camera;
        if (playerCamera == null)
        {
            Debug.LogWarning($"{nameof(PlayerBat)}: the player has no camera, no bat.", this);
            return;
        }

        m_Pivot = new GameObject("Bat").transform;
        m_Pivot.SetParent(playerCamera.transform, false);
        m_Pivot.localPosition = PutAwayPosition;
        m_Pivot.localRotation = RestRotation;

        // The squeaky hammer, its grip end at the pivot (the hand). No colliders: it must not
        // block the interaction ray or the sphere cast. No shadows: it only exists in the view.
        ToolModels models = ToolModels.Instance;
        // Only in the player's own view, not in the mirror (#3552): the mirror figure holds its own.
        GameObject model = ToolModels.CreateHeld(models != null ? models.SqueakyHammer : null, m_Pivot, false, null);
        int firstPerson = ToolModels.FirstPersonLayer(playerCamera.gameObject.layer);
        ToolModels.SetLayer(model, firstPerson);

        // A hand holds it (#3579), on the same layer: the mirror figure holds its own.
        m_Hand = new WeaponHand(playerCamera.transform, m_Pivot, HandGrip, firstPerson);
    }

    private static void AddIconPart(RectTransform parent, string partName, Vector2 position, Vector2 size, Color color)
    {
        var part = new GameObject(partName, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        part.SetParent(parent, false);
        part.anchoredPosition = position;
        part.sizeDelta = size;
        var image = part.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    #endregion
}
