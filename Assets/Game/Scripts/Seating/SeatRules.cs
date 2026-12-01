namespace PoliticalShift.Seating
{
    /**
     * The small rules of sitting down (#3503), pure C# - tested in GameSpeedTests and
     * SeatRulesTests (benches, #3537).
     *
     * Sitting is only sitting since #3521: the time lapse of the chair is gone - the punch
     * clock (PunchClock) is the one place that runs the game fast now.
     */
    public static class SeatRules
    {
        /// <summary>
        /// Standing up: Space or gamepad B (like leaving every focus moment, #3491) - not in
        /// the pause, where those buttons belong to the menu.
        /// </summary>
        public static bool StandUpPressed(bool spacePressed, bool gamepadBPressed, bool paused)
        {
            return !paused && (spacePressed || gamepadBPressed);
        }

        /// <summary>Whether the player may sit down: nobody sits yet, not knocked out, not paused, the input on.</summary>
        public static bool CanSitDown(bool someoneSits, bool knockedOut, bool paused, bool inputEnabled)
        {
            return !someoneSits && !knockedOut && !paused && inputEnabled;
        }

        /// <summary>
        /// Where along a bench the player sits (#3537), in the sit point's space: x along the
        /// bench, z its front. The view ray (<paramref name="origin"/>, <paramref name="direction"/>,
        /// both as (x, z)) meets the bench's line z = 0 where the player looks; looking along it
        /// or away from it, the spot nearest to the player. Never closer than
        /// <paramref name="edgeMargin"/> to the ends of a bench <paramref name="halfLength"/> to
        /// each side.
        /// </summary>
        public static float BenchSpot(UnityEngine.Vector2 origin, UnityEngine.Vector2 direction, float halfLength, float edgeMargin)
        {
            float x = origin.x;
            if (UnityEngine.Mathf.Abs(direction.y) > 1e-4f)
            {
                float t = -origin.y / direction.y;
                if (t > 0f)
                {
                    x = origin.x + t * direction.x;
                }
            }

            float limit = UnityEngine.Mathf.Max(0f, halfLength - edgeMargin);
            return UnityEngine.Mathf.Clamp(x, -limit, limit);
        }

        /// <summary>
        /// A bench without a backrest can be sat on from both sides: the player faces the side
        /// they stand on (<paramref name="playerFront"/>: their offset along the sit point's
        /// forward). True = turn round, facing the sit point's back.
        /// </summary>
        public static bool FacesBack(bool bothSides, float playerFront)
        {
            return bothSides && playerFront < 0f;
        }

        /// <summary>
        /// The hint while sitting, now only how to stand up ("[Space] Aufstehen"). Entries of
        /// the time lapse that is gone still begin with the factor ("×{0} – [Space] Stand up");
        /// everything up to the dash is dropped, so a chair still pointing at an old entry does
        /// not show a raw "{0}".
        /// </summary>
        public static string HintText(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("{0}", System.StringComparison.Ordinal) < 0)
            {
                return text ?? string.Empty;
            }

            int dash = text.IndexOfAny(new[] { '–', '-' });
            string rest = dash >= 0 ? text.Substring(dash + 1) : text.Replace("{0}", string.Empty);
            return rest.Trim();
        }

        /// <summary>
        /// The spot nearest to <paramref name="along"/> (in [-<paramref name="limit"/>, limit])
        /// that is outside every blocked stretch of the bench (#3556, e.g. a figure sitting on
        /// it): each blocked entry is (its middle along the bench, half its width). False if the
        /// whole bench is blocked - nobody can sit down then.
        /// </summary>
        public static bool FreeSpot(float along, float limit, System.Collections.Generic.IReadOnlyList<UnityEngine.Vector2> blocked, out float spot)
        {
            limit = UnityEngine.Mathf.Max(0f, limit);
            float wanted = UnityEngine.Mathf.Clamp(along, -limit, limit);
            spot = wanted;
            if (blocked == null || blocked.Count == 0 || IsFree(wanted, blocked))
            {
                return true;
            }

            // The nearest edge of a blocked stretch that lies on the bench and in no other stretch.
            bool found = false;
            float best = float.MaxValue;
            foreach (UnityEngine.Vector2 block in blocked)
            {
                foreach (float edge in new[] { block.x - block.y, block.x + block.y })
                {
                    if (edge < -limit - 1e-4f || edge > limit + 1e-4f || !IsFree(edge, blocked))
                    {
                        continue;
                    }

                    float distance = UnityEngine.Mathf.Abs(edge - wanted);
                    if (distance < best)
                    {
                        best = distance;
                        spot = UnityEngine.Mathf.Clamp(edge, -limit, limit);
                        found = true;
                    }
                }
            }

            // The ends of the bench themselves, if they are free.
            foreach (float end in new[] { -limit, limit })
            {
                float distance = UnityEngine.Mathf.Abs(end - wanted);
                if (IsFree(end, blocked) && distance < best)
                {
                    best = distance;
                    spot = end;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>Not inside any blocked stretch (its edges count as free).</summary>
        private static bool IsFree(float x, System.Collections.Generic.IReadOnlyList<UnityEngine.Vector2> blocked)
        {
            foreach (UnityEngine.Vector2 block in blocked)
            {
                if (x > block.x - block.y + 1e-4f && x < block.x + block.y - 1e-4f)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// How far in front of the sit point (along its forward) a figure's hips go (#3611): with a
        /// backrest <paramref name="backrestDistance"/> m behind the sit point, its back touches
        /// it - a body <paramref name="bodyRadius"/> m round reaches that far behind its hips; on
        /// a seat without one (0) it sits <paramref name="frontOffset"/> forward, like the player.
        /// </summary>
        public static float SitterInset(float backrestDistance, float bodyRadius, float frontOffset)
        {
            return backrestDistance > 0f ? UnityEngine.Mathf.Max(0f, bodyRadius) - backrestDistance : UnityEngine.Mathf.Max(0f, frontOffset);
        }

        /// <summary>How much of the seat stays free between a sitting figure's side and the end of a bench (m, #3611).</summary>
        public const float SitterEndClearance = 0.25f;

        /// <summary>
        /// How far from the middle of a bench <paramref name="halfLength"/> m long a figure
        /// <paramref name="bodyRadius"/> m round may sit (#3611): never so far out that its body
        /// covers the end of the seat - seen from the end, it sat over the bench's dark side
        /// panel with no seat to be seen. At least the bench's own edge margin, and the middle
        /// if the bench is too short for that.
        /// </summary>
        public static float SitterReach(float halfLength, float edgeMargin, float bodyRadius)
        {
            float keep = UnityEngine.Mathf.Max(edgeMargin, UnityEngine.Mathf.Max(0f, bodyRadius) + SitterEndClearance);
            return UnityEngine.Mathf.Max(0f, halfLength - keep);
        }

        /// <summary>
        /// The height of a sitting figure's root (#3611): its hips <paramref name="hipsAboveRoot"/>
        /// m above the root in the sitting pose, the bottom of its body
        /// <paramref name="hipsAboveBottom"/> m below its hips - that bottom rests on the surface
        /// at <paramref name="surfaceY"/>.
        /// </summary>
        public static float SitterRootHeight(float surfaceY, float hipsAboveRoot, float hipsAboveBottom)
        {
            return surfaceY - hipsAboveRoot + hipsAboveBottom;
        }

        /// <summary>Whether a figure can sit on a seat (#3611): only one whose surface is known - without a seat it doesn't sit.</summary>
        public static bool TakesSitters(float seatHeight) => seatHeight > 0f;
    }
}
