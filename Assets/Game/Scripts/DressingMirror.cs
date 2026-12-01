using Interaction;
using Player;
using PoliticalShift.Characters;
using PoliticalShift.Tools;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Rendering;
using UnityEngine.UI;

/**
 * The dressing mirror in the storage room. After a booth visit the player is
 * recognized and the booths refuse him; pressing E here fades through black and he
 * wears the next of his costumes (GameManager.Disguise), unrecognized again. While
 * unrecognized the mirror offers nothing. With all costumes used up it shows "no
 * outfits left" (as do the booths).
 *
 * Above the mirror a counter shows costumes left / total (3/3 at the start, 0/3 =
 * none left). While changing, the
 * mirror mists over (a drifting noise quad just in front of the reflection) and
 * clears again shortly after the screen faded back in.
 *
 * The player has no body - he only exists in this mirror: a CharacterAppearance on
 * the MirrorOnly layer follows him with its eyes on the player camera (scaled to
 * the camera height, turned with his yaw) - his own character from the editor (#3666),
 * in the current costume: a costume changes the clothes and the headwear only. The player
 * camera doesn't render that layer, the mirror camera does.
 *
 * The mirror camera in turn leaves out the first-person layer (ToolModels.FirstPersonLayer,
 * #3552): the fists, the hammer and the guns in the player's view never float in the mirror.
 * Instead the figure holds the drawn weapon itself and moves with it (MirrorFigureWeapons) -
 * the guard and the punches of the fists, the hammer in both hands, a gun aimed. What the
 * weapons do in the room (the water stream, the darts, the splashes) is reflected as it is;
 * the glass itself is solid (the BoxCollider), so the stream splashes and the darts bounce
 * off it.
 *
 * The reflection is a camera of its own rendering into a RenderTexture shown
 * (unlit, U flipped) on the reflection quad. It sits at the player camera mirrored
 * on the mirror plane and looks straight through the mirror; its off-axis frustum
 * passes exactly through the edges of the quad, and an oblique near plane on the
 * mirror plane keeps the wall and everything behind it out of the picture. The mirror
 * camera never draws the reflection quad itself (#3694): it would read the texture it
 * renders into, a feedback loop WebGL rejects (GL_INVALID_OPERATION) - the near plane
 * only drops its pixels, the draw call still goes out. It only
 * renders while the mirror is in the player's view and close enough. No planar
 * reflection package, so it runs in WebGL as well.
 */
[DefaultExecutionOrder(100)] // After PlayerCamera.LateUpdate placed the player camera.
public class DressingMirror : Interactable
{
    private const string ErrorColor = "#FF5A4A";

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Mirror")]
    [Tooltip("The quad showing the reflection. It faces the room with its visible (-Z) side.")]
    [SerializeField]
    private Renderer m_Reflection;

    [SerializeField]
    private Vector2Int m_TextureSize = new(512, 1024);

    [Tooltip("The mirror camera only renders while the player camera is closer than this.")]
    [SerializeField, Min(0.5f)]
    private float m_MaxRenderDistance = 8f;

    [Tooltip("Moves the oblique near plane this far into the room, so the quad itself isn't drawn.")]
    [SerializeField, Min(0f)]
    private float m_ClipPlaneOffset = 0.02f;

    [Tooltip("Layer of the mirror figure - rendered by the mirror camera only.")]
    [SerializeField]
    private string m_MirrorLayer = "MirrorOnly";

    [Header("Fog")]
    [Tooltip("Transparent quad just in front of the reflection - mists over while changing clothes. Optional.")]
    [SerializeField]
    private Renderer m_Fog;

    [SerializeField, Range(0f, 1f)]
    private float m_FogOpacity = 0.9f;

    [Tooltip("Seconds the mirror stays fully misted after the costume changed (the screen fades back in meanwhile).")]
    [SerializeField, Min(0f)]
    private float m_FogHold = 0.4f;

