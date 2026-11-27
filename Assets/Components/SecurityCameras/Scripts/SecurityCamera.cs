using System;
using UnityEngine;

namespace SecurityCameras
{
    /**
     * A surveillance camera whose picture is shown on screens (monitors in the scene).
     *
     * The camera renders into its own small RenderTexture, which is put on the screens'
     * renderers as base map and emission map (by MaterialPropertyBlock, so the screen
     * materials stay shared). The camera never renders by itself: its
     * SecurityCameraNetwork switches it on for single frames, one camera at a time.
     *
     * Give the screens a material with emission on and a placeholder texture ("no
     * signal"): that is what they show in the editor and while the camera is off.
     */
    [RequireComponent(typeof(Camera))]
    public class SecurityCamera : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");

        [Tooltip("Size of the picture in pixels. Small is cheap and looks like CCTV.")]
        [SerializeField]
        private Vector2Int m_Resolution = new Vector2Int(256, 144);

        [Tooltip("Renderers that show the picture (their first material).")]
        [SerializeField]
        private Renderer[] m_Screens = Array.Empty<Renderer>();

        private Camera m_Camera;
        private RenderTexture m_Texture;
        private MaterialPropertyBlock m_Block;

        /// <summary>The picture, or null while the camera is disabled.</summary>
        public RenderTexture Picture => m_Texture;

        public Vector2Int Resolution => m_Resolution;

        private void Awake()
        {
            m_Camera = GetComponent<Camera>();
            m_Camera.enabled = false;
        }

        private void OnEnable()
        {
            if (m_Camera == null)
                m_Camera = GetComponent<Camera>();

            Vector2Int size = ClampResolution(m_Resolution);
            m_Texture = new RenderTexture(size.x, size.y, 16)
            {
                name = name + " Picture",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            m_Texture.Create();
            m_Camera.targetTexture = m_Texture;
            m_Camera.enabled = false;

            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            m_Block.SetTexture(BaseMapId, m_Texture);
            m_Block.SetTexture(EmissionMapId, m_Texture);
            foreach (Renderer screen in m_Screens)
            {
                if (screen != null)
                    screen.SetPropertyBlock(m_Block);
            }
        }

        private void OnDisable()
        {
            foreach (Renderer screen in m_Screens)
            {
                if (screen != null)
                    screen.SetPropertyBlock(null);
            }

            if (m_Camera != null)
            {
                m_Camera.enabled = false;
                m_Camera.targetTexture = null;
            }

            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
                m_Texture = null;
            }
        }

        /// <summary>Switches the camera on (renders this frame) or off.</summary>
        public void SetRendering(bool on)
        {
            if (m_Camera != null)
                m_Camera.enabled = on && isActiveAndEnabled;
        }

        /// <summary>At least 16 x 16 and at most 2048 pixels per side.</summary>
        public static Vector2Int ClampResolution(Vector2Int resolution)
        {
            return new Vector2Int(Mathf.Clamp(resolution.x, 16, 2048), Mathf.Clamp(resolution.y, 16, 2048));
        }
    }
}
