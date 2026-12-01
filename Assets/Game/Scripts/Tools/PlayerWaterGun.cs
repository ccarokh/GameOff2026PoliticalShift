using System;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.Tools
{
    /**
     * The water pistol (#3548), slot 3 of the tool bar once bought at the upgrade computer
     * (Weapons tab, ShopEffect.WaterGun). A gun (PlayerGun) with a stream: for as long as
     * the Interact button is held, water sprays out of the muzzle (WaterEffects) and the tank
     * drains UsePerSecond.
     *
     * Unlike the hammer, which knocks voters over, water drives them away: the first voter
     * in Range (a sphere cast every frame of the stream, a wall shields) gets wet and walks
     * home - no KO, and its vote is lost (VoterNpc.TakeSplash, SplashRules). First it flinches,
     * shouts and shakes the water off (#3609); a wet voter only flinches at more water. A voter
     * the stream hits is reported like a swing (PlayerWeapons.ReportAttack): it gets wet and the
     * hit is heard once per voter and stream (StreamHits), but a guard sees every frame of it -
     * a wet voter or one lying on the floor too (#3658). In his view that is an arrest.
     *
     * The droplets stop at the first solid thing (WaterEffects), and with the barrel through a
     * wall or the dressing mirror the stream starts in front of it (#3552): no water comes out
     * of the far side of the glass.
     *
     * The tank holds TankCharge (the slot bar shows what is left, "73"); run dry, the stream
     * stops and the slot bar says where to refill: at a water cooler (WaterRefill, E).
     */
    public class PlayerWaterGun : PlayerGun
    {
        /// <summary>Charge of a full tank.</summary>
        public const int TankCharge = 100;

        /// <summary>How far in front of a surface the stream starts when the barrel sticks through it (m).</summary>
        private const float StreamClearance = 0.08f;

        /// <summary>Seconds between two splashes where the stream lands (not one every frame).</summary>
        private const float SplashSeconds = 0.12f;

        /// <summary>Key of the hint when the tank is empty (Hud table).</summary>
        public const string EmptyHintKey = "watergun_empty";

        [Tooltip("How far the stream reaches from the camera (m).")]
        [SerializeField, Min(0.5f)]
        private float m_Range = 6f;

        [Tooltip("Radius of the sphere cast (m) - how forgiving the aim is.")]
        [SerializeField, Min(0.01f)]
        private float m_Radius = 0.3f;

        [Tooltip("Charge of the tank (TankCharge) the stream uses per second: 10 = 10 s of stream per tank.")]
        [SerializeField, Min(0.1f)]
        private float m_UsePerSecond = 10f;

        [Tooltip("Seconds after a stream before the next one can start.")]
        [SerializeField, Min(0f)]
        private float m_Cooldown = 0.15f;

        // Held in the right hand, low in the lower right corner, so the middle of the view stays
        // clear; the barrel points roughly at the crosshair (the muzzle aims at it exactly). Just
        // high enough for the hand round the grip to show at the bottom (#3579).
        // Public for the tests (PlayerWaterGunPoseTests).
        public static readonly Vector3 GripPosition = new(0.36f, -0.38f, 0.6f);
        public static readonly Vector3 PutAwayGripPosition = new(0.36f, -1.45f, 0.5f);
        public static readonly Quaternion GripRotation = Quaternion.Euler(-3f, -6f, 0f);

        /// <summary>The nozzle's tip in model space (Tools/CharacterModels/watergun.py).</summary>
        public static readonly Vector3 NozzleTip = new(0f, 0.085f, 0.62f);

        // Slot icon colours, as the model's.
        private static readonly Color BodyColor = new(0.95f, 0.82f, 0.2f);
        private static readonly Color TankColor = new(0.3f, 0.72f, 0.3f);
        private static readonly Color NozzleColor = new(0.95f, 0.5f, 0.15f);
        private static readonly Color PumpColor = new(0.95f, 0.95f, 0.95f);

        private readonly StreamHits m_Hits = new();
        private ParticleSystem m_Stream;
        private AudioSource m_SprayLoop;
        private float m_NextSplash;

        public override string ToolName => "WaterGun";

        public override int Capacity => TankCharge;

        /// <summary>Charge the stream uses per second.</summary>
        public float UsePerSecond => m_UsePerSecond;

        public override float Cooldown => m_Cooldown;

        public float Range => m_Range;

        protected override GameObject ModelPrefab
        {
            get
            {
                ToolModels models = ToolModels.Instance;
                return models != null ? models.WaterGun : null;
            }
        }

        protected override Vector3 HoldPosition => GripPosition;

        protected override Vector3 PutAwayPosition => PutAwayGripPosition;

        protected override Quaternion HoldRotation => GripRotation;

        protected override Vector3 MuzzleOffset => NozzleTip;

        /// <summary>The upper part of the pistol grip in model space (watergun.py), where the hand holds it (#3579).</summary>
        public override Vector3 HandGrip => GripHold;

        public static readonly Vector3 GripHold = new(0f, -0.03f, -0.045f);

        protected override float StreamPerSecond => m_UsePerSecond;

        /// <summary>Raised with the voter when the stream reaches one - once per voter and stream (also when it was already wet).</summary>
        public event Action<VoterNpc, HitReaction> SquirtedVoter;

        #region Public Methods

        /// <summary>Slot bar icon: a little water pistol, barrel to the right, tank on top, grip below.</summary>
        public override void BuildIcon(RectTransform box)
        {
            var icon = new GameObject("Water Gun Icon", typeof(RectTransform)).GetComponent<RectTransform>();
            icon.SetParent(box, false);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = Vector2.zero;

            AddIconPart(icon, "Pump", new Vector2(14f, -1f), new Vector2(18f, 4f), PumpColor, 0f);
            AddIconPart(icon, "Nozzle", new Vector2(24f, -1f), new Vector2(5f, 7f), NozzleColor, 0f);
            AddIconPart(icon, "Body", new Vector2(-4f, -1f), new Vector2(24f, 11f), BodyColor, 0f);
            AddIconPart(icon, "Grip", new Vector2(-9f, -12f), new Vector2(8f, 15f), BodyColor, -16f);
            AddIconPart(icon, "Tank", new Vector2(-2f, 10f), new Vector2(26f, 9f), TankColor, 0f);
        }

        #endregion

        #region Protected Methods

        protected override void OnModelBuilt(Transform muzzle)
        {
            m_Stream = WaterEffects.CreateStream(muzzle);
        }

        protected override void OnStreamChanged(bool streaming)
        {
            if (streaming)
            {
                PlaceStream();
            }

            WaterEffects.Spray(m_Stream, streaming);

            // The hiss of the stream at the nozzle, for as long as it sprays (#3590).
            PoliticalShift.Sounds.Sfx.SetLoop(ref m_SprayLoop, PoliticalShift.Sounds.SfxSound.WaterSpray,
                Muzzle != null ? Muzzle : transform, streaming);
            m_Hits.Clear();
            m_NextSplash = 0f;
        }

        /// <summary>One frame of the stream.</summary>
        protected override void Fire(Transform view)
        {
            PlaceStream();
            VoterNpc voter = FindVoter(view, m_Radius, m_Range, out RaycastHit hit, out bool hitSomething, out VoterNpc lying);
            if (hitSomething && Time.time >= m_NextSplash)
            {
                // Where the stream lands, a splash now and then - not a new one every frame.
                m_NextSplash = Time.time + SplashSeconds;
                WaterEffects.Splash(hit.point, hit.normal.sqrMagnitude > 0f ? hit.normal : -view.forward);
            }

            IPlayerAttackTarget guard = null;
            if (voter == null && hitSomething)
            {
                // Not a voter: maybe a guard himself (#3561) - he too gets wet once per stream.
                guard = PlayerWeapons.FindAttackTarget(hit.collider);
                if (guard != null && m_Hits.IsFirst(guard))
                {
                    PlayerWeapons.AttackTarget(guard, PlayerAttack.Water, EyePosition, hit.point);
                }
            }

            // The stream past one lying on the floor wets nobody, but a guard who sees it counts it (#3658).
            VoterNpc victim = voter != null ? voter : guard == null ? lying : null;
            if (victim == null)
            {
                return;
            }

            // Once per voter and stream it gets wet (or not) and the hit is heard (StreamHits). A
            // guard sees every frame of it (#3658): who turns round and finds the player still
            // spraying somebody - wet already or not - goes after them.
            bool first = m_Hits.IsFirst(victim);
            HitReaction reaction = HitReaction.Ignored;
            if (first && victim == voter)
            {
                reaction = voter.TakeSplash(EyePosition);
                SquirtedVoter?.Invoke(voter, reaction);
            }

            PlayerWeapons.ReportAttack(victim, reaction, EyePosition, PlayerAttack.Water, first);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// The stream leaves the muzzle - unless the barrel sticks through a wall or the mirror
        /// (#3552): then it starts just in front of that surface, along the view, so it never
        /// comes out of the far side.
        /// </summary>
        private void PlaceStream()
        {
            Transform view = Player != null && Player.Camera != null ? Player.Camera.transform : null;
            if (m_Stream == null || Muzzle == null || view == null)
            {
                return;
            }

            Transform stream = m_Stream.transform;
            if (Physics.Linecast(view.position, Muzzle.position, out RaycastHit blocked, ToolModels.SolidMask, QueryTriggerInteraction.Ignore)
                && !blocked.collider.transform.IsChildOf(transform))
            {
                stream.SetPositionAndRotation(blocked.point - view.forward * StreamClearance, Quaternion.LookRotation(view.forward, view.up));
                return;
            }

            stream.localPosition = Vector3.zero;
            stream.localRotation = Quaternion.identity;
        }

        private static void AddIconPart(RectTransform parent, string partName, Vector2 position, Vector2 size, Color color, float angle)
        {
            var part = new GameObject(partName, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            part.SetParent(parent, false);
            part.anchoredPosition = position;
            part.sizeDelta = size;
            part.localRotation = Quaternion.Euler(0f, 0f, angle);
            var image = part.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        #endregion
    }
}