    [Tooltip("Seconds the mist then takes to clear.")]
    [SerializeField, Min(0.01f)]
    private float m_FogClear = 1.8f;

    [Header("Figure")]
    [SerializeField]
    private CharacterPartCatalog m_Catalog;

    [Header("Guide")]
    [Tooltip("#3692: the yellow arrow over the mirror (a HintArrow), shown while the day guide sends the player to change clothes (DayGuide.AtMirror). Empty = no arrow.")]
    [SerializeField]
    private GameObject m_Arrow;

    [Header("Texts")]
    [Tooltip("Shows costumes left / total: 3/3 at the start, 0/3 = none left. Since #3627 the number on the sign over the mirror, under the word COSTUMES (a LocalizedLabels on the sign).")]
    [SerializeField]
    private TMPro.TMP_Text m_Counter;

    [SerializeField]
    private LocalizedString m_NoOutfitsReason = new(DefaultTable, "no_outfits_left");

    private string m_NoOutfitsReasonText = string.Empty;

    private DisguiseState m_Disguise;
    private Camera m_MirrorCamera;
    private RenderTexture m_Texture;
    private MaterialPropertyBlock m_Block;
    private CharacterAppearance m_Figure;
    private int m_FigureOutfit = int.MinValue;
    private Vector3 m_FigureEyes = new(0f, 1.6f, 0.45f);
    private Texture2D m_FogTexture;
    private MaterialPropertyBlock m_FogBlock;
    private float m_FogStart = float.NegativeInfinity;
    private int m_MirrorLayerIndex = -1;
    private int m_FirstPersonLayerIndex = -1;
    private MirrorFigureWeapons m_FigureWeapons;

    /// <summary>Whether the mirror camera rendered this frame (for tests and debugging).</summary>
    public bool IsRendering => m_MirrorCamera != null && m_MirrorCamera.enabled;

    public override string BlockedReason =>
        m_Disguise != null && m_Disguise.IsOutOfOutfits ? FormatError(m_NoOutfitsReasonText) : string.Empty;

    #region Public Methods

    /// <summary>Colors a blocked reason as an error (rich text); empty stays empty.</summary>
    public static string FormatError(string text)
    {
        return string.IsNullOrEmpty(text) ? string.Empty : $"<color={ErrorColor}>{text}</color>";
    }

    public override bool CanInteract(PlayerController player)
    {
        return base.CanInteract(player) && m_Disguise != null && m_Disguise.IsRecognized && m_Disguise.CostumesLeft > 0;
    }

    /// <summary>
    /// What the mirror camera renders (#3552): what the player camera renders
    /// (<paramref name="viewMask"/>) plus the mirror figure's layer, without the first-person
    /// layer. A negative layer (missing) is left alone.
    /// </summary>
    public static int MirrorMask(int viewMask, int mirrorLayer, int firstPersonLayer)
    {
        int mask = viewMask;
        if (mirrorLayer >= 0)
        {
            mask |= 1 << mirrorLayer;
        }

        if (firstPersonLayer >= 0)
        {
            mask &= ~(1 << firstPersonLayer);
        }

        return mask;
    }

    /// <summary>What the mirror figure holds right now (for tests and debugging).</summary>
    public MirrorFigureWeapons.Held FigureHolds => m_FigureWeapons != null ? m_FigureWeapons.Current : MirrorFigureWeapons.Held.Nothing;

    #endregion

    #region Protected Methods

    /// <summary>E was pressed at the mirror: put on the next costume while the screen is black.</summary>
    protected override void OnInteractionStarted(PlayerController player)
    {
        DisguiseState disguise = m_Disguise;
        player.FadeThroughBlack(() =>
        {
            // The day guide (#3692) has taught the mirror: no more "change clothes at the mirror".
            if (disguise.TryWearNext())
            {
                PoliticalShift.Savegame.SeenCards.MarkSeen(PoliticalShift.Shifts.DayGuide.MirrorLearntKey);
            }
        });
    }

