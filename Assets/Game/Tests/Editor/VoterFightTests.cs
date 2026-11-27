using NUnit.Framework;
using PoliticalShift.Voters;

/**
 * A defiant voter fighting back (#3470): drawing the bat, the strike rhythm with the
 * wind-up before each strike, no strikes at a player in a booth, letting go when the
 * player is down, giving up when the player stays out of reach.
 */
public class VoterFightTests
{
    [Test]
    public void FistFight_TheGuardShows_ForHalfOfEverySwing()
    {
        // #3556: between the punches the voter shows its fists guard (HumanEmote, HandPose.Fists).
        // A punch holds the upper body for its seconds; the rest of the interval is the guard's.
        var settings = new VoterFightSettings();
        float longest = System.Math.Max(VoterNpc.PunchJabSeconds, VoterNpc.PunchCrossSeconds);
        Assert.GreaterOrEqual(settings.SwingInterval - longest, 0.5f, "at least half a second of guard per swing");
        Assert.Greater(VoterNpc.PunchJabSeconds, settings.WindUpSeconds, "the jab is still out when the strike lands");
        Assert.Greater(VoterNpc.PunchCrossSeconds, settings.WindUpSeconds, "the cross too");
    }

    private const float Step = 0.01f;

    private static VoterFightSettings Settings()
    {
        return new VoterFightSettings
        {
            SwingInterval = 1.2f,
            WindUpSeconds = 0.45f,
            DrawSeconds = 0.5f,
            Reach = 1.5f,
            GiveUpSeconds = 8f,
        };
    }

    /// <summary>Ticks in small steps for <paramref name="seconds"/>; returns the time of every event of <paramref name="wanted"/>.</summary>
    private static System.Collections.Generic.List<float> Run(VoterFight fight, float seconds, FightEvent wanted,
        bool inReach = true, bool canBeHit = true, bool playerDown = false, float startTime = 0f)
    {
        var times = new System.Collections.Generic.List<float>();
        int steps = (int)System.Math.Round(seconds / Step);
        for (int i = 1; i <= steps; i++)
        {
            if (fight.Tick(Step, inReach, canBeHit, playerDown) == wanted)
            {
                times.Add(startTime + i * Step);
            }
        }

        return times;
    }

    /// <summary>A fight ticked in reach until the bat is drawn.</summary>
    private static VoterFight Drawn(VoterFightSettings settings = null, bool inReach = true)
    {
        var fight = new VoterFight(settings ?? Settings());
        for (int i = 0; i < 1000 && fight.Tick(Step, inReach, true, false) != FightEvent.Drawn; i++)
        {
        }

        return fight;
    }

    [Test]
    public void StartsByDrawingTheBat()
    {
        var fight = new VoterFight(Settings());

        Assert.AreEqual(FightPhase.Drawing, fight.Phase);
        var drawn = Run(fight, 0.6f, FightEvent.Drawn);

        Assert.AreEqual(1, drawn.Count);
        Assert.AreEqual(0.5f, drawn[0], 0.015f);
    }

    [Test]
    public void NoStrikeWhileDrawing()
    {
        var fight = new VoterFight(Settings());

        Assert.IsEmpty(Run(fight, 0.45f, FightEvent.WindUp));
    }

    [Test]
    public void InReach_StrikesEveryInterval_EachAfterAWindUp()
    {
        var fight = Drawn();

        var log = new System.Collections.Generic.List<(float time, FightEvent ev)>();
        for (int i = 1; i <= 500; i++)
        {
            FightEvent ev = fight.Tick(Step, true, true, false);
            if (ev != FightEvent.None)
            {
                log.Add((i * Step, ev));
            }
        }

        // Wind-up right away, strike after it, then every 1.2 s.
        Assert.AreEqual(FightEvent.WindUp, log[0].ev);
        Assert.AreEqual(FightEvent.Strike, log[1].ev);
        Assert.AreEqual(0.45f, log[1].time - log[0].time, 0.015f, "the wind-up before the strike");

        Assert.AreEqual(FightEvent.WindUp, log[2].ev);
        Assert.AreEqual(FightEvent.Strike, log[3].ev);
        Assert.AreEqual(1.2f, log[3].time - log[1].time, 0.015f, "one strike every interval");
        Assert.AreEqual(0.45f, log[3].time - log[2].time, 0.015f);
    }

