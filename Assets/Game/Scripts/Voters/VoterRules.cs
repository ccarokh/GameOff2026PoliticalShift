using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>The rules of spawning, queueing and voting as pure functions, testable in EditMode.</summary>
    /// <summary>Where a voter from the street goes when it reaches the gate (VoterRules.ArrivalAtGate, #3563/#3578).</summary>
    public enum GateArrival
    {
        /// <summary>Through the door to the back of the queue inside.</summary>
        Queue,

        /// <summary>The back of the queue outside the door.</summary>
        Outside,

        /// <summary>The back of the line on the sidewalk in front of the gate.</summary>
        Street,

        /// <summary>Home again: no place, or the polling station has closed.</summary>
        Home,
    }

    public static class VoterRules
    {
        /// <summary>Booths kept free for the player by default: no voter takes one of the last two.</summary>
        public const int DefaultKeepFreeBooths = 2;

        /// <summary>Beyond this distance (m) from the player a voter no camera sees is far (#3563).</summary>
        public const float FarDistance = 40f;

        /// <summary>A far voter's face and pose run every this many frames.</summary>
        public const int FarUpdateEvery = 4;

        /// <summary>
        /// How often a voter's looks are updated (#3563): every FarUpdateEvery frames when it
        /// is more than FarDistance from the player and <paramref name="seen"/> by no camera
        /// (along the far stretches of the sidewalk), else every frame.
        /// </summary>
        public static int UpdateEvery(float distanceToPlayer, bool seen)
        {
            return !seen && distanceToPlayer > FarDistance ? FarUpdateEvery : 1;
        }

        /// <summary>Up to this distance (m) from the player a voter casts a shadow (#3563).</summary>
        public const float ShadowDistance = 28f;

        /// <summary>
        /// Whether a voter <paramref name="distanceToPlayer"/> m from the player casts a shadow
        /// (#3563): the far walkers on the sidewalk don't - no shadow pass for them, seen or not.
        /// </summary>
        public static bool CastsShadow(float distanceToPlayer)
        {
            return distanceToPlayer <= ShadowDistance;
        }

        /// <summary>
        /// A waiting voter may take a booth only if <paramref name="keepFree"/> booths are
        /// still free afterwards. With 10 booths and 2 kept free, at most 8 voters have one.
        /// </summary>
        public static bool CanTakeBooth(int freeBooths, int keepFree)
        {
            return freeBooths - 1 >= Mathf.Max(0, keepFree);
        }

        /// <summary>
        /// Queue places held for the player's complices (#3588): the reserve the crew asks for,
        /// but never every place - one at least stays for the ordinary voters, so the line outside
        /// keeps moving whatever the crew counts.
        /// </summary>
        public static int HeldPlaces(int capacity, int reserve)
        {
            return Mathf.Clamp(reserve, 0, Mathf.Max(0, capacity - 1));
        }

        /// <summary>
        /// The queue inside is full as far as an ORDINARY voter is concerned (#3504, #3588): its
        /// places minus the ones held for the complices (HeldPlaces). The line outside and new
        /// voters wait only while this is true.
        /// </summary>
        public static bool QueueFullForVoters(int count, int capacity, int reserve)
        {
            return count >= Mathf.Max(0, capacity) - HeldPlaces(capacity, reserve);
        }

        /// <summary>
        /// A new voter comes in at the entrance only while nobody is waiting outside (nobody
        /// overtakes them) and the queue inside has a free place - so new voters keep the
        /// queue full (#3507) and always join it at the back.
        /// </summary>
        public static bool ShouldSpawn(bool outsideWaiting, bool queueFull)
        {
            return !outsideWaiting && !queueFull;
        }

        /// <summary>
        /// Like ShouldSpawn, and only while the polling station is open: after the closing
        /// nobody new comes in.
        /// </summary>
        public static bool ShouldSpawn(bool pollingStationOpen, bool outsideWaiting, bool queueFull)
        {
            return pollingStationOpen && ShouldSpawn(outsideWaiting, queueFull);
        }

        /// <summary>
        /// With street ends (#3563): a new voter sets off along the sidewalk while the polling
        /// station is open, fewer than <paramref name="maxComing"/> are on their way, and the ones
        /// on their way plus the ones waiting still fit the places of both queues - so everybody
        /// who arrives at the gate finds a place.
        /// </summary>
        public static bool ShouldSendWalker(bool pollingStationOpen, int coming, int maxComing, int waiting, int places)
        {
            return pollingStationOpen && coming < maxComing && coming + waiting < places;
        }

        /// <summary>
        /// Where a voter from the street lines up when it reaches the gate (#3563): inside if nobody
        /// waits on the sidewalk or outside and the queue has room, else outside the door, else on
        /// the sidewalk - and home again if there is no place, or if the polling station has closed
        /// while it was on its way (#3578): nobody lines up for the night.
        /// </summary>
        public static GateArrival ArrivalAtGate(bool pollingStationOpen, bool streetEmpty, bool outsideEmpty, bool outsideFull,
            bool queueFull, bool streetFull)
        {
            if (!pollingStationOpen)
            {
                return GateArrival.Home;
            }

            if (streetEmpty && outsideEmpty && !queueFull)
            {
                return GateArrival.Queue;
            }

            if (streetEmpty && !outsideFull)
            {
                return GateArrival.Outside;
            }

            return streetFull ? GateArrival.Home : GateArrival.Street;
        }

        /// <summary>
        /// Whether the lines move on towards the booths (one through the gate, one in through the
        /// door, a walker joining the line on its way): only while the polling station is open (#3578).
        /// After closing everybody still around goes home instead.
        /// </summary>
        public static bool LinesMove(bool pollingStationOpen) => pollingStationOpen;

        /// <summary>
        /// The point at <paramref name="fraction"/> (0..1) of the length of the polyline
        /// <paramref name="points"/>, and the flat direction it runs in there (#3563: voters
        /// already on their way along the sidewalk at the level start).
        /// </summary>
        public static Vector3 PointAlong(System.Collections.Generic.IReadOnlyList<Vector3> points, float fraction, out Vector3 heading)
        {
            heading = Vector3.forward;
            if (points == null || points.Count == 0)
            {
                return Vector3.zero;
            }

            float length = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                length += Vector3.Distance(points[i - 1], points[i]);
            }

            float left = Mathf.Clamp01(fraction) * length;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 segment = points[i] - points[i - 1];
                float run = segment.magnitude;
                if (run < 1e-5f)
                {
                    continue;
                }

                Vector3 flat = new(segment.x, 0f, segment.z);
                if (flat.sqrMagnitude > 1e-8f)
                {
                    heading = flat.normalized;
                }

                if (left <= run || i == points.Count - 1)
                {
                    return points[i - 1] + segment * Mathf.Clamp01(left / run);
                }

                left -= run;
            }

            return points[points.Count - 1];
        }

        /// <summary>
        /// Which of <paramref name="count"/> street ends a voter comes from and goes back to
        /// (#3563), by <paramref name="roll"/> in [0, 1): each as likely; -1 without any.
        /// </summary>
        public static int PickStreetEnd(int count, float roll)
        {
            if (count <= 0)
            {
                return -1;
            }

            return Mathf.Clamp(Mathf.FloorToInt(roll * count), 0, count - 1);
        }

        /// <summary>
        /// How many voters wait at the opening: a number between range.x and range.y (both
        /// included, in any order) picked by <paramref name="roll"/> in [0, 1), but never more
        /// than <paramref name="places"/>.
        /// </summary>
        public static int StartCount(Vector2Int range, float roll, int places)
        {
            int min = Mathf.Max(0, Mathf.Min(range.x, range.y));
            int max = Mathf.Max(min, Mathf.Max(range.x, range.y));
            int count = min + Mathf.FloorToInt(Mathf.Clamp01(roll) * (max - min + 1));
            return Mathf.Clamp(Mathf.Min(count, max), 0, Mathf.Max(0, places));
        }

        /// <summary>
        /// How many voters stand in the queue inside at the opening (#3507): all of its
        /// places - the queue is full from the start, the rest waits outside.
        /// </summary>
        public static int OpeningQueueCount(int places)
        {
            return Mathf.Max(0, places);
        }

        /// <summary>
        /// Seconds until the front of the queue may go to a booth: between range.x and range.y
        /// (in any order) picked by <paramref name="roll"/> in [0, 1); never negative.
        /// </summary>
        public static float NextBoothDelay(Vector2 range, float roll)
        {
            float min = Mathf.Max(0f, Mathf.Min(range.x, range.y));
            float max = Mathf.Max(min, Mathf.Max(range.x, range.y));
            return Mathf.Lerp(min, max, Mathf.Clamp01(roll));
        }

        /// <summary>
        /// Whether the front of the queue goes to a booth now (#3507): its time has come
        /// (NextBoothDelay after the last one), it stands waiting in the queue (not fighting
        /// or being shoved away), and <paramref name="keepFree"/> booths stay free afterwards
        /// (CanTakeBooth). Once only the kept-free booths are left, the next one goes as soon
        /// as a voter leaves a booth.
        /// </summary>
        public static bool ShouldSendToBooth(bool delayOver, bool frontWaiting, int freeBooths, int keepFree)
        {
            return delayOver && frontWaiting && CanTakeBooth(freeBooths, keepFree);
        }

        /// <summary>
        /// Seconds a voter needs at the booth (#3511), from a random <paramref name="roll"/> in
        /// [0, 1]: between <paramref name="min"/> and <paramref name="max"/>, most of them
        /// around <paramref name="typical"/>, some quick, few very slow (a triangular
        /// distribution with its peak at typical and the long side towards max).
        /// </summary>
        public static float VoteDuration(float roll, float min, float typical, float max)
        {
            if (max < min)
            {
                (min, max) = (max, min);
            }

            typical = Mathf.Clamp(typical, min, max);
            float span = max - min;
            if (span <= 0f)
            {
                return min;
            }

            roll = Mathf.Clamp01(roll);
            float peak = (typical - min) / span;
            return roll < peak
                ? min + Mathf.Sqrt(roll * span * (typical - min))
                : max - Mathf.Sqrt((1f - roll) * span * (max - typical));
        }

        /// <summary>
        /// The party a voter votes for: the opponent with the probability
        /// <paramref name="opponentShare"/> (0..1), otherwise the player's party.
        /// <paramref name="roll"/> is a random number in [0, 1). Whom the voters of a day lean
        /// to is drawn from a bag instead, so the shares of a day come out right
        /// (VoterLeaningBag, #3522).
        /// </summary>
        public static Party RollParty(float opponentShare, float roll, Party playerParty, Party opponentParty)
        {
            return roll < Mathf.Clamp01(opponentShare) ? opponentParty : playerParty;
        }

        /// <summary>
        /// Whether a voter's vote counts: only if the voter is still voting when the voting
        /// time is over - not when knocked out, fleeing or turned away before.
        /// </summary>
        public static bool CountsVote(VoterState state, float votedSeconds, float voteDuration)
        {
            return state == VoterState.Voting && votedSeconds >= voteDuration;
        }
    }
}