    #endregion

    #region Unity Event Functions

    private void Reset()
    {
        // The hint (Interaction/change_clothes) is set on the DressingMirror prefab.
        Button = InteractionButton.Use;
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        if (m_NoOutfitsReason != null && !m_NoOutfitsReason.IsEmpty)
        {
            m_NoOutfitsReason.StringChanged += OnNoOutfitsReasonChanged;
        }

        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
    }

    protected override void OnDisable()
    {
        if (m_NoOutfitsReason != null)
        {
            m_NoOutfitsReason.StringChanged -= OnNoOutfitsReasonChanged;
        }

        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        if (m_Reflection != null)
        {
            m_Reflection.forceRenderingOff = false;
        }

        if (m_MirrorCamera != null)
        {
            m_MirrorCamera.enabled = false;
        }

        base.OnDisable();
    }

    private void Start()
    {
        m_MirrorLayerIndex = LayerMask.NameToLayer(m_MirrorLayer);
        if (m_MirrorLayerIndex < 0)
        {
            Debug.LogError($"{nameof(DressingMirror)}: layer '{m_MirrorLayer}' doesn't exist - the mirror figure would be visible everywhere.", this);
        }

        m_FirstPersonLayerIndex = LayerMask.NameToLayer(ToolModels.FirstPersonLayerName);

        // In Start, not OnEnable: the GameManager may not have run Awake yet when this enables.
        if (GameManager.Instance != null)
        {
            m_Disguise = GameManager.Instance.Disguise;
            m_Disguise.Changed += OnDisguiseChanged;
        }

        CreateMirrorCamera();
        CreateFog();
        CreateFigure();
        OnDisguiseChanged();
    }

    private void OnDestroy()
    {
        if (m_Disguise != null)
        {
            m_Disguise.Changed -= OnDisguiseChanged;
        }

        if (m_MirrorCamera != null)
        {
            m_MirrorCamera.targetTexture = null;
        }

        if (m_Texture != null)
        {
            m_Texture.Release();
            Destroy(m_Texture);
        }

        m_FigureWeapons?.Dispose();

        if (m_Figure != null)
        {
            Destroy(m_Figure.gameObject);
        }

        if (m_FogTexture != null)
        {
            Destroy(m_FogTexture);
        }
    }

    private void LateUpdate()
    {
        PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        Camera view = player != null && player.Camera != null ? player.Camera.ViewCamera : null;

        if (m_Figure != null)
        {
            m_Figure.gameObject.SetActive(player != null);
            if (player != null && view != null)
            {
                FollowPlayer(player, view.transform);
                m_FigureWeapons?.Tick(player, view.transform);
            }
        }

        UpdateFog();

        // The day guide (#3692): the arrow hangs while the yellow line sends the player here.
        bool arrow = PoliticalShift.Shifts.DayGuide.AtMirror(PoliticalShift.Shifts.PunchClock.Guide);
        if (m_Arrow != null && m_Arrow.activeSelf != arrow)
        {
            m_Arrow.SetActive(arrow);
        }

        bool render = view != null && ShouldRender(view);
        if (m_MirrorCamera != null)
        {
            if (render)
            {
                UpdateMirrorCamera(view);
            }

            m_MirrorCamera.enabled = render;
        }
    }

    #endregion

    #region Private Methods