    [Test]
    public void OtherInterval_IsUsed()
    {
        VoterFightSettings settings = Settings();
        settings.SwingInterval = 2f;
        var fight = Drawn(settings);

        var strikes = Run(fight, 6.1f, FightEvent.Strike);

        Assert.AreEqual(3, strikes.Count);
        Assert.AreEqual(2f, strikes[1] - strikes[0], 0.015f);
    }

    [Test]
    public void OutOfReach_NoWindUp()
    {
        var fight = Drawn(inReach: false);

        Assert.IsEmpty(Run(fight, 3f, FightEvent.WindUp, inReach: false));
    }

    [Test]
    public void ComingIntoReachLate_StillAFullWindUp()
    {
        var fight = Drawn();
        Run(fight, 3f, FightEvent.None, inReach: false);

        float windUp = -1f, strike = -1f;
        for (int i = 1; i <= 100 && strike < 0f; i++)
        {
            FightEvent ev = fight.Tick(Step, true, true, false);
            if (ev == FightEvent.WindUp)
            {
                windUp = i * Step;
            }
            else if (ev == FightEvent.Strike)
            {
                strike = i * Step;
            }
        }

        Assert.AreEqual(0.01f, windUp, 0.015f, "right away");
        Assert.AreEqual(0.45f, strike - windUp, 0.015f, "the warning is never cut short");
    }

    [Test]
    public void PlayerInABooth_NoStrike()
    {
        var fight = Drawn();

        Assert.IsEmpty(Run(fight, 3f, FightEvent.WindUp, canBeHit: false), "can't be hit (in a booth): no wind-up");
    }

    [Test]
    public void StrikeLands_OnlyInReachAndHittable()
    {
        Assert.IsTrue(VoterFight.StrikeLands(1.4f, 1.5f, true));
        Assert.IsFalse(VoterFight.StrikeLands(1.6f, 1.5f, true), "stepped away during the wind-up");
        Assert.IsFalse(VoterFight.StrikeLands(1f, 1.5f, false), "in a booth or knocked out");
    }

    [Test]
    public void PlayerDown_LetsGo()
    {
        var fight = new VoterFight(Settings());
        Run(fight, 1f, FightEvent.None);

        Assert.AreEqual(FightEvent.PlayerDown, fight.Tick(Step, true, false, true));
        Assert.IsTrue(fight.IsOver);
        Assert.AreEqual(FightEvent.None, fight.Tick(Step, true, true, false), "over is over");
    }

    [Test]
    public void OutOfReachForEightSeconds_GivesUp()
    {
        var fight = Drawn();

        var escaped = Run(fight, 8.2f, FightEvent.Escaped, inReach: false);

        Assert.AreEqual(1, escaped.Count);
        Assert.AreEqual(8f, escaped[0], 0.015f, "8 s out of reach in a row");
        Assert.IsTrue(fight.IsOver);
    }

    [Test]
    public void BackInReach_StartsTheEightSecondsOver()
    {
        var fight = new VoterFight(Settings());
        Run(fight, 7f, FightEvent.None, inReach: false);
        fight.Tick(Step, true, true, false);

        Assert.AreEqual(0f, fight.OutOfReachFor);
        Assert.IsEmpty(Run(fight, 7.5f, FightEvent.Escaped, inReach: false));
        Assert.AreEqual(1, Run(fight, 0.6f, FightEvent.Escaped, inReach: false).Count);
    }

    [Test]
    public void InABoothForEightSeconds_GivesUp_EvenRightNextToIt()
    {
        var fight = Drawn();

        // Close by, but the player can't be hit in there: counts as out of reach.
        var escaped = Run(fight, 8.1f, FightEvent.Escaped, inReach: true, canBeHit: false);

        Assert.AreEqual(1, escaped.Count);
        Assert.AreEqual(8f, escaped[0], 0.015f);
    }

    [Test]
    public void WindUp_NeverLongerThanTheInterval()
    {
        VoterFightSettings settings = Settings();
        settings.WindUpSeconds = 5f;

        Assert.AreEqual(1.2f, new VoterFight(settings).WindUpSeconds, 1e-5f);
    }
}
