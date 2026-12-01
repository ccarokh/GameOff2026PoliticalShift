using System.Globalization;
using UnityEngine;

namespace PoliticalShift.Shifts
{
    /// <summary>Which shift of the election day the punch clock is on (<see cref="ShiftRules"/>).</summary>
    public enum ShiftKind
    {
        /// <summary>The voting window: sneak into the booths.</summary>
        Day,

        /// <summary>The counting window: the boxes at the table.</summary>
        Night,
    }

    /// <summary>What the punch clock is doing right now (<see cref="PunchClock"/>).</summary>
    public enum PunchState
    {
        /// <summary>Nobody punched in yet: the game time stands still and waits for the player.</summary>
        BeforeShift,

        /// <summary>Punched in: the shift runs at normal speed.</summary>
        OnShift,

        /// <summary>Punched out: the whole game runs fast until the window of the shift closes.</summary>
        FastForward,
    }

    /// <summary>What the one line at the bottom of the screen says (<see cref="ShiftRules.LineKind"/>).</summary>
    public enum ShiftLine
    {
        /// <summary>Nothing - the box is away.</summary>
        None,

        /// <summary>The clock's own hint, "[E] Punch in" with its hold bar.</summary>
        Prompt,

        /// <summary>Before the shift: punch in first, then the door opens (#3532).</summary>
        PunchIn,

        /// <summary>The day guide (#3692): go and vote, or change clothes at the mirror.</summary>
        Guide,

        /// <summary>Nothing left to do - punch out to end the shift.</summary>
        Objective,
    }

    /// <summary>Which hint the punch clock shows, and the number it names (0 = none).</summary>
    public readonly struct PunchPrompt
    {
        public PunchPrompt(string key, int count = 0)
        {
            Key = key;
            Count = count;
        }

        /// <summary>Entry of the string table "Interaction".</summary>
        public string Key { get; }

        /// <summary>What is still open ({0} of the entry): costumes or ballot boxes.</summary>
        public int Count { get; }
    }

    /**
     * The small rules of the punch clock (#3521), pure C# - tested in ShiftRulesTests:
     * which shift the clock is on, whether punching out is sensible ("nothing left to do"),
     * what the hint says, and the state the clock goes to on punching in, punching out and
     * every automatic stop.
     *
     * The day shift is over when the player has no booth visit left (DisguiseState:
     * recognized and no costume left); the night shift when no ballot box is left for him -
     * none waiting, none in his hands, none on the table. While both windows are open at
     * once (an upgrade moved them) both have to be done.
     *
     * The same count also decides whether punching out is allowed at all: by night it is not,
     * as long as one box is still waiting (#3521.8). By day it stays the player's choice.
     */
    public static class ShiftRules
    {
        /// <summary>Which shift the player is on: the counting night only once the voting is over.</summary>
        public static ShiftKind Kind(bool votingOpen)
        {
            return votingOpen ? ShiftKind.Day : ShiftKind.Night;
        }

        /// <summary>A shift is running at all (outside of both windows there is nothing to punch out of).</summary>
        public static bool IsShiftRunning(bool votingOpen, bool countingOpen)
        {
            return votingOpen || countingOpen;
        }

        /// <summary>The window the running shift ends with is still open - else the fast forward stops.</summary>
        public static bool ShiftWindowOpen(ShiftKind kind, bool votingOpen, bool countingOpen)
        {
            return kind == ShiftKind.Day ? votingOpen : countingOpen;
        }

        /// <summary>
        /// The player may punch out: a shift is running, the election is not over, the game is
        /// not paused, the player is not in the middle of something (booth, table, computer) -
        /// and no ballot box is left for him (#3521.8). The night is the whole point of the
        /// night: running it out while boxes are still waiting would throw them away unnoticed,
        /// so the clock simply refuses and <see cref="BlockedByBoxes"/> says why.
        /// </summary>
        public static bool CanPunchOut(bool votingOpen, bool countingOpen, bool electionOver, bool paused, bool playerBusy, int boxesLeft)
        {
            return IsShiftRunning(votingOpen, countingOpen) && !electionOver && !paused && !playerBusy
                   && !BlockedByBoxes(countingOpen, boxesLeft);
        }

        /// <summary>
        /// Punching out is refused because boxes are still waiting to be counted. Only while the
        /// counting window is open - a box nobody can reach any more blocks nothing.
        /// </summary>
        public static bool BlockedByBoxes(bool countingOpen, int boxesLeft)
        {
            return countingOpen && boxesLeft > 0;
        }

