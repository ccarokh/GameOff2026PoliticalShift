using PoliticalShift.Characters;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoliticalShift.Menus
{
    /**
     * The turning preview of the character editor (#3666): the player's character idling on a
     * stand far below the scene (the live backdrop of the menu is loaded around the origin), lit
     * by two point lights of its own and filmed by a camera of its own into a RenderTexture that
     * the page shows. Only that camera renders the figure's layer down here; it renders only
     * while the page is shown.
     */
    public class CharacterPreview : MonoBehaviour
    {
        /// <summary>Where the stand is - far away from everything of the scenes.</summary>
        private static readonly Vector3 StandPosition = new(0f, -2000f, 0f);

        private const string LayerName = "MirrorOnly";
        private const float TurnSpeed = 24f;
        private const float CameraDistance = 7.4f;
        private const float LookHeight = 1.45f;

        private CharacterPartCatalog m_Catalog;
        private Camera m_Camera;
        private RenderTexture m_Texture;
        private Transform m_Stand;
        private CharacterAppearance m_Figure;
        private int m_Layer;
        private float m_Yaw;

        public RenderTexture Texture => m_Texture;

        /// <summary>The genome on the stand (for tests).</summary>
        public CharacterGenome Genome => m_Figure != null ? m_Figure.Genome : null;

        public static CharacterPreview Create(CharacterPartCatalog catalog, int width, int height)
        {
            var root = new GameObject("Character Preview");
            root.transform.position = StandPosition;
            var preview = root.AddComponent<CharacterPreview>();
            preview.m_Catalog = catalog;
            preview.m_Layer = Mathf.Max(0, LayerMask.NameToLayer(LayerName));
            preview.Build(width, height);
            return preview;
        }

        /// <summary>Shows <paramref name="genome"/> on the stand (built anew).</summary>
        public void Show(CharacterGenome genome)
        {
            if (m_Figure == null || genome == null)
                return;

            m_Figure.Apply(genome);
            m_Figure.BuildAvatar();
            foreach (Transform child in m_Figure.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = m_Layer;
            foreach (Renderer part in m_Figure.GetComponentsInChildren<Renderer>(true))
                part.shadowCastingMode = ShadowCastingMode.Off;
            foreach (Collider part in m_Figure.GetComponentsInChildren<Collider>(true))
                part.enabled = false;
        }

        /// <summary>Turns the stand by hand (degrees) on top of its own turning.</summary>
        public void Turn(float degrees)
        {
            m_Yaw += degrees;
        }

        /// <summary>Renders only while the page is up; it comes up with the face to the front.</summary>
        public void SetRendering(bool rendering)
        {
            if (m_Camera != null && rendering && !m_Camera.enabled)
                m_Yaw = 0f;
            if (m_Camera != null)
                m_Camera.enabled = rendering;
        }

        private void Build(int width, int height)
        {
            m_Texture = new RenderTexture(width, height, 24) { name = "Character Preview" };

            m_Stand = new GameObject("Stand").transform;
            m_Stand.SetParent(transform, false);

            var figure = new GameObject("Figure");
            figure.transform.SetParent(m_Stand, false);
            m_Figure = figure.AddComponent<CharacterAppearance>();
            m_Figure.Initialize(m_Catalog, 0);

            var cameraObject = new GameObject("Preview Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, LookHeight + 0.15f, CameraDistance);
            cameraObject.transform.LookAt(transform.TransformPoint(new Vector3(0f, LookHeight, 0f)));
            m_Camera = cameraObject.AddComponent<Camera>();
            m_Camera.targetTexture = m_Texture;
            m_Camera.cullingMask = 1 << m_Layer;
            m_Camera.clearFlags = CameraClearFlags.SolidColor;
            m_Camera.backgroundColor = new Color(0.07f, 0.09f, 0.14f, 1f);
            m_Camera.fieldOfView = 30f;
            m_Camera.nearClipPlane = 0.1f;
            m_Camera.farClipPlane = 30f;
            m_Camera.enabled = false;

            AddLight("Key Light", new Vector3(2.2f, 3.2f, 3.4f), 6f, new Color(1f, 0.96f, 0.9f));
            AddLight("Fill Light", new Vector3(-2.6f, 1.6f, 2.6f), 3f, new Color(0.8f, 0.86f, 1f));
            AddLight("Back Light", new Vector3(0f, 3f, -2.8f), 3f, Color.white);
        }

        private void AddLight(string lightName, Vector3 position, float intensity, Color color)
        {
            var lightObject = new GameObject(lightName);
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = position;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (m_Camera == null || !m_Camera.enabled)
                return;

            m_Yaw += TurnSpeed * Time.unscaledDeltaTime;
            m_Stand.localRotation = Quaternion.Euler(0f, m_Yaw, 0f);
        }

        private void OnDestroy()
        {
            if (m_Camera != null)
                m_Camera.targetTexture = null;
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
        }
    }
}
