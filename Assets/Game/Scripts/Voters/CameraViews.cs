using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>
    /// Whether something is in the view of a camera (#3563): inside the frustum of any enabled
    /// camera - the player's and the CCTV's. Unlike Renderer.isVisible a shadow cast into the
    /// view doesn't count, so a walker far down the sidewalk in the afternoon sun is not seen
    /// just because its shadow could fall into the picture. The frustums are worked out once a
    /// frame, however many ask.
    /// </summary>
    public static class CameraViews
    {
        private const int MaxCameras = 8;

        private static readonly Camera[] s_Cameras = new Camera[MaxCameras];
        private static readonly Plane[][] s_Planes = NewPlanes();
        private static int s_Count;
        private static int s_Frame = -1;

        /// <summary>True if <paramref name="bounds"/> lie (partly) inside the view of an enabled camera.</summary>
        public static bool AnySees(Bounds bounds)
        {
            if (s_Frame != Time.frameCount)
            {
                Refresh();
            }

            for (int i = 0; i < s_Count; i++)
            {
                if (GeometryUtility.TestPlanesAABB(s_Planes[i], bounds))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Reads the cameras' frustums again (done by AnySees once a frame).</summary>
        public static void Refresh()
        {
            s_Frame = Time.frameCount;
            // More cameras than places (not in this game): the allocating list, the first ones of it.
            Camera[] cameras = Camera.allCamerasCount > MaxCameras ? Camera.allCameras : s_Cameras;
            int count = cameras == s_Cameras ? Camera.GetAllCameras(s_Cameras) : cameras.Length;
            s_Count = 0;
            for (int i = 0; i < count && s_Count < MaxCameras; i++)
            {
                Camera camera = cameras[i];
                if (camera != null && camera.isActiveAndEnabled)
                {
                    GeometryUtility.CalculateFrustumPlanes(camera, s_Planes[s_Count++]);
                }
            }
        }

        private static Plane[][] NewPlanes()
        {
            var planes = new Plane[MaxCameras][];
            for (int i = 0; i < MaxCameras; i++)
            {
                planes[i] = new Plane[6];
            }

            return planes;
        }
    }
}
