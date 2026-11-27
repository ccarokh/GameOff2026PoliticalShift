using System;
using TMPro;
using UnityEngine;

namespace Recolor
{
    /**
     * Renders a UI layout once into a texture - for signs and billboards whose lettering and
     * colours are only known while playing (a name, a localized line, a party colour), but that
     * must stay ordinary lit surfaces of the world: the texture goes into a copy of the sign's
     * material, so the sign is lit, shaded and dark at night like before.
     *
     * The layout is built by the caller on a canvas the size of the texture (one unit = one
     * pixel, origin bottom left), drawn by a camera of its own on one layer, far below the world,
     * and taken apart again in the same frame. The texture belongs to the caller.
     */
    public static class UiSnapshot
    {
        /// <summary>Layer the snapshot is drawn on: nothing else is on it while it renders.</summary>
        public const int DefaultLayer = 31;

        /// <summary>
        /// A <paramref name="width"/> x <paramref name="height"/> texture of the layout that
        /// <paramref name="build"/> puts on the canvas it is handed, over <paramref name="background"/>.
        /// With <paramref name="mipmaps"/> it stays sharp at a distance (signs seen across the street).
        /// </summary>
        public static Texture2D Render(int width, int height, Color background, Action<RectTransform> build,
            bool mipmaps = true, int layer = DefaultLayer)
        {
            var root = new GameObject("UiSnapshot") { layer = layer };
            root.transform.position = new Vector3(0f, -10000f, 0f);

            var cameraObject = new GameObject("Camera") { layer = layer };
            cameraObject.transform.SetParent(root.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.cullingMask = 1 << layer;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 10f;
            camera.allowHDR = false;
            camera.allowMSAA = false;

            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;

            var canvasObject = new GameObject("Canvas", typeof(RectTransform)) { layer = layer };
            canvasObject.transform.SetParent(root.transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;

            Texture2D texture;
            try
            {
                build((RectTransform)canvasObject.transform);

                Canvas.ForceUpdateCanvases();
                foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true))
                {
                    text.ForceMeshUpdate(true, true);
                }

                Canvas.ForceUpdateCanvases();
                SetLayer(canvasObject.transform, layer);
                camera.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                texture = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps, false)
                {
                    name = "UiSnapshot",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 4,
                };
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, mipmaps);
                texture.Apply(mipmaps, false);
                RenderTexture.active = previous;
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                root.SetActive(false);
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(root);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            return texture;
        }

        private static void SetLayer(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            foreach (Transform child in transform)
            {
                SetLayer(child, layer);
            }
        }
    }
}
