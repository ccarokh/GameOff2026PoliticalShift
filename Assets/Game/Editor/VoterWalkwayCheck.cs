using System.Collections.Generic;
using System.Linq;
using System.Text;
using PoliticalShift.Voters;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/**
 * Walks every way of the voters the way their NavMeshAgent does (#3587) and measures how much
 * room a body has along it: from the street ends through the gate to the queue, from the front
 * of the queue to every booth, from every booth out of the building and home, and from place to
 * place in the queues. A stretch where the widest body would touch a wall or a door frame is a
 * problem - the agent itself stays on the NavMesh, but the NavMesh is only cut back by its baked
 * radius, and a voter switches to its next waypoint a little before it reaches the current one.
 *
 * The walk follows VoterNpc: a waypoint counts as passed at WaypointReach, and from there the
 * agent plans its path to the next one on the NavMesh. Walls are what AgentWallGuard keeps a body
 * out of, except the booth a voter steps into at the end. The leaves of the swing doors
 * (Doors.Door) are left out of the NavMesh, so they count where they stand open: towards the
 * inside - as an unlocked door stands, and as it opens for a walker from outside - and, for a
 * walker that starts inside, also towards the outside (a locked door swings away from it).
 *
 * Used by the EditMode test VoterWalkwayTests and by Tools > Political Shift > Check Voter Walkways.
 */
public static class VoterWalkwayCheck
{
    /// <summary>Distance between two measuring points along a walk (m).</summary>
    public const float Step = 0.05f;

    /// <summary>The way into a booth's own walls: its last stretch is not measured against that booth (m).</summary>
    public const float BoothApproach = 1.2f;

    private const string ScenePath = "Assets/Game/Scenes/GameScene.unity";

    /// <summary>The leaves of every swing door as they stand open to either side, as plain colliders (see Dispose).</summary>
    public class OpenLeaves : System.IDisposable
    {
        public readonly List<(Doors.Door Door, GameObject Inward, GameObject Outward)> Entries = new();

        /// <summary>Puts every door open towards the inside, and towards the outside those that <paramref name="from"/> is inside of.</summary>
        public bool Set(Vector3 from)
        {
            bool outward = false;
            foreach ((Doors.Door door, GameObject inward, GameObject outwards) in Entries)
            {
                bool inside = Doors.Door.IsInsideAt(door.transform.InverseTransformPoint(from));
                inward.SetActive(!inside);
                outwards.SetActive(inside);
                outward |= inside;
            }

            Physics.SyncTransforms();
            return outward;
        }

        /// <summary>Every door open towards the inside.</summary>
        public void SetInward()
        {
            foreach ((Doors.Door _, GameObject inward, GameObject outwards) in Entries)
            {
                inward.SetActive(true);
                outwards.SetActive(false);
            }

            Physics.SyncTransforms();
        }

        public void Dispose()
        {
            foreach ((Doors.Door _, GameObject inward, GameObject outwards) in Entries)
            {
                Object.DestroyImmediate(inward);
                Object.DestroyImmediate(outwards);
            }

            Entries.Clear();
            Physics.SyncTransforms();
        }
    }

    /// <summary>One way a voter walks: its name, the points it heads for in order and the booth it steps into, if any.</summary>
    public class Walk
    {
        public string Name;
        public List<Vector3> Points = new();
        public Component Booth;
    }

    /// <summary>The narrowest point of one walk.</summary>
    public struct Narrowest
    {
        public string Walk;
        public Vector3 At;
        public float Clearance;
        public string Collider;
        public float Length;
    }