        /// <summary>
        /// Why the clock refuses, as an entry of the string table "Interaction" with the number
        /// of boxes left ("{0} ballot boxes still to count"). An empty key means it does not refuse.
        /// </summary>
        public static PunchPrompt BlockedPrompt(PunchState state, bool countingOpen, int boxesLeft)
        {
            if (state != PunchState.OnShift || !BlockedByBoxes(countingOpen, boxesLeft))
            {
                return new PunchPrompt(string.Empty);
            }

            return new PunchPrompt(boxesLeft == 1 ? "punch_out_box_one" : "punch_out_boxes", boxesLeft);
        }

        /// <summary>
        /// There is really nothing left to do - the moment the game points the player at the
        /// clock (HUD line, blinking lamp, the one-time card). Day: no booth visit left
        /// (<paramref name="outOfOutfits"/>, DisguiseState.IsOutOfOutfits). Night: no ballot
        /// box left for the player (<paramref name="boxesLeft"/> counts the ones waiting, the
        /// one in his hands and the one on the table). Never while he is in a booth or at the
        /// table (<paramref name="playerBusy"/>).
        /// </summary>
        public static bool NothingLeftToDo(bool votingOpen, bool countingOpen, bool outOfOutfits, int boxesLeft, bool playerBusy)
        {
            if (playerBusy || !IsShiftRunning(votingOpen, countingOpen))
            {
                return false;
            }

            if (votingOpen && !outOfOutfits)
            {
                return false;
            }

            return !countingOpen || boxesLeft <= 0;
        }

        /// <summary>
        /// The hint of the clock: punching in before the shift; otherwise punching out, naming
        /// what the player would be giving up - the costumes of the day (#3521.6: "2 costumes
        /// left - hold to punch out") or the booth visit he could still make without a costume
        /// (<paramref name="canStillVote"/>). The night has no such hint: boxes left do not warn,
        /// they refuse (<see cref="BlockedPrompt"/>).
        /// </summary>
        public static PunchPrompt PromptFor(PunchState state, bool votingOpen, int costumesLeft, bool canStillVote)
        {
            if (state == PunchState.BeforeShift)
            {
                return new PunchPrompt("punch_in");
            }

            if (votingOpen && costumesLeft > 0)
            {
                return new PunchPrompt(costumesLeft == 1 ? "punch_out_costume_one" : "punch_out_costumes", costumesLeft);
            }

            if (votingOpen && canStillVote)
            {
                return new PunchPrompt("punch_out_vote_left");
            }

            return new PunchPrompt("punch_out");
        }

        /// <summary>
        /// Back to the player: Space or gamepad B (like leaving every focus moment, #3491) -
        /// not in the pause, where those buttons belong to the menu.
        /// </summary>
        public static bool CancelPressed(bool spacePressed, bool gamepadBPressed, bool paused)
        {
            return !paused && (spacePressed || gamepadBPressed);
        }

        /// <summary>How far the hold on the clock is (0..1); <paramref name="holdSeconds"/> of real time make 1.</summary>
        public static float HoldProgress(float heldSeconds, float holdSeconds)
        {
            if (holdSeconds <= 0f)
            {
                return 1f;
            }

            float progress = heldSeconds / holdSeconds;
            return progress < 0f ? 0f : progress > 1f ? 1f : progress;
        }

        public static bool HoldDone(float heldSeconds, float holdSeconds)
        {
            return HoldProgress(heldSeconds, holdSeconds) >= 1f;
        }

        /// <summary>
        /// The hint with the hold behind it, e.g. "Hold to punch out  [===...]". Plain ASCII on
        /// purpose - the hint uses the game's font, not a symbol font. Nothing is appended
        /// before the player starts holding.
        /// </summary>
        public static string WithHoldBar(string text, float progress, int cells = 6)
        {
            if (progress <= 0f || cells <= 0)
            {
                return text ?? string.Empty;
            }

            int filled = (int)(HoldProgress(progress, 1f) * cells + 0.5f);
            if (filled > cells)
            {
                filled = cells;
            }

            return (text ?? string.Empty) + "  [" + new string('=', filled) + new string('.', cells - filled) + "]";
        }

        /// <summary>
        /// The next view of the fast forward (#3667): one of <paramref name="count"/> views, never
        /// the one shown now (<paramref name="current"/>). <paramref name="roll"/> is a random 0..1.
        /// </summary>
        public static int NextShot(int current, int count, float roll)
        {
            if (count <= 1)
            {
                return 0;
            }

            int pick = Mathf.Min(count - 2, Mathf.FloorToInt(Mathf.Clamp01(roll) * (count - 1)));
            return pick >= current ? pick + 1 : pick;
        }

