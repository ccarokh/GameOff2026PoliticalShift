using System;
using TimeSystem;

/// <summary>The time windows of an election day (<see cref="ElectionSchedule"/>).</summary>
public enum ElectionWindow
{
    /// <summary>Opening hours of the polling station.</summary>
    Voting,

    /// <summary>Counting hours of the counting centre.</summary>
    Counting,
}

/**
 * The opening hours of one election day as time windows on the game clock: Voting
 * (polling station open) and Counting (counting centre open). Each window opens and
 * closes on its own, so they may overlap; systems ask the window they care about
 * (IsPollingStationOpen, Get) or listen to its Opened / Closed.
 *
 * Reset starts every run with the windows of the election it is played for
 * (ElectionStage: 13-20 and 20-02 for the first one, 8-20 and 20-06 for the last,
 * #3520), or with the base windows of the TimeSettings when there is no stage. During the run a
 * window may change (Voting.SetWindow, e.g. an upgrade); the end of the run follows:
 * the run ends - GameClock.Finished - when the later of the two windows closes.
 *
 * Plain C#, owned by the GameManager (GameManager.Schedule), like Disguise and Votes.
 */
public class ElectionSchedule
{
    private GameClock m_Clock;

    public ElectionSchedule()
    {
        Voting = new ScheduledWindow(nameof(Voting), TimeWindow.FromHours(8, 20), new ClockTime(8, 0));
        Counting = new ScheduledWindow(nameof(Counting), TimeWindow.FromHours(20, 6), new ClockTime(8, 0));
        Voting.WindowChanged += OnWindowChanged;
        Counting.WindowChanged += OnWindowChanged;
    }

    public ScheduledWindow Voting { get; }

    public ScheduledWindow Counting { get; }

    public GameClock Clock => m_Clock;

    public bool IsPollingStationOpen => Voting.IsOpen;

    public bool IsCountingOpen => Counting.IsOpen;

    /// <summary>
    /// How far through the voting day the clock is: 0 at the opening, 1 at the closing (#3504).
    /// Clamped, so it is 0 before the station opens and 1 once it has closed.
    /// </summary>
    public float VotingFraction
    {
        get
        {
            if (m_Clock == null)
            {
                return 0f;
            }

            float start = Voting.StartMinute;
            float span = Voting.EndMinute - start;
            return span <= 0f ? 0f : Math.Clamp((m_Clock.ElapsedMinutes - start) / span, 0f, 1f);
        }
    }

    /// <summary>Game minutes since the start when the run ends: when the later window closes.</summary>
    public int EndMinute => Math.Max(Voting.EndMinute, Counting.EndMinute);

    public ScheduledWindow Get(ElectionWindow window)
    {
        return window == ElectionWindow.Voting ? Voting : Counting;
    }

    /// <summary>
    /// Starts a run: the windows of <paramref name="settings"/>, following
    /// <paramref name="clock"/> (null = no clock, the windows only change through Evaluate).
    /// Sets the clock's end of the run.
    /// </summary>
    public void Reset(TimeSettings settings, GameClock clock)
    {
        Reset(settings, clock, null);
    }

    /// <summary>
    /// Starts a run with the opening hours of <paramref name="stage"/> (#3520): the
    /// polling station from its OpenHour to its CloseHour, the counting from there to its
    /// CountingEndHour, and the run starts at the opening hour. Without a stage the base
    /// windows of <paramref name="settings"/> are used.
    /// </summary>
    public void Reset(TimeSettings settings, GameClock clock, PoliticalShift.ElectionStage stage)
    {
        if (m_Clock != clock)
        {
            Voting.Detach();
            Counting.Detach();
            m_Clock = clock;
            Voting.Attach(clock);
            Counting.Attach(clock);
        }

        ClockTime runStart = stage != null
            ? new ClockTime(stage.OpenHour, 0)
            : settings != null ? settings.Clock.StartTime : new ClockTime(8, 0);
        TimeWindow voting = stage != null
            ? TimeWindow.FromHours(stage.OpenHour, stage.CloseHour)
            : settings != null ? settings.Voting : TimeWindow.FromHours(8, 20);
        TimeWindow counting = stage != null
            ? TimeWindow.FromHours(stage.CloseHour, stage.CountingEndHour)
            : settings != null ? settings.Counting : TimeWindow.FromHours(20, 6);

        Voting.Reset(voting, runStart);
        Counting.Reset(counting, runStart);
        UpdateEnd();
    }

    /// <summary>Brings both windows up to date for <paramref name="elapsedMinutes"/> - without a clock (tests).</summary>
    public void Evaluate(float elapsedMinutes)
    {
        Voting.Evaluate(elapsedMinutes);
        Counting.Evaluate(elapsedMinutes);
    }

    private void OnWindowChanged(ScheduledWindow window)
    {
        UpdateEnd();
    }

    private void UpdateEnd()
    {
        if (m_Clock != null)
        {
            m_Clock.SetEnd(EndMinute);
        }
    }
}
