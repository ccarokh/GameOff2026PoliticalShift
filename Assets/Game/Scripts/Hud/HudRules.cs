using PoliticalShift.BallotMiniGame;

namespace PoliticalShift.Hud
{
    /// <summary>How close the poll worker is: the booth HUD's colour and urgency.</summary>
    public enum BoothPhase
    {
        Safe,
        Warn,
        Danger,
    }

    /// <summary>The step of the current ballot, as the booth HUD shows it.</summary>
    public enum BallotStep
    {
        Take,
        Mark,
        Fold,
        Insert,
    }

    /**
     * The decisions of the HUD as pure functions, testable in EditMode: when the
     * projection and the closing warning show, how urgent the booth is, which step of
     * the ballot the player is at and what a booth visit is worth.
     */
    public static class HudRules
    {
        /// <summary>
        /// Whether the score bug's first row says how many votes are missing (#3620): while the
        /// player is behind or level. Level is not enough - a tie only pays half - so it is "1 missing".
        /// </summary>
        public static bool ShowsNeed(int lead)
        {
            return lead <= 0;
        }

        /// <summary>
        /// The number in the score bug's first row (#3620): ahead, the lead; behind or level, the votes
        /// still needed to win - one more than the gap. The halftime headline (ShiftFacts.VotesToFind)
        /// is the same number.
        /// </summary>
        public static int ScoreValue(int lead)
        {
            return ShowsNeed(lead) ? 1 - lead : lead;
        }

        /// <summary>
        /// The projection shows by itself at every <paramref name="everyHours"/>-th full game
        /// hour of the run - not at the start, not at the closing of the polling station
        /// (that one has its own), not at or after the end.
        /// </summary>
        public static bool ProjectionDue(int elapsedMinute, int everyHours, int votingEndMinute, float runEndMinute)
        {
            if (everyHours <= 0 || elapsedMinute <= 0 || elapsedMinute % 60 != 0)
            {
                return false;
            }

            return (elapsedMinute / 60) % everyHours == 0 && elapsedMinute != votingEndMinute && elapsedMinute < runEndMinute;
        }

        /// <summary>The warning comes <paramref name="minutesBefore"/> game minutes before the polling station closes, while it is open.</summary>
        public static bool PreWarnDue(int elapsedMinute, bool votingOpen, int votingEndMinute, int minutesBefore)
        {
            return votingOpen && minutesBefore > 0 && elapsedMinute == votingEndMinute - minutesBefore;
        }

        public static BoothPhase Phase(float secondsLeft, float warnAt, float dangerAt)
        {
            if (secondsLeft <= dangerAt)
            {
                return BoothPhase.Danger;
            }

            return secondsLeft <= warnAt ? BoothPhase.Warn : BoothPhase.Safe;
        }

        public static BallotStep Step(BallotState state, bool hasInk)
        {
            switch (state)
            {
                case BallotState.Moving:
                case BallotState.OnTable:
                    return hasInk ? BallotStep.Fold : BallotStep.Mark;
                case BallotState.Folding:
                    return BallotStep.Fold;
                case BallotState.Folded:
                case BallotState.DraggingFolded:
                case BallotState.Inserting:
                case BallotState.Done:
                    return BallotStep.Insert;
                default:
                    return BallotStep.Take;
            }
        }

        /// <summary>
        /// What leaving the booth now is worth: <paramref name="reward"/> per valid ballot for the
        /// player's party, minus <paramref name="penalty"/> per vote for the opponent - the same sum
        /// as VotingBooth.Payout. Invalid ballots are neutral (#3529), so they are no argument.
        /// </summary>
        public static int BoothMoney(int own, int opponent, int reward, int penalty)
        {
            return own * reward - opponent * penalty;
        }

        /// <summary>
        /// The money of a booth visit with the streak: <paramref name="ownUnits"/> = the own votes
        /// with the best multiplier of the visit, like VotingBooth.Payout.
        /// </summary>
        public static int BoothMoney(float ownUnits, int opponent, int reward, int penalty)
        {
            return UnityEngine.Mathf.RoundToInt(ownUnits * reward) - opponent * penalty;
        }

        /// <summary>
        /// The receipt of a booth visit, line by line: the votes for the own party at the normal
        /// reward, what the best multiplier of the streak adds on top, the penalty for the votes
        /// for the opponent (<paramref name="wrong"/>, VotingBooth.WrongBallots - no invalid ones,
        /// #3529) - and the total, which is the payout (VotingBooth.Payout).
        /// </summary>
        public static BoothReceipt Receipt(int own, int wrong, float rewardUnits, int reward, int penalty)
        {
            float units = rewardUnits >= 0f ? rewardUnits : own;
            int votes = own * reward;
            int withStreak = UnityEngine.Mathf.RoundToInt(units * reward);
            return new BoothReceipt(votes, withStreak - votes, wrong * penalty, withStreak - wrong * penalty);
        }

        /// <summary>A multiplier for the HUD: "×1.5" / "×1,5", "×2".</summary>
        public static string Multiplier(float value, System.Globalization.CultureInfo culture)
        {
            return "×" + value.ToString("0.##", culture);
        }

        /// <summary>
        /// "Click to play" (#3527): only in the browser, where the pointer lock can be
        /// refused, and only while the player waits for the click that captures the cursor.
        /// </summary>
        public static bool ClickToPlayVisible(bool inBrowser, bool waitingForCursorClick)
        {
            return inBrowser && waitingForCursorClick;
        }

        /// <summary>
        /// Whether the campaign fund counts (#3640): whenever the score bug shows it, focused camera
        /// or not - at the upgrade PC, in a booth and at the counting table too. Tied to the whole
        /// HUD it stood still there and counted a purchase only once the player had left.
        /// </summary>
        public static bool FundTicks(bool scoreShown, bool cameraFocused)
        {
            return scoreShown;
        }

        /// <summary>The booth number from its name ("VotingBooth_09" = 9); 0 without a number.</summary>
        public static int BoothNumber(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return 0;
            }

            int end = name.Length;
            int start = end;
            while (start > 0 && char.IsDigit(name[start - 1]))
            {
                start--;
            }

            return start < end && int.TryParse(name.Substring(start), out int number) ? number : 0;
        }
    }

    /// <summary>The lines of a booth visit's receipt (see HudRules.Receipt); all in money.</summary>
    public readonly struct BoothReceipt
    {
        public BoothReceipt(int votes, int streak, int penalty, int total)
        {
            Votes = votes;
            Streak = streak;
            Penalty = penalty;
            Total = total;
        }

        /// <summary>The votes for the own party at the normal reward.</summary>
        public int Votes { get; }

        /// <summary>What the best multiplier of the streak added.</summary>
        public int Streak { get; }

        /// <summary>The penalty for the votes for the opponent (positive; invalid ballots cost nothing, #3529).</summary>
        public int Penalty { get; }

        public int Total { get; }
    }
}
