using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoliticalShift.Guard
{
    /**
     * A guard's view (#3530): a fan of rays at eye height, cut off by the walls
     * (GuardSightFan), drawn flat on the floor - faint, and pulsing red only while he sees
     * the player as a threat (in it with a weapon drawn). What is drawn is what counts: Contains answers
     * from the very fan on the floor. People never block the view, only the building does.
     * And the line from his eye to the player's head must be free (#3570, SeesHead): the
     * fan passes over tables and counters, a player crouched behind one is not seen.
     *
     * The guard script decides when he is watching (Active); while he is not, the fan is
     * neither drawn nor does it see anything.
     *
     * While he sees the player with a weapon drawn, a red "!" stands over his head
     * (GuardSeenRules, the sign of the voters' faces), SeeingPlayer counts him for the HUD
     * line - and it costs suspicion (#3539), at most once every
     * CountingSettings.SeenCooldownSeconds. Standing in his view with the hammer out is
     * therefore the cheap end of being caught; swinging it in his view is the expensive one,
     * and that is up to the guard script (GuardPenalty).
     */
    public class GuardSight : MonoBehaviour
    {
        [SerializeField]
        private GuardSightSettings m_Settings;

        private static GuardSightSettings s_DefaultSettings;

        private readonly RaycastHit[] m_Hits = new RaycastHit[32];
        private float[] m_Distances = new float[0];
        private Vector2 m_Origin;
        private float m_Yaw;
        private float m_HalfAngle;
        private bool m_HasFan;
        private Collider[] m_OwnColliders = new Collider[0];

        private GameObject m_FanObject;
        private Mesh m_Mesh;
        private MeshRenderer m_Renderer;
        private MaterialPropertyBlock m_Block;
        private Vector3[] m_Vertices = new Vector3[0];

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly List<GuardSight> s_Enabled = new();

        private PoliticalShift.Characters.CharacterAppearance m_Appearance;
        private bool m_ShowsSeen;
        private bool m_ExclaimLifted;
        private float m_AlarmUntil = float.NegativeInfinity;
        private float m_SinceCharge = float.PositiveInfinity;

        /// <summary>The settings in use - the asset, or the built-in defaults. Never null.</summary>
        public GuardSightSettings Settings
        {
            get => m_Settings != null
                ? m_Settings
                : s_DefaultSettings != null ? s_DefaultSettings : s_DefaultSettings = GuardSightSettings.CreateDefault();
            set => m_Settings = value;
        }

        /// <summary>
        /// The range and the width of every guard's view times this (#3571): a can of cola can
        /// make the player harder (Unnoticed) or easier (Hiccups) to see. 1 = as the settings say.
        /// The fan on the floor shows it: what is drawn is what counts.
        /// </summary>
        public static float ViewScale { get; set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetViewScale()
        {
            ViewScale = 1f;
        }

        /// <summary>Whether he watches right now. Off: nothing is drawn and nothing is seen.</summary>
        public bool Active { get; set; }

        /// <summary>The player stood in the fan the last time it was cast.</summary>
        public bool PlayerInside { get; private set; }

        /// <summary>He sees the player as a threat right now: watching, the player in his view, a weapon drawn (GuardSeenRules).</summary>
        public bool SeesPlayer => GuardSeenRules.IsSeen(Active, PlayerInside, PlayerBatDrawn());

        /// <summary>The "!" and the stern face show because he was attacked himself (Alarm), whether he watches or not.</summary>
        public bool IsAlarmed => Time.time < m_AlarmUntil;

        /// <summary>How many guards see the player right now - for the HUD line.</summary>
        public static int SeeingPlayer
        {
            get
            {
                int count = 0;
                foreach (GuardSight sight in s_Enabled)
                {
                    if (sight.SeesPlayer)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        #region Unity Event Functions

        private void Awake()
        {
            m_OwnColliders = GetComponentsInChildren<Collider>();
            TryGetComponent(out m_Appearance);
        }

        private void OnEnable()
        {
            s_Enabled.Add(this);
        }

        private void LateUpdate()
        {
            if (!Active)
            {
                m_HasFan = false;
                PlayerInside = false;
                SetVisible(false);
                ShowSeen(IsAlarmed);
                return;
            }

            Cast();
            Transform player = PlayerTransform();
            PlayerInside = player != null && Contains(player.position) && SeesHead(player);
            Draw();
            bool seen = SeesPlayer;
            Charge(seen);
            ShowSeen(seen || IsAlarmed);
        }

        private void OnDisable()
        {
            s_Enabled.Remove(this);
            m_HasFan = false;
            PlayerInside = false;
            SetVisible(false);
            ShowSeen(false);
        }

        private void OnDestroy()
        {
            if (m_Mesh != null)
            {
                Destroy(m_Mesh);
            }

            if (m_FanObject != null)
            {
                Destroy(m_FanObject);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Whether <paramref name="worldPoint"/> (its floor position) lies in the fan as it is
        /// drawn right now. False while he is not watching.
        /// </summary>
        public bool Contains(Vector3 worldPoint)
        {
            return Active && m_HasFan
                   && GuardSightFan.Contains(m_Origin, m_Yaw, m_HalfAngle, m_Distances, new Vector2(worldPoint.x, worldPoint.z));
        }

        /// <summary>Casts the fan from where he stands and looks now.</summary>
        public void Cast()
        {
            GuardSightSettings settings = Settings;
            int count = settings.RayCount;
            if (m_Distances.Length != count)
            {
                m_Distances = new float[count];
            }

            Vector3 eye = transform.position + Vector3.up * settings.EyeHeight;
            m_Origin = new Vector2(transform.position.x, transform.position.z);
            m_Yaw = transform.eulerAngles.y;
            m_HalfAngle = Mathf.Clamp(settings.HalfAngle * ViewScale, 0f, 180f);
            float range = settings.Range * ViewScale;
            for (int i = 0; i < count; i++)
            {
                Vector2 direction = GuardSightFan.Direction(GuardSightFan.RayYaw(m_Yaw, m_HalfAngle, i, count));
                m_Distances[i] = FreeDistance(eye, new Vector3(direction.x, 0f, direction.y), range);
            }

            m_HasFan = true;
        }

        /// <summary>
        /// Whether a free line runs from his eye to the player's head, whichever way he faces and
        /// however far (#3539: what a chasing guard keeps in sight). Crouched behind a counter or
        /// round a corner: no line. False without a player.
        /// </summary>
        public bool HasLineToPlayer()
        {
            Transform player = PlayerTransform();
            return player != null && SeesHead(player);
        }

        /// <summary>His eye: where the fan is cast from (EyeHeight above his feet).</summary>
        public Vector3 EyePosition => transform.position + Vector3.up * Settings.EyeHeight;

        /// <summary>
        /// Whether something of the building - a wall, a door - lies on the line from
        /// <paramref name="from"/> to <paramref name="to"/>; people never do. What he hears
        /// through it carries less far (#3577, GuardHearing).
        /// </summary>
        public bool LineBlocked(Vector3 from, Vector3 to)
        {
            return ViewBlocked(from, to);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Whether his view reaches the player's head (#3570): a line from his eye to the
        /// player's eye (the camera) that nothing of the building cuts. The fan is cast at his
        /// eye height, over tables and counters; crouched behind one, the player's head is
        /// below its top and the line hits it.
        /// </summary>
        private bool SeesHead(Transform player)
        {
            GameManager manager = GameManager.Instance;
            Transform head = manager != null && manager.Player != null && manager.Player.Camera != null ? manager.Player.Camera.transform : null;
            if (head == null)
            {
                return true;
            }

            Vector3 eye = transform.position + Vector3.up * Settings.EyeHeight;
            return !ViewBlocked(eye, head.position);
        }

        /// <summary>Whether something of the building lies on the line from <paramref name="eye"/> to <paramref name="target"/>.</summary>
        private bool ViewBlocked(Vector3 eye, Vector3 target)
        {
            Vector3 to = target - eye;
            float distance = to.magnitude;
            if (distance < 1e-3f)
            {
                return false;
            }

            int hits = Physics.RaycastNonAlloc(eye, to / distance, m_Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                if (BlocksView(m_Hits[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How far the view reaches along a ray: to the first piece of the building, at most the range.</summary>
        private float FreeDistance(Vector3 eye, Vector3 direction, float range)
        {
            int hits = Physics.RaycastNonAlloc(eye, direction, m_Hits, range, ~0, QueryTriggerInteraction.Ignore);
            float nearest = range;
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = m_Hits[i];
                if (hit.distance < nearest && BlocksView(hit.collider))
                {
                    nearest = hit.distance;
                }
            }

            return nearest;
        }

        /// <summary>Only the building blocks the view - never the guard himself, the player or anybody else (voters, helpers, guards).</summary>
        private bool BlocksView(Collider collider)
        {
            foreach (Collider own in m_OwnColliders)
            {
                if (own == collider)
                {
                    return false;
                }
            }

            Transform player = PlayerTransform();
            if (player != null && collider.transform.IsChildOf(player))
            {
                return false;
            }

            // The guards' own bodies (GuardHitTarget, #3561) don't block it either.
            return collider.GetComponentInParent<PoliticalShift.Voters.VoterNpc>() == null
                   && collider.GetComponentInParent<PoliticalShift.Characters.CharacterAppearance>() == null
                   && collider.GetComponentInParent<GuardHitTarget>() == null;
        }

        private static Transform PlayerTransform()
        {
            GameManager manager = GameManager.Instance;
            return manager != null && manager.Player != null ? manager.Player.transform : null;
        }

        /// <summary>
        /// Being seen with a weapon in his hands costs the player suspicion (#3539), at most
        /// once every CountingSettings.SeenCooldownSeconds per guard. Standing in the view
        /// keeps costing while he stands there - slowly, so that walking past once is one
        /// charge and loitering with the hammer out is several.
        ///
        /// This is the first rung of the ladder: suspicion, then the taser when he actually
        /// swings in the view, then the arrest at full suspicion.
        /// </summary>
        private void Charge(bool seen)
        {
            m_SinceCharge += Time.deltaTime;
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsInMainMenu || manager.IsElectionOver || manager.IsPaused || manager.IsArrested)
            {
                return;
            }

            PoliticalShift.Counting.CountingSettings settings = manager.CountingSettings;
            if (settings == null || !GuardSeenRules.ChargesSuspicion(seen, m_SinceCharge, settings.SeenCooldownSeconds))
            {
                return;
            }

            m_SinceCharge = 0f;
            manager.Suspicion.Add(settings.SeenSuspicion);
        }

        /// <summary>The spawned player holds a weapon drawn right now - the hammer or the water pistol (#3548).</summary>
        private static bool PlayerBatDrawn()
        {
            GameManager manager = GameManager.Instance;
            return manager != null && PoliticalShift.Tools.PlayerWeapons.AnyDrawn(manager.Player);
        }

        /// <summary>The fan as a flat mesh just above the floor, in the colour of the moment.</summary>
        private void Draw()
        {
            GuardSightSettings settings = Settings;
            if (settings.Material == null || !m_HasFan)
            {
                SetVisible(false);
                return;
            }

            EnsureFanObject(settings.Material);
            int count = m_Distances.Length;
            if (m_Vertices.Length != count + 1)
            {
                m_Vertices = new Vector3[count + 1];
                var triangles = new int[(count - 1) * 3];
                for (int i = 0; i < count - 1; i++)
                {
                    triangles[i * 3] = 0;
                    triangles[i * 3 + 1] = i + 1;
                    triangles[i * 3 + 2] = i + 2;
                }

                m_Mesh.Clear();
                m_Mesh.vertices = m_Vertices;
                m_Mesh.triangles = triangles;
            }

            // Drawn in world space: the fan object sits at the world origin, unrotated.
            float y = transform.position.y + settings.FloorOffset;
            m_Vertices[0] = new Vector3(m_Origin.x, y, m_Origin.y);
            for (int i = 0; i < count; i++)
            {
                Vector2 end = GuardSightFan.RayEnd(m_Origin, m_Yaw, m_HalfAngle, m_Distances, i);
                m_Vertices[i + 1] = new Vector3(end.x, y, end.y);
            }

            m_Mesh.vertices = m_Vertices;
            m_Mesh.RecalculateBounds();

            // Red only while he sees the player as a threat; empty-handed in it the view stays faint.
            Color color = settings.IdleColor;
            if (SeesPlayer)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * settings.PulseSpeed * 2f * Mathf.PI);
                color = Color.Lerp(settings.AlertColor * new Color(1f, 1f, 1f, 0.6f), settings.AlertColor, pulse);
            }

            m_Block.SetColor(BaseColorId, color);
            m_Renderer.SetPropertyBlock(m_Block);
            SetVisible(true);
        }

        private void EnsureFanObject(Material material)
        {
            if (m_FanObject != null)
            {
                return;
            }

            // Not a child of the guard: he turns and walks, the fan is drawn in world space.
            m_FanObject = new GameObject($"{name} Sight");
            m_FanObject.hideFlags = HideFlags.DontSave;
            m_Mesh = new Mesh { name = "GuardSightFan" };
            m_Mesh.MarkDynamic();
            m_FanObject.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = m_FanObject.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.lightProbeUsage = LightProbeUsage.Off;
            m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            m_Block = new MaterialPropertyBlock();
            if (gameObject.scene.IsValid())
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(m_FanObject, gameObject.scene);
            }
        }

        /// <summary>
        /// He was attacked himself (#3561, GuardHitTarget): the "!" and the stern face for
        /// <paramref name="seconds"/>, at once and whichever way he looks.
        /// </summary>
        public void Alarm(float seconds)
        {
            m_AlarmUntil = Mathf.Max(m_AlarmUntil, Time.time + Mathf.Max(0f, seconds));
            ShowSeen(true);
        }

        /// <summary>
        /// Where the alert of the "!" is heard from (#3591): about the height of his head, this far
        /// above his eyes - it follows his size with the eye height (#3690).
        /// </summary>
        private const float SpottedAboveEyes = 0.35f;

        /// <summary>The "!" over his head and the stern face while he sees the player - only on a change.</summary>
        private void ShowSeen(bool seen)
        {
            if (seen == m_ShowsSeen)
            {
                return;
            }

            PoliticalShift.Characters.CharacterFace face = m_Appearance != null ? m_Appearance.Face : null;
            if (face == null)
            {
                return;
            }

            m_ShowsSeen = seen;

            // The "!" comes with a short alert over his head (#3591).
            if (seen)
            {
                PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.Spotted, transform.position + Vector3.up * (Settings.EyeHeight + SpottedAboveEyes));
            }

            if (!m_ExclaimLifted && face.Bones != null && face.Bones.Exclaim != null)
            {
                // The sign sits just over the bare head; a cap would hide it.
                face.Bones.Exclaim.localPosition += Vector3.up * Settings.ExclaimLift;
                m_ExclaimLifted = true;
            }

            face.Show(GuardSeenRules.FaceFor(seen), PoliticalShift.Characters.EyeShape.Normal, GuardSeenRules.EffectsFor(seen), false);
        }

        private void SetVisible(bool visible)
        {
            if (m_FanObject != null && m_FanObject.activeSelf != visible)
            {
                m_FanObject.SetActive(visible);
            }
        }

        #endregion
    }
}
