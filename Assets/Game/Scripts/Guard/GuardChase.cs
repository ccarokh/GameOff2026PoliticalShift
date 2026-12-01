using System;
using UnityEngine;

namespace PoliticalShift.Guard
{
    /// <summary>How a guard chases the player after an attack (#3539). A section of the <see cref="GuardDaySettings"/> asset.</summary>
    [Serializable]
    public class GuardChaseSettings
    {
        [Tooltip("Seconds he stands and calls out (the \"!\") before he runs: the player's head start.")]
        [Min(0f)]
        public float ShoutSeconds = 0.7f;

        [Tooltip("Seconds he is too startled to grab anybody after being attacked himself, on top of his stumble (GuardHitRules.StaggerFor) - the player who hit him stands within grabbing range and gets this long to run (#3612).")]
        [Min(0f)]
        public float ScareSeconds = 1f;

        [Tooltip("How fast he runs after the player (m/s). Faster than the player walks (3.5), slower than he sprints (6.5): walking away he is caught, running away he is not.")]
        [Min(0.1f)]
        public float RunSpeed = 4.8f;

        [Tooltip("This close (m) he grabs the player - if he can see them and they can be grabbed (not in a booth).")]
        [Min(0.1f)]
        public float GrabRange = 1.2f;

        [Tooltip("Seconds without a free line to the player's head (round a corner, crouched behind a counter, in a booth) before he gives up.")]
        [Min(0f)]
        public float LoseSightSeconds = 3f;

        [Tooltip("This far (m) away he gives up at once: the player got clean away.")]
        [Min(1f)]
        public float GiveUpDistance = 15f;

        [Tooltip("Seconds after which he gives up whatever happens: nobody is chased round the building for ever.")]
        [Min(1f)]
        public float MaxSeconds = 25f;
    }

    /// <summary>Where a chase is (#3539).</summary>
    public enum ChasePhase
    {
        /// <summary>He has seen the attack and calls out ("!"), standing still.</summary>
        Shouting,

        /// <summary>He runs after the player.</summary>
        Running,

        /// <summary>Over: caught or given up.</summary>
        Over,
    }

    /// <summary>How a chase ended (#3539). None while it runs.</summary>
    public enum ChaseEnd
    {
        None,

        /// <summary>He reached the player: the consequence follows (GuardPenalty).</summary>
        Caught,

        /// <summary>He lost sight of the player for too long.</summary>
        LostSight,

        /// <summary>The player got too far away.</summary>
        TooFar,

        /// <summary>The chase took too long.</summary>
        TooLong,

        /// <summary>The player changed clothes (#3461): he no longer knows whom he is after.</summary>
        Disguised,

        /// <summary>A truce began (PlayerWeapons.Truce): nobody is chased for a fight now.</summary>
        Truce,

        /// <summary>The player is down already (knocked out by somebody else) or arrested.</summary>
        PlayerDown,

        /// <summary>Called off from outside: the election is over, the night begins, no player.</summary>
        Stopped,
    }

    /**
     * One guard's chase of the player after an attack he saw (#3539), as pure rules.
     *
     * A guard who sees the player hit somebody (or is hit himself, #3561) calls out - the "!"
     * over his head - and runs after them: faster than his walk and than the player walks,
     * slower than the player sprints. Only when he gets within grabbing range does the
     * consequence follow (GuardPenalty: the taser). The player can get away:
     * - out of his sight for LoseSightSeconds in a row - round a corner, crouched behind a
     *   counter (#3570), in a booth;
     * - farther away than GiveUpDistance;
     * - in other clothes (#3461): he is after somebody who isn't there any more;
     * then he gives up and goes back to his post. Nothing during a truce, and nothing once
     * the player is down anyway. After MaxSeconds he gives up whatever happens.
     *
     * Time comes in through Tick in real seconds (the player runs in real time too).
     * Tested in GuardChaseTests.
     */
    public class GuardChase
    {
        private readonly GuardChaseSettings m_Settings;

        public GuardChase(GuardChaseSettings settings)
        {
            m_Settings = settings ?? new GuardChaseSettings();
        }

        public GuardChaseSettings Settings => m_Settings;

        public ChasePhase Phase { get; private set; } = ChasePhase.Shouting;

        /// <summary>How it ended; None while it runs.</summary>
        public ChaseEnd End { get; private set; } = ChaseEnd.None;

        /// <summary>Seconds since he saw the attack.</summary>
        public float Elapsed { get; private set; }

        /// <summary>Seconds he has not seen the player in a row.</summary>
        public float OutOfSightFor { get; private set; }

        public bool IsOver => Phase == ChasePhase.Over;

        /// <summary>Seconds at least he stands and calls out before he runs and may grab (#3612); ShoutSeconds if shorter.</summary>
        public float HoldSeconds { get; private set; }

        /// <summary>
        /// He was attacked himself (#3612): he stands, stumbles and calls out for at least
        /// <paramref name="seconds"/> before he runs and may grab - the player who hit him stands
        /// within grabbing range. Nothing once he runs.
        /// </summary>
        public void HoldFor(float seconds)
        {
            if (Phase == ChasePhase.Shouting)
            {
                HoldSeconds = Mathf.Max(HoldSeconds, seconds);
            }
        }

