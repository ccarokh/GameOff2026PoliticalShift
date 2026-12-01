using PoliticalShift.Counting;
using PoliticalShift.Sounds;

namespace PoliticalShift.Hud
{
    /**
     * What the stamp of a report says (#3641): reporting a voter in a booth (#3581) or a poll
     * worker at his table (#3543). Pure, so it can be measured in EditMode (ReportStampTests);
     * ElectionHud.ReportStamp puts it on the screen.
     *
     * The title carries the outcome in its word - CAUGHT or INNOCENT, not "REPORTED" in green
     * or red - so it reads without telling the colours apart. The line under it says what it
     * changed. The amounts go in as plain numbers: each language puts its own currency sign
     * where it belongs ("+€25" / "+25 €").
     */
    public readonly struct ReportVerdict
    {
        /// <summary>The title of a hit.</summary>
        public const string CaughtKey = "stamp_caught";

        /// <summary>The title of a report that hit an honest one.</summary>
        public const string InnocentKey = "stamp_innocent";

        /// <summary>A smuggler in the booth: "{0} votes stopped · +€{1}".</summary>
        public const string SmugglerKey = "stamp_smuggler_sub";

        /// <summary>A forging poll worker: "box recounted honestly · +€{0} · −{1} suspicion".</summary>
        public const string ForgerKey = "stamp_forger_sub";

        /// <summary>Anybody honest, by day or night: "+{0} suspicion".</summary>
        public const string FalseKey = "stamp_false_sub";

        private ReportVerdict(bool hit, string subKey, params object[] args)
        {
            Hit = hit;
            SubKey = subKey;
            Args = args;
        }

        /// <summary>The report was right.</summary>
        public bool Hit { get; }

        /// <summary>The key of the line under the title (Hud table).</summary>
        public string SubKey { get; }

        /// <summary>The numbers that go into the line.</summary>
        public object[] Args { get; }

        /// <summary>The key of the title: CAUGHT or INNOCENT.</summary>
        public string TitleKey => Hit ? CaughtKey : InnocentKey;

        /// <summary>What sounds under the stamp's thump: the till for a hit, a dull "nope" for a miss.</summary>
        public SfxSound Sound => Hit ? SfxSound.ReportCaught : SfxSound.ReportFalse;

        /// <summary>A smuggler caught in the booth: the votes he will not cast, the reward.</summary>
        public static ReportVerdict Smuggler(int prevented, int reward) => new(true, SmugglerKey, prevented, reward);

        /// <summary>A forger caught at his table: the reward, and what came off the suspicion.</summary>
        public static ReportVerdict Forger(int reward, int suspicionOff) => new(true, ForgerKey, reward, suspicionOff);

        /// <summary>An honest voter or poll worker reported: the suspicion it added.</summary>
        public static ReportVerdict Innocent(int suspicion) => new(false, FalseKey, suspicion);

        /// <summary>
        /// The verdict on reporting a poll worker (CountingCentre.ReportHelper): false for
        /// <see cref="HelperReportResult.None"/>, where nothing happened and nothing is shown.
        /// A bought poll worker of the player's own is no forger: reporting him is a miss.
        /// </summary>
        public static bool ForHelper(HelperReportResult result, CountingSettings settings, out ReportVerdict verdict)
        {
            switch (result)
            {
                case HelperReportResult.Forger:
                    verdict = Forger(settings.ForgerReportReward, settings.ForgerReportSuspicion);
                    return true;
                case HelperReportResult.False:
                    verdict = Innocent(settings.FalseReportSuspicion);
                    return true;
                default:
                    verdict = default;
                    return false;
            }
        }
    }
}
