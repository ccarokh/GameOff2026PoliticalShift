using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Parking
{
    /**
     * The rules of the parking lot outside (#3562), as pure functions: which bay a car takes,
     * when the next one comes and how long it stays, when the lot is busy, how fast a car
     * drives along a stretch, the evening when everybody leaves, and the routes into and out
     * of a bay. ParkingLot runs them.
     *
     * Routes are polylines on the ground. A lane runs along the aisle (a point on it and the
     * direction cars drive in on it); a bay is its middle and the direction into it, nose
     * first. A car comes in on the lane, swings into the bay and stops in its middle; it
     * leaves backwards (or forwards, if it stands nose out) onto the lane again, facing the
     * way out. The aisle is narrow and has lamp masts in it: a bay is driven to from the lane
     * that leaves a clear swing (ChooseLane: the cars beside it and the masts are never
     * touched), and a bay with none is not used.
     */
    public static class ParkingRules
    {
        /// <summary>Points per curve of a route: enough for a smooth turn, few enough to stay cheap.</summary>
        public const int CurvePoints = 10;

        /// <summary>The heading of a car is smoothed over this length (m), about the distance of its axles.</summary>
        public const float Wheelbase = 2.6f;

        /// <summary>Slowest speed a car crawls at while it starts or stops (m/s): it never stalls.</summary>
        public const float CrawlSpeed = 0.25f;

        /// <summary>
        /// A free bay at random by <paramref name="roll"/> (0..1): never one that is taken; -1 if
        /// all are taken.
        /// </summary>
        public static int PickFreeBay(IReadOnlyList<bool> taken, float roll)
        {
            if (taken == null)
                return -1;

            int free = 0;
            foreach (bool t in taken)
            {
                if (!t)
                    free++;
            }

            if (free == 0)
                return -1;

            int pick = Mathf.Min(free - 1, Mathf.FloorToInt(Mathf.Clamp01(roll) * free));
            for (int i = 0; i < taken.Count; i++)
            {
                if (taken[i])
                    continue;
                if (pick-- == 0)
                    return i;
            }

            return -1;
        }

        /// <summary>Seconds within <paramref name="range"/> (x..y) by <paramref name="roll"/> (0..1): the next arrival, a stay, a gap.</summary>
        public static float Within(Vector2 range, float roll)
        {
            return Mathf.Lerp(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y), Mathf.Clamp01(roll));
        }

        /// <summary>
        /// Evening on the lot: the polling station has closed for the day (not before it opens).
        /// From then on nobody comes any more and everybody leaves.
        /// </summary>
        public static bool IsEvening(bool pollingOpen, bool pollingUpcoming)
        {
            return !pollingOpen && !pollingUpcoming;
        }

        /// <summary>
        /// A car may start into or out of the lot: one at a time on the lot itself, so two never
        /// drive into each other - nobody else on the way in, nobody else between bay and gate.
        /// </summary>
        public static bool CanStart(bool anyArriving, bool anyLeavingOnTheLot)
        {
            return !anyArriving && !anyLeavingOnTheLot;
        }

        /// <summary>
        /// Speed (m/s) <paramref name="done"/> metres into a stretch of <paramref name="length"/>:
        /// from <paramref name="start"/> it speeds up by <paramref name="accel"/> up to
        /// <paramref name="max"/>, and brakes in time to be at <paramref name="end"/> at the end.
        /// Never below CrawlSpeed, so a car that starts from a stand gets going.
        /// </summary>
        public static float SpeedAt(float done, float length, float start, float max, float end, float accel)
        {
            accel = Mathf.Max(0.01f, accel);
            done = Mathf.Clamp(done, 0f, Mathf.Max(0f, length));
            float up = Mathf.Sqrt(start * start + 2f * accel * done);
            float down = Mathf.Sqrt(end * end + 2f * accel * (length - done));
            return Mathf.Max(CrawlSpeed, Mathf.Min(max, Mathf.Min(up, down)));
        }

        /// <summary>Where on the lane (<paramref name="lane"/> a point on it, <paramref name="along"/> its direction) the point <paramref name="p"/> lies beside it.</summary>
        public static Vector3 OnLane(Vector3 p, Vector3 lane, Vector3 along)
        {
            along = Flat(along);
            Vector3 onLane = lane + along * Vector3.Dot(p - lane, along);
            onLane.y = lane.y;
            return onLane;
        }

        /// <summary>
        /// The way in, from <paramref name="gate"/> (where the road ends, heading
        /// <paramref name="along"/>) onto the lane, along it and into the bay nose first:
        /// it ends in the middle of the bay, facing <paramref name="into"/>. <paramref name="turn"/>
        /// is how far before the bay the swing starts, <paramref name="settle"/> how far before
        /// the middle it is straight again.
        /// </summary>
        public static List<Vector3> RouteIn(Vector3 gate, Vector3 lane, Vector3 along, Vector3 bay, Vector3 into, float turn, float settle)
        {
            along = Flat(along);
            into = Flat(into);
            var points = new List<Vector3> { gate };
            Vector3 corner = OnLane(bay, lane, along);
            Vector3 start = corner - along * turn;
            AddLaneChange(points, gate, lane, along, start);
            points.Add(start);
            Vector3 end = bay - into * settle;
            AddCurve(points, start, corner, end);
            points.Add(bay);
            return Clean(points);
        }

        /// <summary>
        /// The way out of a bay onto the lane, facing the way out (against
        /// <paramref name="along"/>). A car that stands nose in (<paramref name="noseIn"/>)
        /// backs out - its tail swings along the lane - and the returned stretch is driven
        /// backwards; one that stands nose out drives straight out. Ends on the lane.
        /// </summary>
        public static List<Vector3> RouteOutOfBay(Vector3 bay, Vector3 into, bool noseIn, Vector3 lane, Vector3 along, float turn, float settle)
        {
            along = Flat(along);
            into = Flat(into);
            Vector3 corner = OnLane(bay, lane, along);
            Vector3 mouth = bay - into * settle;
            // Backing out the tail goes along the lane, so the nose ends up facing out; driving
            // out nose first the car turns towards the way out at once.
            Vector3 end = noseIn ? corner + along * turn : corner - along * turn;
            var points = new List<Vector3> { bay, mouth };
            AddCurve(points, mouth, corner, end);
            points.Add(end);
            return Clean(points);
        }

        /// <summary>
        /// From where a car left its bay (<paramref name="from"/>, on the lane) along the lane
        /// against <paramref name="along"/> and over to <paramref name="gate"/>, where the road begins.
        /// </summary>
        public static List<Vector3> RouteToGate(Vector3 from, Vector3 lane, Vector3 along, Vector3 gate)
        {
            along = Flat(along);
            var points = new List<Vector3> { from };
            // The lane change mirrored: from the lane to the line through the gate.
            var change = new List<Vector3>();
            AddLaneChange(change, gate, lane, along, from);
            change.Reverse();
            points.AddRange(change);
            points.Add(gate);
            return Clean(points);
        }

        /// <summary>Length of the polyline.</summary>
        public static float Length(IReadOnlyList<Vector3> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++)
                length += Vector3.Distance(points[i - 1], points[i]);
            return length;
        }

        /// <summary>The point <paramref name="distance"/> metres along the polyline (clamped to its ends).</summary>
        public static Vector3 PointAt(IReadOnlyList<Vector3> points, float distance)
        {
            if (points == null || points.Count == 0)
                return Vector3.zero;

            float left = Mathf.Max(0f, distance);
            for (int i = 1; i < points.Count; i++)
            {
                float segment = Vector3.Distance(points[i - 1], points[i]);
                if (left <= segment)
                    return segment > 1e-6f ? Vector3.Lerp(points[i - 1], points[i], left / segment) : points[i];
                left -= segment;
            }

            return points[points.Count - 1];
        }

        /// <summary>
        /// The way a car faces <paramref name="distance"/> metres along the polyline: along it,
        /// smoothed over <paramref name="wheelbase"/> so it turns gently at the corners;
        /// backwards when it is driven in reverse.
        /// </summary>
        public static Vector3 HeadingAt(IReadOnlyList<Vector3> points, float distance, float wheelbase, bool reverse)
        {
            float length = Length(points);
            float half = wheelbase * 0.5f;
            Vector3 ahead = PointAt(points, Mathf.Min(length, distance + half));
            Vector3 behind = PointAt(points, Mathf.Max(0f, distance - half));
            if ((ahead - behind).sqrMagnitude < 1e-8f && points.Count >= 2)
            {
                // At an end the stretch is shorter than the wheelbase: the last bit's direction.
                bool atEnd = distance >= length * 0.5f;
                ahead = atEnd ? points[points.Count - 1] : points[1];
                behind = atEnd ? points[points.Count - 2] : points[0];
            }

            Vector3 heading = Flat(ahead - behind);
            return reverse ? -heading : heading;
        }

        /// <summary>
        /// The four corners of a car (<paramref name="halfSize"/>: half its width, half its
        /// length) standing at <paramref name="centre"/> facing <paramref name="heading"/>,
        /// on the ground (x, z).
        /// </summary>
        public static Vector2[] Footprint(Vector3 centre, Vector3 heading, Vector2 halfSize)
        {
            Vector3 f = Flat(heading);
            var r = new Vector3(f.z, 0f, -f.x);
            var c = new Vector2(centre.x, centre.z);
            var fw = new Vector2(f.x, f.z) * halfSize.y;
            var rw = new Vector2(r.x, r.z) * halfSize.x;
            return new[] { c + fw + rw, c + fw - rw, c - fw - rw, c - fw + rw };
        }

        /// <summary>
        /// The car (<paramref name="halfSize"/>) driven along <paramref name="points"/> (backwards
        /// if <paramref name="reverse"/>) never touches any of <paramref name="obstacles"/>
        /// (footprints on the ground), checked every <paramref name="step"/> metres.
        /// </summary>
        public static bool RouteIsClear(IReadOnlyList<Vector3> points, bool reverse, Vector2 halfSize, IReadOnlyList<Vector2[]> obstacles, float step = 0.2f)
        {
            float length = Length(points);
            for (float d = 0f; d <= length + 1e-4f; d += Mathf.Max(0.05f, step))
            {
                Vector2[] car = Footprint(PointAt(points, d), HeadingAt(points, d, Wheelbase, reverse), halfSize);
                foreach (Vector2[] obstacle in obstacles)
                {
                    if (Overlap(car, obstacle))
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The lane a bay is driven to and from: the first of <paramref name="lanes"/>
        /// (points, with <paramref name="along"/> their direction) - the farthest from the bay
        /// first, the swing is wider from there - on which the way in from
        /// <paramref name="gate"/> and the way back out are both clear of
        /// <paramref name="obstacles"/> (the cars in the bays beside it, lamp masts). -1 if
        /// none: the bay is too tight to be used.
        /// </summary>
        public static int ChooseLane(Vector3 bay, Vector3 into, IReadOnlyList<Vector3> lanes, Vector3 along, Vector3 gate, float turn, float settle, Vector2 halfSize, IReadOnlyList<Vector2[]> obstacles)
        {
            var order = new List<int>();
            for (int i = 0; i < lanes.Count; i++)
                order.Add(i);
            order.Sort((a, b) => Distance(bay, lanes[b], along).CompareTo(Distance(bay, lanes[a], along)));
            foreach (int i in order)
            {
                if (RouteIsClear(RouteIn(gate, lanes[i], along, bay, into, turn, settle), false, halfSize, obstacles)
                    && RouteIsClear(RouteOutOfBay(bay, into, true, lanes[i], along, turn, settle), true, halfSize, obstacles))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// The lane a car standing in a bay facing <paramref name="facing"/> leaves by: the first
        /// (farthest first) on which its way out - backwards if it stands nose in - is clear;
        /// the farthest if none is.
        /// </summary>
        public static int ChooseExitLane(Vector3 bay, Vector3 into, Vector3 facing, IReadOnlyList<Vector3> lanes, Vector3 along, float turn, float settle, Vector2 halfSize, IReadOnlyList<Vector2[]> obstacles)
        {
            bool noseIn = Vector3.Dot(facing, into) > 0f;
            int farthest = -1;
            var order = new List<int>();
            for (int i = 0; i < lanes.Count; i++)
                order.Add(i);
            order.Sort((a, b) => Distance(bay, lanes[b], along).CompareTo(Distance(bay, lanes[a], along)));
            foreach (int i in order)
            {
                if (farthest < 0)
                    farthest = i;
                if (RouteIsClear(RouteOutOfBay(bay, into, noseIn, lanes[i], along, turn, settle), noseIn, halfSize, obstacles))
                    return i;
            }

            return farthest;
        }

        private static float Distance(Vector3 p, Vector3 lane, Vector3 along)
        {
            Vector3 d = p - OnLane(p, lane, along);
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>Whether two convex quadrangles on the ground overlap (separating axes).</summary>
        public static bool Overlap(Vector2[] a, Vector2[] b)
        {
            return !Separated(a, b) && !Separated(b, a);
        }

        private static bool Separated(Vector2[] a, Vector2[] b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                Vector2 edge = a[(i + 1) % a.Length] - a[i];
                var axis = new Vector2(-edge.y, edge.x);
                float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
                foreach (Vector2 p in a)
                {
                    float d = Vector2.Dot(p, axis);
                    minA = Mathf.Min(minA, d);
                    maxA = Mathf.Max(maxA, d);
                }

                foreach (Vector2 p in b)
                {
                    float d = Vector2.Dot(p, axis);
                    minB = Mathf.Min(minB, d);
                    maxB = Mathf.Max(maxB, d);
                }

                if (maxA < minB || maxB < minA)
                    return true;
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward;
        }

        /// <summary>A quadratic curve from <paramref name="a"/> past <paramref name="control"/> to <paramref name="b"/> (without its ends).</summary>
        private static void AddCurve(List<Vector3> points, Vector3 a, Vector3 control, Vector3 b)
        {
            for (int i = 1; i < CurvePoints; i++)
            {
                float t = i / (float)CurvePoints;
                float u = 1f - t;
                points.Add(u * u * a + 2f * u * t * control + t * t * b);
            }
        }

        /// <summary>
        /// From the line through <paramref name="gate"/> over to the lane, in a gentle S, before
        /// <paramref name="before"/> - nothing if the gate is on the lane already.
        /// </summary>
        private static void AddLaneChange(List<Vector3> points, Vector3 gate, Vector3 lane, Vector3 along, Vector3 before)
        {
            Vector3 onLane = OnLane(gate, lane, along);
            Vector3 offset = gate - onLane;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.01f)
                return;

            // Over about four lane widths, but never past the point where the swing into the bay begins.
            float room = Vector3.Dot(before - gate, along);
            float run = Mathf.Clamp(room - 1f, 2f, 10f);
            Vector3 a = gate, b = onLane + along * run;
            Vector3 c1 = a + along * (run * 0.5f), c2 = b - along * (run * 0.5f);
            for (int i = 1; i <= CurvePoints; i++)
            {
                float t = i / (float)CurvePoints;
                float u = 1f - t;
                points.Add(u * u * u * a + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * b);
            }
        }

        /// <summary>Drops points that lie on top of their neighbour or behind the way (a short lane-change run).</summary>
        private static List<Vector3> Clean(List<Vector3> points)
        {
            var clean = new List<Vector3>(points.Count);
            foreach (Vector3 p in points)
            {
                if (clean.Count > 0 && (p - clean[clean.Count - 1]).sqrMagnitude < 1e-6f)
                    continue;
                clean.Add(p);
            }

            return clean;
        }
    }
}