    [MenuItem("Tools/Political Shift/Check Voter Walkways (#3587)")]
    public static void CheckFromMenu()
    {
        var spawner = Object.FindFirstObjectByType<VoterSpawner>();
        var route = Object.FindFirstObjectByType<VoterRoute>();
        if (spawner == null || route == null)
        {
            Debug.LogWarning($"{nameof(VoterWalkwayCheck)}: open {ScenePath} first.");
            return;
        }

        float radius = WidestBodyRadius(spawner);
        List<Narrowest> results;
        using (OpenLeaves leaves = BuildOpenLeaves())
        {
            results = Measure(spawner, route, radius, leaves);
        }

        spawner.GetComponent<NavMeshSurface>().RemoveData();
        var text = new StringBuilder($"{nameof(VoterWalkwayCheck)}: widest body radius {radius:0.00} m\n");
        foreach (Narrowest result in results.OrderBy(r => r.Clearance))
        {
            text.AppendLine(Describe(result, radius));
        }

        Debug.Log(text.ToString());
    }

    /// <summary>Half the width of the widest voter the spawner makes (m).</summary>
    public static float WidestBodyRadius(VoterSpawner spawner)
    {
        SerializedProperty width = new SerializedObject(spawner).FindProperty("m_BodySize.Width");
        return width != null ? Mathf.Max(width.vector2Value.x, width.vector2Value.y) * 0.5f : VoterBodySize.Default.Width.y * 0.5f;
    }

    public static string Describe(Narrowest result, float radius)
    {
        string verdict = result.Clearance + 0.0001f >= radius ? "ok" : "TOO NARROW";
        return $"{verdict,-10} {result.Walk}: {result.Clearance:0.000} m at {result.At:F2} next to {result.Collider} ({result.Length:0.0} m walked)";
    }

    /// <summary>
    /// Builds the NavMesh of the spawner's surface and measures every walk. The NavMesh stays
    /// (NavMeshSurface.RemoveData takes it away again).
    /// </summary>
    public static List<Narrowest> Measure(VoterSpawner spawner, VoterRoute route, float radius, OpenLeaves leaves)
    {
        BuildNavMesh(spawner);
        Physics.SyncTransforms();
        var results = new List<Narrowest>();
        foreach (Walk walk in Walks(spawner, route))
        {
            results.Add(Measure(walk, radius + 0.15f, leaves));
        }

        return results;
    }

    /// <summary>Measures <paramref name="walk"/> with the doors open inwards and, if it starts inside one, open outwards too; the narrower wins.</summary>
    public static Narrowest Measure(Walk walk, float searchRadius, OpenLeaves leaves)
    {
        if (leaves == null || walk.Points.Count == 0)
        {
            return Measure(walk, searchRadius);
        }

        leaves.SetInward();
        Narrowest narrowest = Measure(walk, searchRadius);
        if (leaves.Set(walk.Points[0]))
        {
            Narrowest outward = Measure(walk, searchRadius);
            if (outward.Clearance < narrowest.Clearance)
            {
                narrowest = outward;
            }
        }

        leaves.SetInward();
        return narrowest;
    }

