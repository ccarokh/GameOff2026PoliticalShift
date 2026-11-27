using System;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /// <summary>How a defiant voter (type C) fights back; set on the VoterSpawner, handed to every voter.</summary>
    [Serializable]
    public class VoterFightSettings
    {
        [Tooltip("Seconds from one strike to the next while the player stays in reach.")]
        [Min(0.1f)]
        public float SwingInterval = 1.2f;

        [Tooltip("Seconds the voter visibly winds up before each strike - the time the player has to step away. Part of the interval.")]
        [Min(0f)]
        public float WindUpSeconds = 0.45f;

        [Tooltip("Seconds the voter takes to draw its bat after the first hit, before it goes for the player.")]
        [Min(0f)]
        public float DrawSeconds = 0.5f;

        [Tooltip("How close (m, flat) the player has to be for a strike to land.")]
        [Min(0.1f)]
        public float Reach = 1.5f;

        [Tooltip("Seconds the player may stay out of reach (or in a booth) before the voter gives up and goes back to voting.")]
        [Min(0f)]
        public float GiveUpSeconds = 8f;

        [Tooltip("Speed while going after the player (m/s). Below the player's walking speed, so the player can get away.")]
        [Min(0.1f)]
        public float ChaseSpeed = 2.6f;
    }

    /// <summary>The phase of a fight.</summary>
    public enum FightPhase
    {
        /// <summary>Drawing the bat after the first hit.</summary>
        Drawing,

        /// <summary>Bat in hand, going for the player, waiting for the next strike.</summary>
        Ready,

        /// <summary>Winding up - the strike follows at the end.</summary>
        WindingUp,

        /// <summary>Given up: the voter goes back to what it was doing.</summary>
        Over,
    }

    /// <summary>What a tick of the fight brought.</summary>
    public enum FightEvent
    {
        None,

        /// <summary>The bat is drawn, the voter goes for the player.</summary>
        Drawn,

        /// <summary>The voter starts winding up for a strike.</summary>
        WindUp,

        /// <summary>The strike comes down now - it lands if the player is still in reach (StrikeLands).</summary>
        Strike,

        /// <summary>The player is knocked out: the voter lets go.</summary>
        PlayerDown,

        /// <summary>The player stayed out of reach for GiveUpSeconds: the voter gives up.</summary>
        Escaped,
    }

    /**
     * The fight of a defiant voter (type C) against the player as plain C#, so it can be
     * tested in EditMode. VoterNpc runs one from the first hit until the voter gives up
     * or is knocked out, and turns the events into the bat's moves and the hits on the
     * player (PlayerHealth).
     *
     * - First the bat is drawn (DrawSeconds), then the voter goes for the player.
     * - In reach and hittable (not in a booth, not knocked out) it winds up and strikes,
     *   one strike every SwingInterval; the wind-up (WindUpSeconds) comes before each
     *   strike, so the player sees it coming. A strike lands only if the player is still in
     *   reach and hittable when it comes down.
     * - The player knocked out: the voter lets go (PlayerDown).
     * - The player out of reach or in a booth (can't be hit) for GiveUpSeconds in a row:
     *   the voter gives up (Escaped).
     *
     * Time comes in through Tick (scaled time - the voters stand still while paused).
     */
    public class VoterFight
    {
        private readonly VoterFightSettings m_Settings;

        public VoterFight(VoterFightSettings settings)
        {
            m_Settings = settings ?? new VoterFightSettings();
        }

        public VoterFightSettings Settings => m_Settings;

        public FightPhase Phase { get; private set; } = FightPhase.Drawing;

        public bool IsOver => Phase == FightPhase.Over;

        /// <summary>Seconds in the current phase (drawing, winding up).</summary>
        public float PhaseTime { get; private set; }

        /// <summary>Seconds since the last strike.</summary>
        public float SinceStrike { get; private set; }

        /// <summary>Seconds the player has been out of reach (or in a booth) in a row.</summary>
        public float OutOfReachFor { get; private set; }

        /// <summary>Seconds of the wind-up, never longer than the interval.</summary>
        public float WindUpSeconds => Mathf.Clamp(m_Settings.WindUpSeconds, 0f, m_Settings.SwingInterval);

        /// <summary>Whether a strike that comes down now hits: the player in reach and hittable.</summary>
        public static bool StrikeLands(float distance, float reach, bool playerCanBeHit)
        {
            return playerCanBeHit && distance <= reach;
        }

        /// <summary>
        /// Advances the fight by <paramref name="seconds"/>. <paramref name="inReach"/>: the
        /// player is within Reach; <paramref name="playerCanBeHit"/>: a hit would land (not in
        /// a booth, not knocked out); <paramref name="playerDown"/>: the player is knocked out.
        /// </summary>
        public FightEvent Tick(float seconds, bool inReach, bool playerCanBeHit, bool playerDown)
        {
            if (IsOver)
            {
                return FightEvent.None;
            }

            if (playerDown)
            {
                Phase = FightPhase.Over;
                return FightEvent.PlayerDown;
            }

            seconds = Mathf.Max(0f, seconds);
            // In a booth the player can't be hit either: hiding there counts as out of reach.
            OutOfReachFor = inReach && playerCanBeHit ? 0f : OutOfReachFor + seconds;
            if (OutOfReachFor >= m_Settings.GiveUpSeconds && Phase != FightPhase.WindingUp)
            {
                Phase = FightPhase.Over;
                return FightEvent.Escaped;
            }

            PhaseTime += seconds;
            SinceStrike += seconds;

            switch (Phase)
            {
                case FightPhase.Drawing:
                    if (PhaseTime >= m_Settings.DrawSeconds)
                    {
                        Phase = FightPhase.Ready;
                        PhaseTime = 0f;
                        // The first wind-up may start right away.
                        SinceStrike = m_Settings.SwingInterval - WindUpSeconds;
                        return FightEvent.Drawn;
                    }

                    return FightEvent.None;

                case FightPhase.Ready:
                    float windUpAt = m_Settings.SwingInterval - WindUpSeconds;
                    if (inReach && playerCanBeHit && SinceStrike >= windUpAt)
                    {
                        Phase = FightPhase.WindingUp;
                        // The part of this tick past the start of the wind-up counts, so the rhythm doesn't
                        // drift by a frame per strike; never more, or a late start would skip the wind-up.
                        PhaseTime = Mathf.Clamp(SinceStrike - windUpAt, 0f, seconds);
                        return FightEvent.WindUp;
                    }

                    return FightEvent.None;

                case FightPhase.WindingUp:
                    if (PhaseTime >= WindUpSeconds)
                    {
                        Phase = FightPhase.Ready;
                        SinceStrike = PhaseTime - WindUpSeconds;
                        PhaseTime = 0f;
                        return FightEvent.Strike;
                    }

                    return FightEvent.None;

                default:
                    return FightEvent.None;
            }
        }
    }
}
