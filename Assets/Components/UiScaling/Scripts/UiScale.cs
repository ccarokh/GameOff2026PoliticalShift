using UnityEngine;
using UnityEngine.UI;

namespace UiScaling
{
    /**
     * The one CanvasScaler setting of every screen-space UI in the game (#3490), so all
     * of it scales the same way on every resolution and aspect ratio - menus, HUD,
     * mini game, end screen and the overlays made in code alike.
     *
     * Scale With Screen Size from a reference of 1920 x 1080 with Expand: the canvas is
     * at least 1920 x 1080 units in both directions, whatever the window. A layout that
     * fits into 1920 x 1080 (anchored to the edges or the middle) therefore never runs
     * over the edge; on other aspect ratios there is only extra room - on 16:10 / 4:3 at
     * the top and bottom, on 21:9 at the sides. The canvas follows a window resize at
     * once (the CanvasScaler updates every frame).
     *
     * Prefabs and scenes carry a CanvasScaler with these values (a test checks that);
     * canvases made in code call Apply.
     */
    public static class UiScale
    {
        /// <summary>The screen size every screen-space layout is made for (canvas units).</summary>
        public static readonly Vector2 ReferenceResolution = new(1920f, 1080f);

        /// <summary>Expand: never smaller than the reference in either direction - nothing runs over the edge.</summary>
        public const CanvasScaler.ScreenMatchMode MatchMode = CanvasScaler.ScreenMatchMode.Expand;

        /// <summary>
        /// Gives the screen-space canvas <paramref name="canvas"/> the shared scaler setting,
        /// adding the CanvasScaler if it has none. World-space canvases are left alone.
        /// </summary>
        public static CanvasScaler Apply(Canvas canvas)
        {
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace)
            {
                return null;
            }

            if (!canvas.TryGetComponent(out CanvasScaler scaler))
            {
                scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            }

            Configure(scaler);
            return scaler;
        }

        /// <summary>Sets <paramref name="scaler"/> to the shared setting.</summary>
        public static void Configure(CanvasScaler scaler)
        {
            if (scaler == null)
            {
                return;
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = MatchMode;
            scaler.referencePixelsPerUnit = 100f;
        }

        /// <summary>Whether <paramref name="scaler"/> has the shared setting.</summary>
        public static bool IsConfigured(CanvasScaler scaler)
        {
            return scaler != null
                   && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                   && scaler.referenceResolution == ReferenceResolution
                   && scaler.screenMatchMode == MatchMode;
        }

        /// <summary>Screen pixels per canvas unit on a screen of <paramref name="screen"/> pixels (what Expand computes).</summary>
        public static float ScaleFactor(Vector2 screen)
        {
            if (screen.x <= 0f || screen.y <= 0f)
            {
                return 1f;
            }

            return Mathf.Min(screen.x / ReferenceResolution.x, screen.y / ReferenceResolution.y);
        }

        /// <summary>The size of the canvas in canvas units on a screen of <paramref name="screen"/> pixels.</summary>
        public static Vector2 CanvasSize(Vector2 screen)
        {
            return screen / ScaleFactor(screen);
        }
    }
}