    /// <summary>Takes the reflection quad out of the mirror camera's picture (#3694) - before culling, so no draw call reads the texture being rendered.</summary>
    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera == m_MirrorCamera && m_MirrorCamera != null && m_Reflection != null)
        {
            m_Reflection.forceRenderingOff = true;
        }
    }

    /// <summary>Shows the reflection quad again for every other camera.</summary>
    private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera == m_MirrorCamera && m_MirrorCamera != null && m_Reflection != null)
        {
            m_Reflection.forceRenderingOff = false;
        }
    }

    private void CreateMirrorCamera()
    {
        if (m_Reflection == null)
        {
            Debug.LogError($"{nameof(DressingMirror)}: no reflection renderer assigned.", this);
            return;
        }

        m_Texture = new RenderTexture(m_TextureSize.x, m_TextureSize.y, 24)
        {
            name = $"{name} Reflection",
        };

        var cameraObject = new GameObject("MirrorCamera");
        cameraObject.transform.SetParent(transform, false);
        m_MirrorCamera = cameraObject.AddComponent<Camera>();
        m_MirrorCamera.targetTexture = m_Texture;
        m_MirrorCamera.nearClipPlane = 0.01f;
        m_MirrorCamera.enabled = false;

        m_Block = new MaterialPropertyBlock();
        m_Reflection.GetPropertyBlock(m_Block);
        m_Block.SetTexture(BaseMapId, m_Texture);
        m_Reflection.SetPropertyBlock(m_Block);
    }

    private void CreateFigure()
    {
        if (m_Catalog == null)
        {
            Debug.LogError($"{nameof(DressingMirror)}: no character catalog assigned - no figure in the mirror.", this);
            return;
        }

        // Not below the mirror: it walks with the player.
        var figureObject = new GameObject("MirrorFigure");
        m_Figure = figureObject.AddComponent<CharacterAppearance>();
        m_Figure.Initialize(m_Catalog, 0);
        m_FigureWeapons = new MirrorFigureWeapons(m_Figure, m_MirrorLayerIndex);
    }

    private void OnDisguiseChanged()
    {
        if (m_Counter != null && m_Disguise != null)
        {
            m_Counter.text = $"{m_Disguise.CostumesLeft}/{m_Disguise.CostumeCount}";
        }

        int outfit = m_Disguise != null ? m_Disguise.CurrentOutfit : DisguiseState.OwnClothes;
        if (outfit == m_FigureOutfit)
        {
            return;
        }

        // A new costume, not the first look on Start: mist the mirror over the change.
        if (m_FigureOutfit != int.MinValue)
        {
            m_FogStart = Time.time;
        }

        m_FigureOutfit = outfit;

        if (m_Figure != null)
        {
            // The player's own character (#3666), in the costume - or in the clothes from the editor.
            m_Figure.Apply(PlayerCharacter.LookOf(m_Catalog, outfit));
            m_Figure.BuildAvatar();
            PrepareFigure();
            MeasureFigureEyes();
            m_FigureWeapons?.Rebuild(FigureVisual());
        }
    }

    /// <summary>A soft noise texture for the mist (made at runtime - no asset to import).</summary>
    private void CreateFog()
    {
        if (m_Fog == null)
        {
            return;
        }

        const int size = 128;
        m_FogTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = $"{name} Fog",
            // Mirrored repeats: no seams while the mist drifts.
            wrapMode = TextureWrapMode.Mirror,
            filterMode = FilterMode.Bilinear,
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;
                float n = 0.6f * Mathf.PerlinNoise(u * 3f, v * 3f) + 0.4f * Mathf.PerlinNoise(17.3f + u * 7f, 4.1f + v * 7f);
                byte alpha = (byte)(Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(n)) * 255f);
                pixels[y * size + x] = new Color32(235, 238, 240, alpha);
            }
        }

        m_FogTexture.SetPixels32(pixels);
        m_FogTexture.Apply(false, true);

        m_FogBlock = new MaterialPropertyBlock();
        m_Fog.enabled = false;
    }

    /// <summary>Fully misted for m_FogHold after the change, then clearing over m_FogClear; drifts slowly.</summary>
    private void UpdateFog()
    {
        if (m_Fog == null || m_FogTexture == null)
        {
            return;
        }

        float t = Time.time - m_FogStart;
        float alpha = m_FogOpacity * (1f - Mathf.SmoothStep(0f, 1f, (t - m_FogHold) / m_FogClear));
        bool visible = t >= 0f && alpha > 0.001f;
        m_Fog.enabled = visible;
        if (!visible)
        {
            return;
        }

        m_FogBlock.SetTexture(BaseMapId, m_FogTexture);
        m_FogBlock.SetColor(BaseColorId, new Color(1f, 1f, 1f, alpha));
        m_FogBlock.SetVector(BaseMapStId, new Vector4(1f, 2f, 0.03f * Mathf.Sin(t * 0.7f), -0.06f * t));
        m_Fog.SetPropertyBlock(m_FogBlock);
    }

    /// <summary>Puts the freshly built figure on the mirror layer, without shadows or colliders.</summary>
    private void PrepareFigure()
    {
        foreach (Transform child in m_Figure.GetComponentsInChildren<Transform>(true))
        {
            if (m_MirrorLayerIndex >= 0)
            {
                child.gameObject.layer = m_MirrorLayerIndex;
            }
        }

        foreach (Renderer figureRenderer in m_Figure.GetComponentsInChildren<Renderer>(true))
        {
            figureRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // It stands where the player stands - it must not push him or catch his interaction ray.
        foreach (Collider figureCollider in m_Figure.GetComponentsInChildren<Collider>(true))
        {
            figureCollider.enabled = false;
        }
    }

    /// <summary>
    /// Where the figure's eyes are in its own space (feet at the origin, facing +Z) -
    /// read from the eyes pivot CharacterAppearance builds. A figure without eyes gets
    /// a guess from its size.
    /// </summary>
    private void MeasureFigureEyes()
    {
        Transform visual = FigureVisual();

        // A human look hangs its face on the head bone (#3494), the kit look right under "Visual".
        Transform eyes = visual != null ? FindChild(visual, "Eyes") : null;
        if (eyes != null)
        {
            // In the figure's own space without its scale (the scale is set every frame from the camera height).
            Vector3 world = eyes.position - m_Figure.transform.position;
            Vector3 local = Quaternion.Inverse(m_Figure.transform.rotation) * world;
            float rootScale = m_Figure.transform.localScale.y;
            m_FigureEyes = rootScale > 1e-4f ? local / rootScale : local;
        }
        else
        {
            Vector3 scale = visual != null ? visual.localScale : Vector3.one;
            m_FigureEyes = new Vector3(0f, 1.6f * scale.y, 0.45f * scale.z);
        }
    }

    /// <summary>The figure's current "Visual" (the generated look with its animator).</summary>
    private Transform FigureVisual()
    {
        // Generate destroys the old "Visual" only at the end of the frame - the new one is the last.
        Transform visual = null;
        foreach (Transform child in m_Figure.transform)
        {
            if (child.name == "Visual")
            {
                visual = child;
            }
        }

        return visual;
    }

    /// <summary>The first transform called <paramref name="childName"/> below <paramref name="parent"/>, at any depth.</summary>
    private static Transform FindChild(Transform parent, string childName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child != parent && child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    /// <summary>
    /// Puts the figure's eyes onto the player camera: scaled to the camera height and
    /// moved back by its eye offset, turned with the player's yaw. That way the
    /// reflection looks out of its eyes, and its face stays inside the player's capsule
    /// - it can't reach through the mirror plane, where the oblique near plane would
    /// cut it open.
    /// </summary>
    private void FollowPlayer(PlayerController player, Transform view)
    {
        Vector3 feet = player.transform.position;
        // The standing eye height: crouched (#3570) the figure crouches instead of shrinking.
        float eyeHeight = view.position.y - feet.y + (player.Camera != null ? player.Camera.EyeDrop : 0f);
        float scale = m_FigureEyes.y > 0.01f ? Mathf.Clamp(eyeHeight / m_FigureEyes.y, 0.5f, 1.5f) : 1f;

        Quaternion yaw = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
        Vector3 eyes = new Vector3(view.position.x, feet.y, view.position.z);
        Vector3 position = eyes - yaw * new Vector3(m_FigureEyes.x, 0f, m_FigureEyes.z) * scale;

        m_Figure.transform.SetPositionAndRotation(position, yaw);
        m_Figure.transform.localScale = Vector3.one * scale;
    }

    private Vector3 MirrorNormal => -m_Reflection.transform.forward;

    /// <summary>The mirror is in the player camera's view, in front of it and close enough.</summary>
    private bool ShouldRender(Camera view)
    {
        if (m_Reflection == null || !m_Reflection.enabled || !m_Reflection.gameObject.activeInHierarchy)
        {
            return false;
        }

        Vector3 eye = view.transform.position;
        Vector3 center = m_Reflection.transform.position;
        if ((eye - center).sqrMagnitude > m_MaxRenderDistance * m_MaxRenderDistance)
        {
            return false;
        }

        // Behind the mirror there is nothing to reflect.
        if (Vector3.Dot(eye - center, MirrorNormal) <= 0.01f)
        {
            return false;
        }

        // Same test the renderer's isVisible stands for, but for the player camera only -
        // isVisible would also count the scene view and the mirror camera itself.
        return GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(view), m_Reflection.bounds);
    }

    private void UpdateMirrorCamera(Camera view)
    {
        Transform quad = m_Reflection.transform;
        Vector3 normal = MirrorNormal;
        Vector3 planePoint = quad.position;

        // The player camera mirrored on the mirror plane, looking straight through the mirror.
        Vector3 eye = view.transform.position;
        Vector3 mirroredEye = eye - 2f * Vector3.Dot(eye - planePoint, normal) * normal;
        Transform cameraTransform = m_MirrorCamera.transform;
        cameraTransform.SetPositionAndRotation(mirroredEye, Quaternion.LookRotation(normal, quad.up));

        m_MirrorCamera.cullingMask = MirrorMask(view.cullingMask, m_MirrorLayerIndex, m_FirstPersonLayerIndex);
        m_MirrorCamera.clearFlags = view.clearFlags;
        m_MirrorCamera.backgroundColor = view.backgroundColor;
        m_MirrorCamera.farClipPlane = view.farClipPlane;

        // Off-axis frustum through the quad's corners (they all lie at the same depth).
        float near = m_MirrorCamera.nearClipPlane;
        float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
        float depth = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = quad.TransformPoint(new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, 0f));
            Vector3 local = cameraTransform.InverseTransformPoint(corner);
            depth = Mathf.Max(local.z, 0.001f);
            left = Mathf.Min(left, local.x / depth);
            right = Mathf.Max(right, local.x / depth);
            bottom = Mathf.Min(bottom, local.y / depth);
            top = Mathf.Max(top, local.y / depth);
        }

        Matrix4x4 projection = Matrix4x4.Frustum(left * near, right * near, bottom * near, top * near, near, m_MirrorCamera.farClipPlane);
        m_MirrorCamera.projectionMatrix = projection;
        // Culling with the plain frustum: the oblique matrix distorts the far plane.
        m_MirrorCamera.cullingMatrix = projection * m_MirrorCamera.worldToCameraMatrix;
        m_MirrorCamera.projectionMatrix = m_MirrorCamera.CalculateObliqueMatrix(CameraSpacePlane(planePoint, normal));
    }

    /// <summary>The mirror plane (shifted by the clip offset into the room) in the mirror camera's space.</summary>
    private Vector4 CameraSpacePlane(Vector3 planePoint, Vector3 normal)
    {
        Matrix4x4 worldToCamera = m_MirrorCamera.worldToCameraMatrix;
        Vector3 cameraPoint = worldToCamera.MultiplyPoint(planePoint + normal * m_ClipPlaneOffset);
        Vector3 cameraNormal = worldToCamera.MultiplyVector(normal).normalized;
        return new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z, -Vector3.Dot(cameraPoint, cameraNormal));
    }

    private void OnNoOutfitsReasonChanged(string value)
    {
        m_NoOutfitsReasonText = value ?? string.Empty;
    }

    #endregion
}
