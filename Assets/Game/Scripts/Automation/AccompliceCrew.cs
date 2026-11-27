using System.Collections.Generic;
using Player;
using PoliticalShift.Characters;
using PoliticalShift.Hud;
using PoliticalShift.Shop;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Automation
{
    /**
     * The player's complices for one election day (#3504): hires them when the polling station
     * opens, keeps them going and rolls the checks a guard makes on them.
     *
     * Lives on the VoterSpawner, which owns the queue and the booths - so the complices use the
     * very same machinery as every other voter and nothing about the hall had to be built twice.
     *
     * What it decides, all of it out of AccompliceRules:
     * - how many there are (the shop's level) and how many booth visits each has (his costumes),
     * - when each of them gets his one or two checks of the day, spread over the voting hours in
     *   equal windows so that two never land in the same minute,
     * - what a warned and a missed check come to, and what the player is told about it.
     *
     * The seeds are fixed (Seed + index), so they are the same two faces every day - the player
     * is supposed to recognise his own people, not meet strangers who happen to wear his colours.
     */
    public class AccompliceCrew : MonoBehaviour
    {
        /// <summary>The seed the first complice's look is built from; the second gets the next one.</summary>
        private const int Seed = 0x5A17;

        private sealed class Check
        {
            public float At;
            public bool Done;
        }

        private readonly List<AccompliceNpc> m_Crew = new();
        private readonly Dictionary<AccompliceNpc, List<Check>> m_Checks = new();
        private VoterSpawner m_Spawner;
        private bool m_Hired;

        /// <summary>Real seconds a check leaves the player to get there and press E.</summary>
        public float ControlSeconds { get; private set; } = AccompliceRules.DefaultControlSeconds;

        /// <summary>The complices on the payroll today.</summary>
        public IReadOnlyList<AccompliceNpc> Crew => m_Crew;

        /// <summary>
        /// Votes his people have brought in today. Counted as they come in rather than read off
        /// the figures: a complice who has used up his costumes walks home and is destroyed with
        /// the other voters, and the day's number may not go with him.
        /// </summary>
        public int Votes { get; private set; }

        /// <summary>Complices hired today, however many of them are still in the building.</summary>
        public int Hired { get; private set; }

        /// <summary>Complices who can still vote today.</summary>
        public int Working
        {
            get
            {
                int working = 0;
                foreach (AccompliceNpc one in m_Crew)
                {
                    if (one != null && !one.IsOutForToday && one.RunsLeft > 0)
                    {
                        working++;
                    }
                }

                return working;
            }
        }

        /// <summary>One of them is being checked right now - what the HUD row goes by.</summary>
        public AccompliceNpc Checked
        {
            get
            {
                foreach (AccompliceNpc one in m_Crew)
                {
                    if (one != null && one.CanBeWarned)
                    {
                        return one;
                    }
                }

                return null;
            }
        }

        /// <summary>The polling station is open - complices only work while it is.</summary>
        public bool IsOpen => m_Spawner != null && m_Spawner.IsOpen;

        /// <summary>Where they change: the mirror in the storage room, the player's own.</summary>
        public Vector3 MirrorPoint { get; private set; }

        /// <summary>
        /// The player is at the mirror - a complice waits in front of it rather than pushing in.
        ///
        /// Changing is instant for the player (a fade, DressingMirror), so there is no lasting
        /// state to ask: standing there is what makes a complice wait, which is also what the
        /// player sees.
        /// </summary>
        public bool IsMirrorBusy
        {
            get
            {
                PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
                return m_Mirror != null && player != null
                       && Vector3.Distance(player.transform.position, m_Mirror.transform.position) <= MirrorRange;
            }
        }

        /// <summary>How close to the mirror the player counts as standing at it (m).</summary>
        private const float MirrorRange = 2.5f;

        private DressingMirror m_Mirror;

        private void Awake()
        {
            m_Spawner = GetComponent<VoterSpawner>();
        }

        private void Start()
        {
            m_Mirror = FindAnyObjectByType<DressingMirror>();
            MirrorPoint = m_Mirror != null ? m_Mirror.transform.position : transform.position;
        }

        private void Update()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsElectionOver || m_Spawner == null)
            {
                return;
            }

            if (!IsOpen)
            {
                // The station is shut: the day is over for them, and the next opening hires
                // again from scratch. No outside call needed - the schedule is the whole signal.
                // Also when nobody came today (#3608): no place stays held over the night for a
                // payroll that never got in, and the count starts again from zero.
                if (m_Hired || m_Crew.Count > 0 || Hired > 0 || m_Spawner.AccompliceReserve > 0)
                {
                    BeginDay();
                }

                return;
            }

            Reserve(manager);
            Hire(manager);
            RunChecks(manager);
        }

        /// <summary>
        /// Tells the spawner how many queue places to hold for the player's people (#3504):
        /// those on the payroll who are not standing in the queue at this moment - the one at
        /// the mirror, and the ones not hired yet at the opening.
        ///
        /// Without it they could never get in. The queue is kept full on purpose (#3507), so a
        /// complice walking up to the back of it would find no place, all day long. Measured in
        /// play mode on 25.11.2026 before the reserve existed: 43 voters in the hall, 0 of the 2
        /// complices ever got a place.
        /// </summary>
        private void Reserve(GameManager manager)
        {
            if (m_Spawner == null)
            {
                return;
            }

            // A complice who has gone home is destroyed like any voter. Dropping him here is what
            // frees his queue place again - measured in play mode on 25.11.2026: without it two
            // of the five places stayed held for men who had long since left the building.
            for (int i = m_Crew.Count - 1; i >= 0; i--)
            {
                if (m_Crew[i] == null)
                {
                    m_Crew.RemoveAt(i);
                }
            }

            int payroll = AccompliceRules.Count(UpgradeEffects.Accomplices(manager.Shop));
            // Places are held only for men coming back to the queue (#3588): not for those
            // standing in it already, not for those on their way to a booth or voting in it, not
            // for those whose day is over, and not for those who have left.
            int comingBack = 0;
            foreach (AccompliceNpc one in m_Crew)
            {
                if (one != null && one.Voter != null && AccompliceRules.NeedsQueuePlace(
                        m_Spawner.Queue.Contains(one.Voter), one.IsComingBack, one.IsOutForToday, one.RunsLeft))
                {
                    comingBack++;
                }
            }

            // Plus the ones not hired yet, who are still to come in through the door.
            m_Spawner.AccompliceReserve = AccompliceRules.QueueReserve(payroll, Hired, comingBack);
        }

        /// <summary>
        /// Puts the day's complices into the queue, once, when the station opens. They come in
        /// through the entrance like everybody else and queue like everybody else.
        ///
        /// The payroll is counted every frame, not only at the opening (#3608): the shop is open
        /// all day, and complices bought while the station is open are hired the same day, through
        /// the same door. Counted once, a payroll of zero at the opening kept them away all day,
        /// while Reserve held their places in the queue.
        /// </summary>
        private void Hire(GameManager manager)
        {
            int count = AccompliceRules.Count(UpgradeEffects.Accomplices(manager.Shop));
            m_Hired = AccompliceRules.StillToHire(count, Hired) == 0;
            if (m_Hired)
            {
                return;
            }

            int costumes = AccompliceRules.Costumes(AccompliceRules.DefaultCostumes,
                UpgradeEffects.AccompliceCostumes(manager.Shop));
            int runs = AccompliceRules.RunsEach(costumes);

            // From the ones already standing in the queue, not from zero: the hall can be too
            // full for a man at the moment the station opens (the queue is kept full, #3507), and
            // starting the loop over would hire the first one again and again. Measured in play
            // mode on 25.11.2026 before this: three men on a payroll of two, all with one seed.
            for (int i = Hired; i < count; i++)
            {
                if (!Add(manager, runs, i))
                {
                    // No place for him yet; the rest of the payroll waits for the next frame.
                    return;
                }
            }

            m_Hired = Hired >= count;
        }

        /// <summary>Hires complice number <paramref name="index"/>; false while the hall has no place for him.</summary>
        private bool Add(GameManager manager, int runs, int index)
        {
            VoterNpc voter = m_Spawner.SpawnAccomplice(Seed + index);
            if (voter == null)
            {
                return false;
            }

            // He votes for the player, and he shows it: the sash and the pin of the voters in the
            // player's colour, the same markers his bought counter wears at night (#3506).
            voter.Prepare(manager.PlayerParty, false, voter.VoteDuration, voter.transform.position, voter.Route);
            if (voter.Appearance != null)
            {
                VoterPartyMarkers.Dress(voter.Appearance, manager.PlayerParty, new VoterPartyMarkers.Choice
                {
                    Far = VoterPartyMarkers.FarMarker.Sash,
                    Near = VoterPartyMarkers.NearMarker.Pin,
                });
            }

            AccompliceNpc one = voter.gameObject.AddComponent<AccompliceNpc>();
            one.Setup(this, runs);

            // E at the figure while he is being checked - the running over is the content (#3504).
            voter.gameObject.AddComponent<AccompliceWarning>().Bind(this);

            // His own report station goes: he is the player's man, there is nothing to report.
            if (voter.TryGetComponent(out VoterReport report))
            {
                Destroy(report);
            }

            m_Crew.Add(one);
            m_Checks[one] = RollChecks(manager.Schedule.VotingFraction);
            Hired++;
            return true;
        }

        /// <summary>
        /// The one or two moments of the day a guard looks at this complice - in what is left of
        /// the day after <paramref name="from"/>, so a man hired in the middle of it is not
        /// checked the moment he walks in (#3608).
        /// </summary>
        private List<Check> RollChecks(float from)
        {
            int count = AccompliceRules.ControlsPerDay(Random.value,
                AccompliceRules.DefaultControlsMin, AccompliceRules.DefaultControlsMax);
            var checks = new List<Check>(count);
            for (int i = 0; i < count; i++)
            {
                checks.Add(new Check { At = AccompliceRules.ControlAt(i, count, Random.value, from) });
            }

            return checks;
        }

        /// <summary>Starts the checks whose moment of the day has come.</summary>
        private void RunChecks(GameManager manager)
        {
            float day = manager.Schedule.VotingFraction;
            ControlSeconds = AccompliceRules.DefaultControlSeconds;
            foreach (AccompliceNpc one in m_Crew)
            {
                if (one == null || one.IsOutForToday || !m_Checks.TryGetValue(one, out List<Check> checks))
                {
                    continue;
                }

                foreach (Check check in checks)
                {
                    if (!check.Done && day >= check.At)
                    {
                        check.Done = true;
                        one.BeginCheck();
                        break;
                    }
                }
            }
        }

        /// <summary>The player pressed E on a checked complice in time (AccompliceReport).</summary>
        public void Warn(AccompliceNpc one)
        {
            if (one == null)
            {
                return;
            }

            int saved = one.Warn();
            if (saved > 0)
            {
                ElectionHud.Instance?.Report(true, OneOrMany("msg_accomplice_warned", saved), saved);
            }
        }

        /// <summary>A check ran out unanswered: the complice is out for today and the player pays.</summary>
        public void OnCheckMissed(AccompliceNpc one)
        {
            if (one == null)
            {
                return;
            }

            int lost = one.Expose();
            GameManager manager = GameManager.Instance;
            manager?.Suspicion.Add(AccompliceRules.DefaultMissSuspicion);
            ElectionHud.Instance?.Report(false, OneOrMany("msg_accomplice_exposed", lost), lost,
                AccompliceRules.DefaultMissSuspicion);
        }

        /// <summary>
        /// The line for <paramref name="key"/> when <paramref name="count"/> votes are at stake:
        /// the "_one" line for a single one, the counted line for the rest (#3610). The popup
        /// names an exact number, and "1 votes" would make the only exact number in it read
        /// like an estimate.
        /// </summary>
        private static string OneOrMany(string key, int count)
        {
            return count == 1 ? key + "_one" : key;
        }

        /// <summary>One of them has voted - the score row shows the number, no popup (#3542).</summary>
        public void OnVoted(AccompliceNpc one)
        {
            Votes++;
        }

        /// <summary>Back from the mirror into the queue; false when the hall has no room for him.</summary>
        public bool TryRejoin(VoterNpc voter)
        {
            return m_Spawner != null && m_Spawner.TryRejoinQueue(voter);
        }

        /// <summary>A new election day: the crew is hired again from scratch.</summary>
        public void BeginDay()
        {
            m_Crew.Clear();
            m_Checks.Clear();
            m_Hired = false;
            Hired = 0;
            Votes = 0;
            if (m_Spawner != null)
            {
                m_Spawner.AccompliceReserve = 0;
            }
        }
    }
}
