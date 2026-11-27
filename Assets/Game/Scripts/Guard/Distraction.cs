using System;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>Which guards a distraction draws (#3567).</summary>
    [Flags]
    public enum DistractedGuards
    {
        None = 0,

        /// <summary>The election supervisor (ElectionSupervisor) on his day patrol.</summary>
        Supervisor = 1,

        /// <summary>The guards on a fixed post (GuardPost) - none of the distractions so far.</summary>
        PostGuards = 2,
    }

    /**
     * Something that lures a guard away for a while (#3567): where it is (Spot - where he stands
     * to deal with it - and LookAt - what he looks at there), how long it keeps him busy (game
     * minutes) and whom it draws. The egg in the microwave is the first one; another one only
     * needs other values.
     */
    public readonly struct Distraction
    {
        public Distraction(string source, Vector3 spot, Vector3 lookAt, float gameMinutes, DistractedGuards guards,
            float catchRadius = 0f, int seenSuspicion = 0)
        {
            Source = source;
            Spot = spot;
            LookAt = lookAt;
            GameMinutes = Mathf.Max(0f, gameMinutes);
            Guards = guards;
            CatchRadius = Mathf.Max(0f, catchRadius);
            SeenSuspicion = Mathf.Max(0, seenSuspicion);
        }

        /// <summary>What it is, for the log and for who reacts to it ("microwave").</summary>
        public string Source { get; }

        /// <summary>Where the guard stands while he deals with it (on the floor).</summary>
        public Vector3 Spot { get; }

        /// <summary>What he looks at there.</summary>
        public Vector3 LookAt { get; }

        /// <summary>How long it keeps him busy once he is there (game minutes).</summary>
        public float GameMinutes { get; }

        public DistractedGuards Guards { get; }

        /// <summary>A player he sees this close (m) to LookAt while he deals with it was at it: caught (0 = never).</summary>
        public float CatchRadius { get; }

        /// <summary>What being caught at it costs (0 = what any catch costs).</summary>
        public int SeenSuspicion { get; }
    }

    /// <summary>
    /// Where distractions are announced (#3567): whoever makes one raises it here, the guards it
    /// may concern listen. Nothing here decides who goes - each guard asks DistractionRules.
    /// </summary>
    public static class Distractions
    {
        /// <summary>A distraction happened.</summary>
        public static event Action<Distraction> Raised;

        public static void Raise(Distraction distraction)
        {
            Raised?.Invoke(distraction);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Raised = null;
        }
    }

    /// <summary>When a guard follows a distraction, and for how long (#3567). Pure C#: tested in DistractionTests.</summary>
    public static class DistractionRules
    {
        /// <summary>Whether a distraction for <paramref name="guards"/> concerns the supervisor.</summary>
        public static bool DrawsSupervisor(DistractedGuards guards) => (guards & DistractedGuards.Supervisor) != 0;

        /// <summary>Whether it concerns a guard on a post.</summary>
        public static bool DrawsPostGuards(DistractedGuards guards) => (guards & DistractedGuards.PostGuards) != 0;

        /// <summary>
        /// Whether a guard follows it: he is on day duty (not at night, not before his day), he
        /// is not after the player or on another errand, and he is not dealing with one already -
        /// a second egg while he cleans up the first one keeps him no longer.
        /// </summary>
        public static bool Follows(bool onDayDuty, bool busyElsewhere, bool alreadyDistracted)
        {
            return onDayDuty && !busyElsewhere && !alreadyDistracted;
        }

        /// <summary>The game minute it lets him go: <paramref name="gameMinutes"/> after he got there at <paramref name="arrivedMinute"/>.</summary>
        public static float EndMinute(float arrivedMinute, float gameMinutes) => arrivedMinute + Mathf.Max(0f, gameMinutes);

        /// <summary>Whether he is done at <paramref name="nowMinute"/>.</summary>
        public static bool IsOver(float nowMinute, float endMinute) => nowMinute >= endMinute;

        /// <summary>
        /// Whether a guard catches the player at it (#3567): he watches, the player is in his drawn
        /// view and he has a free line to the player's head - empty-handed or not, an egg in a
        /// guard's microwave is noticed. A noticed player is caught once per distraction.
        /// </summary>
        public static bool CatchesPlayer(bool watching, bool inView, bool lineToHead, bool caughtAlready)
        {
            return watching && inView && lineToHead && !caughtAlready;
        }
    }
}