        /// <summary>He runs (moves) right now.</summary>
        public bool IsRunning => Phase == ChasePhase.Running;

        /// <summary>
        /// Advances the chase by <paramref name="seconds"/>. <paramref name="distance"/>: how far
        /// the player is (m, on the floor); <paramref name="seesPlayer"/>: a free line to their
        /// head; <paramref name="canGrab"/>: they can be grabbed at all (not in a booth);
        /// <paramref name="disguised"/>: they wear other clothes than at the start;
        /// <paramref name="truce"/>: a truce runs; <paramref name="playerDown"/>: they are
        /// knocked out or arrested already. Returns how it ended this tick, None while it runs.
        /// </summary>
        public ChaseEnd Tick(float seconds, float distance, bool seesPlayer, bool canGrab, bool disguised, bool truce, bool playerDown)
        {
            if (IsOver)
            {
                return ChaseEnd.None;
            }

            if (truce)
            {
                return Finish(ChaseEnd.Truce);
            }

            if (playerDown)
            {
                return Finish(ChaseEnd.PlayerDown);
            }

            if (disguised)
            {
                return Finish(ChaseEnd.Disguised);
            }

            seconds = Mathf.Max(0f, seconds);
            Elapsed += seconds;
            bool inSight = seesPlayer && canGrab;
            OutOfSightFor = inSight ? 0f : OutOfSightFor + seconds;

            if (Phase == ChasePhase.Shouting)
            {
                if (Elapsed < Mathf.Max(m_Settings.ShoutSeconds, HoldSeconds))
                {
                    return ChaseEnd.None;
                }

                Phase = ChasePhase.Running;
            }

            if (inSight && distance <= m_Settings.GrabRange)
            {
                return Finish(ChaseEnd.Caught);
            }

            if (OutOfSightFor >= m_Settings.LoseSightSeconds)
            {
                return Finish(ChaseEnd.LostSight);
            }

            if (distance >= m_Settings.GiveUpDistance)
            {
                return Finish(ChaseEnd.TooFar);
            }

            return Elapsed >= m_Settings.MaxSeconds ? Finish(ChaseEnd.TooLong) : ChaseEnd.None;
        }

        /// <summary>Calls the chase off from outside (election over, night, no player). Nothing if it is over already.</summary>
        public ChaseEnd Stop()
        {
            return IsOver ? ChaseEnd.None : Finish(ChaseEnd.Stopped);
        }

        private ChaseEnd Finish(ChaseEnd end)
        {
            Phase = ChasePhase.Over;
            End = end;
            return end;
        }
    }

    /// <summary>When a chase starts and what the HUD says about it (#3539). Pure C#: tested in GuardChaseTests.</summary>
    public static class GuardChaseRules
    {
        /// <summary>HUD text key in the Hud table while a guard is after the player.</summary>
        public const string HudKey = "GuardChasesYou";

        /// <summary>
        /// Whether a guard starts chasing the player after an attack: not during a truce, only
        /// while the election runs, and not when the player is down or arrested already.
        /// </summary>
        public static bool CanStart(bool truce, bool electionRunning, bool playerDown, bool arrested)
        {
            return !truce && electionRunning && !playerDown && !arrested;
        }

        /// <summary>
        /// Whether a guard goes after the player for a hit on a voter (PlayerWeapons.VoterAttacked):
        /// while he is watching, the player not arrested yet and in his view. What the hit did to
        /// the voter has no say (#3658) - squirting one who is wet already, darting one who is
        /// nerfed already, a blow at one on the floor: he sees an attack all the same.
        /// </summary>
        public static bool ChasesSeenAttack(bool watching, bool arrested, bool playerInView)
        {
            return watching && !arrested && playerInView;
        }

        /// <summary>
        /// Where a running guard heads for: the player while he sees them, else the place he saw
        /// them last - he does not know where they went once they are out of his sight.
        /// </summary>
        public static Vector3 Target(bool inSight, Vector3 player, Vector3 lastSeen)
        {
            return inSight ? player : lastSeen;
        }

        /// <summary>Whether the player gets away from a running guard at <paramref name="playerSpeed"/> (m/s).</summary>
        /// <summary>
        /// How long a guard who was attacked himself with <paramref name="attack"/> holds off
        /// before he may grab (#3612): his stumble (none after the water) and the fright on top.
        /// </summary>
        public static float HoldAfterAttack(PoliticalShift.Tools.PlayerAttack attack, GuardChaseSettings settings)
        {
            return GuardHitRules.StaggerFor(attack) + Mathf.Max(0f, (settings ?? new GuardChaseSettings()).ScareSeconds);
        }

        public static bool Outruns(float playerSpeed, GuardChaseSettings settings)
        {
            return settings != null && playerSpeed > settings.RunSpeed;
        }

        /// <summary>
        /// The guard HUD line: the chase while at least one guard is after the player, else
        /// "the guard sees you" while one sees them with a weapon (GuardSeenRules); null = none.
        /// </summary>
        public static string HudLine(int guardsChasing, int guardsSeeing, bool hudMayShow)
        {
            if (!hudMayShow)
            {
                return null;
            }

            if (guardsChasing > 0)
            {
                return HudKey;
            }

            return GuardSeenRules.ShowsLine(guardsSeeing, true) ? GuardSeenRules.HudKey : null;
        }
    }
}