    /// <summary>
    /// Copies of the leaf colliders of every swing door in the open scenes, open towards the inside
    /// and towards the outside (both inactive until OpenLeaves.Set). The doors stay as they are.
    /// </summary>
    public static OpenLeaves BuildOpenLeaves()
    {
        var leaves = new OpenLeaves();
        foreach (Doors.Door door in Object.FindObjectsByType<Doors.Door>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
        {
            leaves.Entries.Add((door, OpenCopy(door, 1f), OpenCopy(door, -1f)));
        }

        return leaves;
    }

    // The leaf colliders of door, swung open by sign (+1 inwards), as copies in one inactive object.
    private static GameObject OpenCopy(Doors.Door door, float sign)
    {
        var root = new GameObject($"{door.name} open {(sign > 0f ? "in" : "out")} (#3587 check)") { hideFlags = HideFlags.DontSave };
        root.SetActive(false);
        SerializedProperty list = new SerializedObject(door).FindProperty("m_Leaves");
        for (int i = 0; list != null && i < list.arraySize; i++)
        {
            SerializedProperty leaf = list.GetArrayElementAtIndex(i);
            var hinge = leaf.FindPropertyRelative("Hinge").objectReferenceValue as Transform;
            if (hinge == null)
            {
                continue;
            }

            Quaternion closed = hinge.localRotation;
            hinge.localRotation = closed * Quaternion.Euler(0f, leaf.FindPropertyRelative("OpenAngle").floatValue * sign, 0f);
            foreach (BoxCollider box in hinge.GetComponentsInChildren<BoxCollider>())
            {
                var copy = new GameObject(box.name) { hideFlags = HideFlags.DontSave };
                copy.transform.SetParent(root.transform, false);
                copy.transform.SetPositionAndRotation(box.transform.position, box.transform.rotation);
                copy.transform.localScale = box.transform.lossyScale;
                BoxCollider collider = copy.AddComponent<BoxCollider>();
                collider.center = box.center;
                collider.size = box.size;
            }

            hinge.localRotation = closed;
        }

        return root;
    }

    /// <summary>The NavMesh of the level, as VoterSpawner.BuildNavMesh makes it at runtime (without the player).</summary>
    public static void BuildNavMesh(VoterSpawner spawner)
    {
        var surface = spawner.GetComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        var added = new List<NavMeshModifier>();
        foreach (Player.PlayerController player in Object.FindObjectsByType<Player.PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!player.TryGetComponent(out NavMeshModifier _))
            {
                NavMeshModifier modifier = player.gameObject.AddComponent<NavMeshModifier>();
                modifier.ignoreFromBuild = true;
                modifier.applyToChildren = true;
                added.Add(modifier);
            }
        }

        surface.BuildNavMesh();
        foreach (NavMeshModifier modifier in added)
        {
            Object.DestroyImmediate(modifier);
        }
    }

    /// <summary>Every way the voters walk, as VoterSpawner and VoterNpc put them together.</summary>
    public static List<Walk> Walks(VoterSpawner spawner, VoterRoute route)
    {
        var walks = new List<Walk>();
        var serialized = new SerializedObject(spawner);
        List<Transform> queue = Places(serialized.FindProperty("m_QueuePlaces"));
        List<Transform> outside = Places(serialized.FindProperty("m_OutsidePlaces"));
        List<Transform> street = Places(serialized.FindProperty("m_StreetPlaces"));
        Vector3 spawn = spawner.SpawnPoint.position;
        Vector3 gate = route.StreetToEntrance.Count > 0 ? route.StreetToEntrance[0] : spawn;

        // In: along the sidewalk to the gate, through it and the door to the back of the queue.
        foreach (Transform end in spawner.StreetEnds)
        {
            if (end == null)
            {
                continue;
            }

            List<Vector3> sidewalk = VoterSpawner.WayTo(end);
            sidewalk.Reverse();
            var walk = new Walk { Name = $"in from {end.name}" };
            walk.Points.Add(end.position);
            walk.Points.AddRange(sidewalk);
            walk.Points.Add(gate);
            walk.Points.AddRange(route.StreetToEntrance);
            walk.Points.Add(spawn);
            walk.Points.AddRange(route.EntranceToQueue);
            if (queue.Count > 0)
            {
                walk.Points.Add(queue[queue.Count - 1].position);
            }

            walks.Add(walk);
        }

        if (spawner.StreetEnds.Count == 0)
        {
            var walk = new Walk { Name = "in from the spawn point" };
            walk.Points.Add(spawn);
            walk.Points.AddRange(route.EntranceToQueue);
            if (queue.Count > 0)
            {
                walk.Points.Add(queue[queue.Count - 1].position);
            }

            walks.Add(walk);
        }

        // Moving up in the queues and the line in front of the gate.
        AddMovingUp(walks, "queue", queue);
        AddMovingUp(walks, "outside", outside);
        AddMovingUp(walks, "street line", street);

        // From the front of the queue into every booth, and from every booth out and home.
        Vector3 front = queue.Count > 0 ? queue[0].position : spawn;
        foreach (VotingBooth booth in Object.FindObjectsByType<VotingBooth>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
        {
            var walk = new Walk { Name = $"queue -> {Path(booth.transform)}", Booth = booth };
            walk.Points.Add(front);
            AddFrom(walk.Points, front, route.QueueToVoting);
            walk.Points.Add(booth.VoterStandPosition);
            walks.Add(walk);

            IReadOnlyList<Transform> homes = spawner.StreetEnds.Count > 0 ? spawner.StreetEnds : new[] { spawner.LeavePoint };
            foreach (Transform home in homes)
            {
                if (home == null)
                {
                    continue;
                }

                var exit = new Walk { Name = $"{Path(booth.transform)} -> out to {home.name}", Booth = booth };
                exit.Points.Add(booth.VoterStandPosition);
                List<Vector3> way = VoterRoute.Join(route.ExitWalkway, spawner.StreetEnds.Count > 0 ? VoterSpawner.WayTo(home) : null);
                AddFrom(exit.Points, booth.VoterStandPosition, way);
                if (spawner.StreetEnds.Count == 0)
                {
                    exit.Points.Add(home.position);
                }

                walks.Add(exit);
            }
        }

        return walks;
    }

    /// <summary>Walks <paramref name="walk"/> as the agent does and finds its narrowest point.</summary>
    public static Narrowest Measure(Walk walk, float searchRadius)
    {
        List<Vector3> line = AgentLine(walk.Points);
        var narrowest = new Narrowest { Walk = walk.Name, Clearance = float.MaxValue, Collider = "-" };
        float walked = 0f;
        float total = Length(line);
        Vector3 end = walk.Points.Count > 0 ? walk.Points[walk.Points.Count - 1] : Vector3.zero;
        for (int i = 1; i < line.Count; i++)
        {
            Vector3 a = line[i - 1];
            Vector3 b = line[i];
            float length = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / Step));
            for (int s = 0; s <= steps; s++)
            {
                Vector3 at = Vector3.Lerp(a, b, s / (float)steps);
                float along = walked + length * s / steps;
                bool nearBooth = walk.Booth != null && (along < BoothApproach || total - along < BoothApproach || VoterRoute.Flat(at, end) < BoothApproach);
                float clearance = Clearance(at, searchRadius, nearBooth ? walk.Booth : null, out Collider nearest);
                if (clearance < narrowest.Clearance)
                {
                    narrowest.Clearance = clearance;
                    narrowest.At = at;
                    narrowest.Collider = nearest != null ? Path(nearest.transform) : "-";
                    narrowest.Length = along;
                }
            }

            walked += length;
        }

