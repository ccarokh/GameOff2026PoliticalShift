using TimeSystem;
using UnityEngine;

/**
 * The one place where the time of a run is set (#3448): how fast the game clock
 * runs, when the run starts and the base opening hours of the election day. All
 * other systems take their time values from here, through the GameManager
 * (GameManager.TimeSettings, GameManager.Clock, GameManager.Schedule).
 *
 * The election day is a set of time windows, not a sequence of phases: voting and
 * counting are separate windows that may overlap, and upgrades may move them during
 * a run (ElectionSchedule.Voting.SetWindow) - the values here stay the base of every
 * new run. The run ends when the last window has closed.
 *
 * Durations that run in real time and belong to one system stay with it, e.g. the
 * booth time limit (BallotMiniGameController.roundDuration, #3453). The look of day
 * and night (sunrise, sunset, light colours) is in the DayNightProfile of the scene's
 * DayNightCycle.
 */
[CreateAssetMenu(fileName = "TimeSettings", menuName = "Political Shift/Time Settings")]
public class TimeSettings : ScriptableObject
{
    [Tooltip("How fast the game clock runs (real seconds per game hour) and when a run starts (game time).")]
    [SerializeField]
    private ClockConfig m_Clock = new(ClockConfig.DefaultRealSecondsPerGameHour, new ClockTime(8, 0));

    [Tooltip("Opening hours of the polling station (game time): the voting booths take votes, voters come in, the voting room is open.")]
    [SerializeField]
    private TimeWindow m_Voting = TimeWindow.FromHours(8, 20);

    [Tooltip("Counting hours (game time): the counting centre is open. Earlier end than start = the next day.")]
    [SerializeField]
    private TimeWindow m_Counting = TimeWindow.FromHours(20, 6);

    public ClockConfig Clock => m_Clock;

    public TimeWindow Voting => m_Voting;

    public TimeWindow Counting => m_Counting;

    /// <summary>
    /// The clock of these settings, but starting at <paramref name="hour"/> - every
    /// election of the ladder opens its polling station at its own hour (#3520,
    /// ElectionStage.OpenHour) and the day starts there.
    /// </summary>
    public ClockConfig ClockAt(int hour)
    {
        return new ClockConfig(m_Clock.RealSecondsPerGameHour, new ClockTime(Mathf.Clamp(hour, 0, 23), 0));
    }

    /// <summary>Settings with the built-in defaults, for a GameManager without an asset.</summary>
    public static TimeSettings CreateDefault()
    {
        var settings = CreateInstance<TimeSettings>();
        settings.name = "TimeSettings (defaults)";
        settings.hideFlags = HideFlags.DontSave;
        return settings;
    }
}
