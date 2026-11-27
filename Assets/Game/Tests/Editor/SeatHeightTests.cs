using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Seating;
using UnityEditor;
using UnityEngine;

/**
 * #3611: a figure sits on a seat by its Seat Height and Backrest Distance - so every seat in the
 * game has them, and they match the seat as it is drawn: rays against its meshes find the
 * surface right under the sit point and the front of the backrest behind it.
 */
public class SeatHeightTests
{
    private const float SurfaceTolerance = 0.02f;
    private const float BackrestTolerance = 0.03f;

    private static IEnumerable<(string prefab, Seat seat)> AllSeats()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (Seat seat in prefab.GetComponentsInChildren<Seat>(true))
                yield return (path, seat);
        }
    }

    [Test]
    public void EverySeat_HasItsSurfaceMeasured()
    {
        var seats = AllSeats().ToList();
        Assert.GreaterOrEqual(seats.Count, 6, "the benches outside and inside and the office chair");
        foreach ((string prefab, Seat seat) in seats)
            Assert.IsTrue(SeatRules.TakesSitters(seat.SeatHeight), $"{prefab}: {seat.name} has no Seat Height - no figure could sit on it");
    }

    [Test]
    public void EverySeat_HeightAndBackrest_MatchItsMeshes()
    {
        foreach ((string prefab, Seat source) in AllSeats())
        {
            GameObject copy = Object.Instantiate(source.gameObject);
            try
            {
                var seat = copy.GetComponent<Seat>();
                var colliders = new List<MeshCollider>();
                foreach (MeshFilter filter in copy.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null)
                        continue;
                    var meshCollider = filter.gameObject.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = filter.sharedMesh;
                    colliders.Add(meshCollider);
                }

                Physics.SyncTransforms();
                var so = new SerializedObject(seat);
                Transform point = so.FindProperty("m_SitPoint").objectReferenceValue as Transform ?? copy.transform;
                string label = $"{prefab}: {source.name}";

                // The surface: the highest point the rays down meet around the sit point (slats leave gaps).
                float top = float.NegativeInfinity;
                for (int f = -1; f <= 1; f++)
                {
                    for (int a = -1; a <= 1; a++)
                    {
                        Vector3 from = point.position + point.forward * (f * 0.1f) + point.right * (a * 0.15f) + Vector3.up * 3f;
                        if (Cast(colliders, new Ray(from, Vector3.down), 4f, out RaycastHit hit))
                            top = Mathf.Max(top, hit.point.y);
                    }
                }

                Assert.IsFalse(float.IsNegativeInfinity(top), $"{label}: no surface under the sit point");
                Assert.AreEqual(top - point.position.y, seat.SeatHeight, SurfaceTolerance, $"{label}: Seat Height");

                // The backrest: rays back from in front of the seat at back height.
                float nearest = float.PositiveInfinity;
                foreach (float height in new[] { 0.6f, 0.7f, 0.8f })
                {
                    Vector3 from = point.position + Vector3.up * height + point.forward * 0.6f;
                    if (Cast(colliders, new Ray(from, -point.forward), 1.2f, out RaycastHit hit))
                        nearest = Mathf.Min(nearest, hit.distance - 0.6f);
                }

                if (seat.BackrestDistance > 0f)
                    Assert.AreEqual(nearest, seat.BackrestDistance, BackrestTolerance, $"{label}: Backrest Distance");
                else
                    Assert.IsTrue(float.IsPositiveInfinity(nearest), $"{label}: has a backrest {nearest:0.00} m behind the sit point, but no Backrest Distance");
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }
    }

    private static bool Cast(List<MeshCollider> colliders, Ray ray, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool found = false;
        foreach (MeshCollider meshCollider in colliders)
        {
            if (meshCollider.Raycast(ray, out RaycastHit hit, distance) && (!found || hit.distance < nearest.distance))
            {
                nearest = hit;
                found = true;
            }
        }

        return found;
    }
}