        /// <summary>Game minutes until the next cut: between <paramref name="min"/> and <paramref name="max"/>, <paramref name="roll"/> 0..1.</summary>
        public static float NextCutIn(float roll, float min, float max)
        {
            return Mathf.Lerp(min, Mathf.Max(min, max), Mathf.Clamp01(roll));
        }

        /// <summary>
        /// How black the picture is <paramref name="t"/> seconds into a cut: down to black over
        /// <paramref name="fade"/>, the view changes there, back up over the same time.
        /// </summary>
        public static float CutCover(float t, float fade)
        {
            fade = Mathf.Max(0.01f, fade);
            if (t <= 0f || t >= 2f * fade)
            {
                return 0f;
            }

            return t < fade ? t / fade : 2f - t / fade;
        }

        /// <summary>
        /// The player still has to take his time card off the whiteboard before he can punch in
        /// (#3669): only on the first day of a campaign, and only until he has it.
        /// </summary>
        public static bool NeedsTimeCard(int day, bool hasCard)
        {
            return day <= 1 && !hasCard;
        }

        /// <summary>The election whose start teaches the shop (#3691).</summary>
        public const int FirstUpgradeElection = 2;

        /// <summary>
        /// The player still has to buy his first upgrade before he can punch in (#3691): at the
        /// start of the second election, if he owns nothing from the shop yet - one bought on
        /// day 1 already lets this little tutorial lapse. Never when there is nothing he could
        /// buy (too little money, all locked): the day must not stay shut.
        /// </summary>
        public static bool NeedsFirstUpgrade(int election, bool ownsAnything, bool canBuySomething)
        {
            return election == FirstUpgradeElection && !ownsAnything && canBuySomething;
        }

        /// <summary>
        /// What the one yellow box at the bottom of the screen says this frame. There is only
        /// ever one of them: while the player looks at the clock its hint takes the place of the
        /// objective text instead of being written over it as a second line (#3521). Punching in
        /// beats the objective, because before the shift there is nothing else to do. The day
        /// guide (#3692, DayGuide) comes after the punch in and before "nothing left to do" - the
        /// two never ask at the same time, a guide step needs a booth visit or a costume left.
        /// </summary>
        public static ShiftLine LineKind(bool prompt, bool punchIn, bool guide, bool objective)
        {
            if (prompt)
            {
                return ShiftLine.Prompt;
            }

            if (punchIn)
            {
                return ShiftLine.PunchIn;
            }

            if (guide)
            {
                return ShiftLine.Guide;
            }

            return objective ? ShiftLine.Objective : ShiftLine.None;
        }

        /// <summary>The speed of the fast forward as the HUD shows it: "×8", "×2.5".</summary>
        public static string FactorLabel(float factor)
        {
            return "×" + factor.ToString("0.#", CultureInfo.InvariantCulture);
        }

        #region State

        /// <summary>
        /// The game clock stands still: only before the player punched in. Only the clock -
        /// the player walks around meanwhile (#3532, ShiftTime).
        /// </summary>
        public static bool TimeHeld(PunchState state)
        {
            return state == PunchState.BeforeShift;
        }

        /// <summary>The door of the start room keeps the player in until they punched in (#3532).</summary>
        public static bool DoorLocked(PunchState state)
        {
            return state == PunchState.BeforeShift;
        }

        /// <summary>The time factor for a state: the fast forward's, else normal speed.</summary>
        public static float FactorFor(PunchState state, float fastForwardFactor)
        {
            return state == PunchState.FastForward ? fastForwardFactor : GameSpeed.NormalFactor;
        }

        /// <summary>Punching in only works before the shift; the shift then runs.</summary>
        public static PunchState AfterPunchIn(PunchState state)
        {
            return state == PunchState.BeforeShift ? PunchState.OnShift : state;
        }

        /// <summary>Punching out only works on a running shift; the game then runs fast.</summary>
        public static PunchState AfterPunchOut(PunchState state)
        {
            return state == PunchState.OnShift ? PunchState.FastForward : state;
        }

        /// <summary>
        /// Every stop of the fast forward (cancelled, window opened or closed, hit, knocked
        /// out, end of the day, level left) brings the shift back to normal speed.
        /// </summary>
        public static PunchState AfterStop(PunchState state)
        {
            return state == PunchState.FastForward ? PunchState.OnShift : state;
        }

        #endregion
    }
}
