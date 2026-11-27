using System;
using Interaction;
using Player;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Tools
{
    /**
     * The player's fists (#3552): the weapon he has from day 1, without buying anything -
     * slot 1 of the tool bar, always there. Like every weapon they are only "drawn" when taken
     * with their key (1): then two fists come up from below the view into a guard, and the
     * Interact button (left mouse button / right trigger) punches - left and right by turns,
     * under the same conditions as the hammer swings (BonkRules.CanSwing) and with the
     * Cooldown of the settings in between.
     *
     * A punch hits the first voter within Range (a sphere cast; a wall shields): it shoves him
     * back a little and makes him stagger - never a KO and never sent home; a defiant voter
     * hits back (VoterNpc.TakePunch, FistRules). Every value comes from the settings
     * (ToolModels.Fists), since the effect is not decided yet. A punch that counts is reported
     * like a hammer blow (PlayerWeapons.ReportAttack): in a guard's view that is an arrest;
     * raised fists count as a drawn weapon.
     *
     * The fists are two balls on the hands of the player's invisible body (PlayerFistBody,
     * #3552): the guard, the jab with the left fist and the cross with the right one are real
     * mocap (UAL), and the hit lands when the fist is out all the way (FistSettings.JabHitAt /
     * CrossHitAt). The body wears the look the player wears (own clothes or the costume) and
     * runs only while the fists are up. After the animation (LateUpdate) the body keeps the
     * fists within half a metre and out of walls, and lays the sleeves of the arms.
     */
    [DefaultExecutionOrder(100)] // After the PlayerController (this frame's view) and PlayerTools (50).
    [RequireComponent(typeof(PlayerController))]
    public class PlayerFists : MonoBehaviour, IPlayerWeapon
    {
        /// <summary>How far below the guard the fists wait while put away (camera space).</summary>
        public static readonly Vector3 PutAwayDrop = new(0f, -0.75f, -0.05f);

        private const float DrawDuration = 0.18f;

        /// <summary>Without the body (no clips, no catalog): the hit lands this long after the press.</summary>
        private const float FallbackHitDelay = 0.15f;

        private static readonly Color SkinColor = new(0.96f, 0.72f, 0.55f);
        private static readonly Color SleeveColor = new(0.22f, 0.22f, 0.24f);
        private static Sprite s_Ball;

        private readonly RaycastHit[] m_Hits = new RaycastHit[16];

        private PlayerController m_Player;
        private PlayerFistBody m_Body;
        private bool m_BodyDirty = true;
        private DisguiseState m_Disguise;
        private bool m_Drawn;
        private float m_DrawAmount;
        private float m_LastPunchTime = float.NegativeInfinity;
        private float m_HitAt = -1f;
        private bool m_PunchLeft;

        public string ToolName => "Fists";

        /// <summary>Fists need no ammo.</summary>
        public WeaponAmmo Ammo => null;

        /// <summary>
        /// Fists are not a weapon a guard reacts to (#3539): the player has them out from the
        /// first day on (#3552), so counting them would mean suspicion for standing around.
        /// </summary>
        public bool Conspicuous => false;

        public bool IsDrawn => m_Drawn;

        /// <summary>Up in guard all the way - only then they punch.</summary>
        public bool IsReady => m_Drawn && m_DrawAmount >= 1f;

        /// <summary>A punch is under way: its hit is still to come, or the fist is still out.</summary>
        public bool IsPunching => m_HitAt >= 0f || (m_Body != null && m_Body.PunchTime >= 0f);

        /// <summary>The hand of the running (or last) punch.</summary>
        public bool PunchIsLeft => m_PunchLeft;

        /// <summary>The invisible body with the ball fists, null before the fists were first up.</summary>
        public PlayerFistBody Body => m_Body;

        public FistSettings Settings
        {
            get
            {
                ToolModels models = ToolModels.Instance;
                return models != null && models.Fists != null ? models.Fists : s_Default;
            }
        }

        private static readonly FistSettings s_Default = new();

        /// <summary>Raised on every punch, hit or not, when it starts.</summary>
        public event Action Punched;

        /// <summary>Raised with the voter when a punch lands on one (also when it was ignored).</summary>
        public event Action<VoterNpc, HitReaction> HitVoter;

        #region Unity Event Functions

        private void Awake()
        {
            m_Player = GetComponent<PlayerController>();
        }

        private void Start()
        {
            // Another costume, another body (as in the mirror): built anew the next time the fists are up.
            GameManager manager = GameManager.Instance;
            m_Disguise = manager != null ? manager.Disguise : null;
            if (m_Disguise != null)
                m_Disguise.Changed += OnDisguiseChanged;
        }

        private void OnDestroy()
        {
            if (m_Disguise != null)
                m_Disguise.Changed -= OnDisguiseChanged;
            m_Body?.Destroy();
        }

        private void Update()
        {
            m_DrawAmount = Mathf.MoveTowards(m_DrawAmount, m_Drawn ? 1f : 0f, Time.deltaTime / DrawDuration);

            // Put away, or in a booth (the view belongs to the mini game): no fists, no body running.
            bool visible = m_DrawAmount > 0f && !m_Player.IsCameraFocused;
            if (visible && (m_Body == null || !m_Body.IsBuilt || m_BodyDirty))
                BuildBody();

            if (m_Body != null)
            {
                m_Body.SetActive(visible);
                if (visible)
                {
                    m_Body.Tick(Time.deltaTime, Vector3.Lerp(PutAwayDrop, Vector3.zero, Mathf.SmoothStep(0f, 1f, m_DrawAmount)));
                    // Crouched, the body crouches along (#3570).
                    m_Body.SetCrouch(m_Player.Crouch != null ? m_Player.Crouch.Blend : 0f);
                }
            }

            // Scaled time: a punch freezes in the pause like everything else. With the body the hit
            // keeps step with the clip (the fist out all the way); without it, after a fixed delay.
            if (m_HitAt >= 0f && HitIsDue())
            {
                m_HitAt = -1f;
                Land();
            }

            if (m_Player.WasButtonPressedThisFrame(InteractionButton.Interact) && CanPunchNow())
            {
                Punch();
            }
        }

        private void LateUpdate()
        {
            // After the animation: no fist beyond reach or in a wall, the arms along the bones.
            if (m_Body != null && m_Body.IsActive)
            {
                m_Body.LateTick();
            }
        }

        #endregion

        #region Public Methods

        /// <summary>Whether a press of the button would punch right now.</summary>
        public bool CanPunchNow()
        {
            return BonkRules.CanSwing(IsReady, m_Player.InputEnabled, m_Player.IsCameraFocused, PlayerWeapons.IsFading(m_Player),
                PlayerWeapons.IsPaused, PlayerWeapons.LooksAtUsable(m_Player), Time.time - m_LastPunchTime, Settings.Cooldown * PlayerWeapons.CooldownFactor);
        }

        /// <summary>Taken in hand (true) or put away (false) - called by PlayerTools.</summary>
        public void SetEquipped(bool equipped)
        {
            SetDrawn(equipped);
        }

        /// <summary>Raises the fists (true) or lowers them (false) right away, without any checks.</summary>
        public void SetDrawn(bool drawn)
        {
            if (m_Drawn == drawn)
            {
                return;
            }

            m_Drawn = drawn;
            if (!drawn)
            {
                // Put away before the fist was out: no hit.
                m_HitAt = -1f;
            }
        }

        /// <summary>
        /// Punches once with the other hand (without checking CanPunchNow): the jab or the cross
        /// starts, and the hit lands when the fist is out all the way (Land).
        /// </summary>
        public void Punch()
        {
            FistSettings settings = Settings;
            m_LastPunchTime = Time.time;
            m_PunchLeft = FistRules.NextIsLeft(m_PunchLeft);
            Punched?.Invoke();

            float length = 0f;
            if (m_Body != null && m_Body.IsBuilt)
            {
                m_Body.Punch(m_PunchLeft, settings.ClipSpeed);
                length = m_Body.ClipLength(m_PunchLeft);
            }

            float delay = length > 0f
                ? FistRules.HitDelay(length, m_PunchLeft ? settings.JabHitAt : settings.CrossHitAt, settings.ClipSpeed)
                : FallbackHitDelay;
            m_HitAt = Time.time + delay;
        }

        /// <summary>The punch lands now: hits the first voter in reach (or a guard, #3561). Returns the voter, null if none.</summary>
        public VoterNpc Land()
        {
            FistSettings settings = Settings;
            PlayerCamera playerCamera = m_Player.Camera;
            if (playerCamera == null)
            {
                return null;
            }

            Transform view = playerCamera.transform;
            VoterNpc voter = PlayerWeapons.FindVoter(transform, view.position, view.forward, settings.Radius, settings.Range, m_Hits,
                out RaycastHit hit, out bool hitSomething);
            bool hitGuard = false;
            if (voter == null && hitSomething)
            {
                // Not a voter: maybe a guard himself (#3561).
                hitGuard = PlayerWeapons.AttackTarget(hit.collider, PlayerAttack.Punch, view.position, hit.point);
            }

            // A dull puff where the punch lands on somebody (#3590); into thin air it is silent.
            if (voter != null || hitGuard)
            {
                PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.FistHit,
                    hit.collider != null ? hit.collider.ClosestPoint(view.position) : view.position + view.forward * settings.Range);
            }

            if (voter != null)
            {
                HitReaction reaction = voter.TakePunch(transform.position, settings);
                HitVoter?.Invoke(voter, reaction);
                PlayerWeapons.ReportAttack(voter, reaction, view.position);
            }

            return voter;
        }

        /// <summary>Slot bar icon: a ball fist on a short sleeve.</summary>
        public void BuildIcon(RectTransform box)
        {
            var icon = new GameObject("Fists Icon", typeof(RectTransform)).GetComponent<RectTransform>();
            icon.SetParent(box, false);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = Vector2.zero;

            AddIconPart(icon, "Sleeve", new Vector2(0f, -17f), new Vector2(14f, 14f), SleeveColor, null);
            AddIconPart(icon, "Ball", new Vector2(0f, 3f), new Vector2(28f, 28f), SkinColor, Ball);
        }

        #endregion

        #region Private Methods

        private bool HitIsDue()
        {
            if (m_Body != null && m_Body.IsBuilt && m_Body.PunchNormalized >= 0f)
            {
                FistSettings settings = Settings;
                return m_Body.PunchNormalized >= (m_PunchLeft ? settings.JabHitAt : settings.CrossHitAt);
            }

            return Time.time >= m_HitAt;
        }

        private void OnDisguiseChanged()
        {
            m_BodyDirty = true;
        }

        /// <summary>The body in the look the player wears right now (own clothes of the day or the costume, as in the mirror).</summary>
        private void BuildBody()
        {
            m_BodyDirty = false;
            ToolModels models = ToolModels.Instance;
            PlayerCamera playerCamera = m_Player.Camera;
            if (models == null || models.PlayerCatalog == null || playerCamera == null)
            {
                return;
            }

            m_Body ??= new PlayerFistBody(playerCamera.transform, models.PlayerCatalog);
            if (!m_Body.Build(LookSeed(models.PlayerCatalog), models))
            {
                Debug.LogWarning($"{nameof(PlayerFists)}: no body for the fists (catalog or clips missing).", this);
            }
        }

        /// <summary>The seed of the look the player wears right now: today's own clothes or the costume (as in the mirror).</summary>
        public static int LookSeed(PoliticalShift.Characters.CharacterPartCatalog catalog)
        {
            GameManager manager = GameManager.Instance;
            if (manager == null)
            {
                return OwnClothesLook.PlainSeed(0, catalog);
            }

            int outfit = manager.Disguise.CurrentOutfit;
            return outfit == DisguiseState.OwnClothes ? manager.GetOwnClothesSeed(catalog) : manager.GetOutfitSeed(outfit);
        }

        /// <summary>A white disc for the icon, made once.</summary>
        private static Sprite Ball
        {
            get
            {
                if (s_Ball != null)
                    return s_Ball;

                const int Size = 64;
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Ball Fist Icon", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[Size * Size];
                float r = Size * 0.5f - 1f;
                for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = new Vector2(x + 0.5f - Size * 0.5f, y + 0.5f - Size * 0.5f).magnitude;
                    byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f);
                    pixels[y * Size + x] = new Color32(255, 255, 255, a);
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                s_Ball = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
                s_Ball.name = "Ball Fist Icon";
                return s_Ball;
            }
        }

        private static void AddIconPart(RectTransform parent, string partName, Vector2 position, Vector2 size, Color color, Sprite sprite)
        {
            var part = new GameObject(partName, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            part.SetParent(parent, false);
            part.anchoredPosition = position;
            part.sizeDelta = size;
            var image = part.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
        }

        #endregion
    }
}
