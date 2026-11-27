using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /**
     * The geometry of a guard's view (#3530), on the floor plan (x, z of the world as x, y):
     * a fan of rays from his position, spread evenly over his view, each as long as the
     * way to the next wall (at most his range). The fan is a polygon - the origin and the
     * end points of the rays - and the same polygon is drawn on the floor and decides
     * whether he sees the player. Nothing outside of what is drawn counts.
     *
     * Pure C#, no scene objects: tested in GuardSightFanTests.
     */
    public static class GuardSightFan
    {
        /// <summary>Heading (degrees, 0 = +z, 90 = +x) of ray <paramref name="index"/> of <paramref name="count"/>, from the left edge to the right.</summary>
        public static float RayYaw(float facingYaw, float halfAngle, int index, int count)
        {
            if (count < 2)
            {
                return facingYaw;
            }

            return facingYaw - halfAngle + 2f * halfAngle * index / (count - 1);
        }

        /// <summary>Unit direction on the floor plan for a heading.</summary>
        public static Vector2 Direction(float yaw)
        {
            float radians = yaw * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        /// <summary>The end point of ray <paramref name="index"/> on the floor plan.</summary>
        public static Vector2 RayEnd(Vector2 origin, float facingYaw, float halfAngle, IReadOnlyList<float> distances, int index)
        {
            return origin + Direction(RayYaw(facingYaw, halfAngle, index, distances.Count)) * distances[index];
        }

        /// <summary>
        /// Whether <paramref name="point"/> lies in the fan: within the view to either side
        /// and on the near side of the edge between the two rays it lies between - exactly
        /// the triangles drawn on the floor.
        /// </summary>
        public static bool Contains(Vector2 origin, float facingYaw, float halfAngle, IReadOnlyList<float> distances, Vector2 point)
        {
            int count = distances?.Count ?? 0;
            if (count < 2)
            {
                return false;
            }

            Vector2 offset = point - origin;
            if (offset.sqrMagnitude < 1e-6f)
            {
                return true;
            }

            float heading = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
            float angle = Mathf.DeltaAngle(facingYaw, heading);
            if (Mathf.Abs(angle) > halfAngle)
            {
                return false;
            }

            float slot = (angle + halfAngle) / (2f * halfAngle) * (count - 1);
            int left = Mathf.Clamp(Mathf.FloorToInt(slot), 0, count - 2);
            Vector2 a = RayEnd(origin, facingYaw, halfAngle, distances, left);
            Vector2 b = RayEnd(origin, facingYaw, halfAngle, distances, left + 1);

            // The point is between both rays; it is in their triangle if it lies on the
            // same side of the far edge a-b as the origin (on the edge counts as in).
            float pointSide = Cross(b - a, point - a);
            float originSide = Cross(b - a, origin - a);
            return pointSide * originSide >= 0f || Mathf.Abs(pointSide) < 1e-5f;
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
    }
}