        return narrowest;
    }

    /// <summary>
    /// The line the agent's centre follows: the NavMesh path to each point in turn, switching to
    /// the next one at WaypointReach of the current one (VoterNpc), the last one reached in full.
    /// </summary>
    public static List<Vector3> AgentLine(IReadOnlyList<Vector3> points)
    {
        var line = new List<Vector3>();
        if (points == null || points.Count == 0)
        {
            return line;
        }

        Vector3 at = OnMesh(points[0]);
        line.Add(at);
        var path = new NavMeshPath();
        for (int i = 1; i < points.Count; i++)
        {
            Vector3 target = OnMesh(points[i]);
            if (!NavMesh.CalculatePath(at, target, NavMesh.AllAreas, path) || path.corners.Length == 0)
            {
                line.Add(target);
                at = target;
                continue;
            }

            Vector3[] corners = path.corners;
            bool last = i == points.Count - 1;
            at = corners[corners.Length - 1];
            for (int c = 1; c < corners.Length; c++)
            {
                if (!last && TryReach(corners[c - 1], corners[c], target, out Vector3 reached))
                {
                    line.Add(reached);
                    at = reached;
                    break;
                }

                line.Add(corners[c]);
            }
        }

        return line;
    }

    /// <summary>
    /// How far (m) the body at <paramref name="feet"/> is from the nearest wall, up to
    /// <paramref name="searchRadius"/>. Colliders of <paramref name="ignoreBooth"/> don't count.
    /// </summary>
    public static float Clearance(Vector3 feet, float searchRadius, Component ignoreBooth, out Collider nearest)
    {
        nearest = null;
        if (!Touches(feet, searchRadius, ignoreBooth, out Collider any))
        {
            return searchRadius;
        }

        nearest = any;
        float low = 0f;
        float high = searchRadius;
        for (int i = 0; i < 10; i++)
        {
            float middle = (low + high) * 0.5f;
            if (Touches(feet, middle, ignoreBooth, out Collider hit))
            {
                high = middle;
                nearest = hit;
            }
            else
            {
                low = middle;
            }
        }

        return low;
    }

    /// <summary>
    /// A collider a voter's body would bump into: a wall for AgentWallGuard, but not a swing door's
    /// leaf where it stands closed (the open copies count instead), nothing the NavMesh is built
    /// without and not the booth the voter steps into.
    /// </summary>
    public static bool IsWall(Collider collider, Component ignoreBooth)
    {
        if (!AgentWallGuard.IsWall(collider, null) || collider.GetComponentInParent<Doors.Door>(true) != null)
        {
            return false;
        }

        if (ignoreBooth != null && collider.transform.IsChildOf(ignoreBooth.transform))
        {
            return false;
        }

        for (Transform t = collider.transform; t != null; t = t.parent)
        {
            if (t.TryGetComponent(out NavMeshModifier modifier) && modifier.ignoreFromBuild && (t == collider.transform || modifier.applyToChildren))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Touches(Vector3 feet, float radius, Component ignoreBooth, out Collider hit)
    {
        hit = null;
        float low = AgentWallGuardRules.BodyBottom + radius;
        Vector3 bottom = feet + Vector3.up * low;
        Vector3 top = feet + Vector3.up * Mathf.Max(low, AgentWallGuardRules.BodyTop - radius);
        foreach (Collider collider in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (IsWall(collider, ignoreBooth))
            {
                hit = collider;
                return true;
            }
        }

        return false;
    }

    // The first point on a -> b within WaypointReach of target (horizontal), if any.
    private static bool TryReach(Vector3 a, Vector3 b, Vector3 target, out Vector3 reached)
    {
        reached = b;
        float length = Vector3.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.02f));
        for (int s = 0; s <= steps; s++)
        {
            Vector3 at = Vector3.Lerp(a, b, s / (float)steps);
            if (VoterRoute.Flat(at, target) <= VoterNpc.WaypointReach)
            {
                reached = at;
                return true;
            }
        }

        return false;
    }

    private static Vector3 OnMesh(Vector3 point)
    {
        return NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : point;
    }

    private static void AddMovingUp(List<Walk> walks, string name, List<Transform> places)
    {
        for (int i = places.Count - 1; i > 0; i--)
        {
            var walk = new Walk { Name = $"{name} {i} -> {i - 1}" };
            walk.Points.Add(places[i].position);
            walk.Points.Add(places[i - 1].position);
            walks.Add(walk);
        }
    }

    // The points of way from where a voter at from joins it (VoterRoute.StartIndex), as VoterNpc.MoveTo does.
    private static void AddFrom(List<Vector3> points, Vector3 from, IReadOnlyList<Vector3> way)
    {
        if (way == null)
        {
            return;
        }

        for (int i = VoterRoute.StartIndex(from, way); i < way.Count; i++)
        {
            points.Add(way[i]);
        }
    }

    private static List<Transform> Places(SerializedProperty property)
    {
        var places = new List<Transform>();
        if (property != null && property.objectReferenceValue is Transform parent)
        {
            foreach (Transform child in parent)
            {
                if (child.gameObject.activeSelf)
                {
                    places.Add(child);
                }
            }
        }

        return places;
    }

    private static float Length(List<Vector3> line)
    {
        float length = 0f;
        for (int i = 1; i < line.Count; i++)
        {
            length += Vector3.Distance(line[i - 1], line[i]);
        }

        return length;
    }

    private static string Path(Transform transform)
    {
        var parts = new List<string>();
        for (Transform t = transform; t != null && parts.Count < 4; t = t.parent)
        {
            parts.Insert(0, t.name);
        }

        return string.Join("/", parts);
    }
}
