using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.Guard;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A guard turns to a fight he hears (#3577): a hit, the hammer's squeak or a voter going down
/// within his hearing - through a wall only a shorter way - turns him to it; he looks there a
/// few seconds once he faces it, then turns back. Not during a chase, a truce or off duty.
/// </summary>
public class GuardHearingTests
{
    private static GuardHearingSettings Defaults => new();

    [Test]
    public void TheReach_IsTheRangeTimesTheLoudness_AndShorterThroughAWall()
    {
        GuardHearingSettings settings = Defaults;
        Assert.AreEqual(settings.Range, GuardHearingRules.Reach(settings, GameNoise.Hit, false), 1e-5f);
        Assert.AreEqual(settings.Range * settings.WallFactor, GuardHearingRules.Reach(settings, GameNoise.Hit, true), 1e-5f);
        Assert.Greater(GuardHearingRules.Reach(settings, GameNoise.Squeak, false), GuardHearingRules.Reach(settings, GameNoise.Hit, false),
            "the squeak carries farther");
        Assert.AreEqual(0f, GuardHearingRules.Reach(settings, 0f, false), "no noise, no reach");
        Assert.AreEqual(0f, GuardHearingRules.Reach(null, 1f, false));
    }

    [Test]
    public void AHitBehindHisBack_InTheCorridor_IsHeard_BehindAWall_NotAsFar()
    {
        GuardHearingSettings settings = Defaults;
        Assert.IsTrue(GuardHearingRules.Hears(settings, 7f, GameNoise.Hit, false), "7 m down the corridor");
        Assert.IsFalse(GuardHearingRules.Hears(settings, 7f, GameNoise.Hit, true), "7 m behind a wall");
        Assert.IsTrue(GuardHearingRules.Hears(settings, 3f, GameNoise.Hit, true), "right behind the wall");
        Assert.IsFalse(GuardHearingRules.Hears(settings, settings.Range + 0.5f, GameNoise.Hit, false), "too far even in the open");

        settings.WallFactor = 0f;
        Assert.IsFalse(GuardHearingRules.Hears(settings, 0.5f, GameNoise.Hit, true), "wall factor 0: nothing through a wall");
    }

    [Test]
    public void HeListens_OnlyOnDuty_NotInAChase_NotInATruce()
    {
        Assert.IsTrue(GuardHearingRules.Listens(true, false, false));
        Assert.IsFalse(GuardHearingRules.Listens(false, false, false), "off duty: the night round, his break");
        Assert.IsFalse(GuardHearingRules.Listens(true, true, false), "after the player or on his way back");
        Assert.IsFalse(GuardHearingRules.Listens(true, false, true), "a truce");
    }

    [Test]
    public void HeTurns_TheShortWayRound_AtHisSpeed()
    {
        Assert.AreEqual(90f, GuardHearingRules.TurnYaw(0f, 180f, 270f, 1f / 3f), 1e-3f, "a third of a second at 270 °/s");
        Assert.AreEqual(-30f, Mathf.DeltaAngle(0f, GuardHearingRules.TurnYaw(10f, 300f, 40f, 1f)), 1e-3f, "from 10 towards 300: down through 0");
        Assert.AreEqual(180f, GuardHearingRules.TurnYaw(170f, 180f, 270f, 1f), 1e-3f, "never past the target");
        Assert.AreEqual(180f, GuardHearingRules.YawTo(Vector3.zero, new Vector3(0f, 2f, -5f), 0f), 1e-3f, "behind him");
        Assert.AreEqual(90f, GuardHearingRules.YawTo(Vector3.zero, new Vector3(3f, 0f, 0f), 0f), 1e-3f);
        Assert.AreEqual(42f, GuardHearingRules.YawTo(Vector3.zero, Vector3.up, 42f), "on top of him: as he is");
        Assert.IsTrue(GuardHearingRules.Faces(359f, 2f));
        Assert.IsFalse(GuardHearingRules.Faces(0f, 20f));
    }

    [Test]
    public void HeLooks_AFewSeconds_OnceHeFacesIt_ThenTurnsBack()
    {
        GuardHearingSettings settings = Defaults;
        var listen = new GuardListen(settings);
        Assert.IsFalse(listen.Steers, "nothing heard");

        listen.Hear(new Vector3(1f, 0f, -6f));
        Assert.AreEqual(ListenPhase.Looking, listen.Phase);
        Assert.AreEqual(new Vector3(1f, 0f, -6f), listen.Point);

        listen.Tick(10f, false);
        Assert.AreEqual(ListenPhase.Looking, listen.Phase, "still turning: the look has not begun");

        listen.Tick(settings.LookSeconds - 0.1f, true);
        Assert.AreEqual(ListenPhase.Looking, listen.Phase);
        listen.Tick(0.2f, true);
        Assert.AreEqual(ListenPhase.Returning, listen.Phase, "looked long enough");
        Assert.IsTrue(listen.Steers, "turning back is his too");

        listen.Back();
        Assert.AreEqual(ListenPhase.Idle, listen.Phase, "back: his routine has him");
    }

    [Test]
    public void ANewNoise_StartsTheLookAfresh_ACancel_EndsIt()
    {
        var listen = new GuardListen(Defaults);
        listen.Hear(Vector3.forward);
        listen.Tick(100f, true);
        Assert.AreEqual(ListenPhase.Returning, listen.Phase);

        listen.Hear(Vector3.left);
        Assert.AreEqual(ListenPhase.Looking, listen.Phase, "another hit while he turns back");
        Assert.AreEqual(Vector3.left, listen.Point);
        Assert.AreEqual(Defaults.LookSeconds, listen.LookLeft, 1e-5f);

        listen.Back();
        Assert.AreEqual(ListenPhase.Looking, listen.Phase, "Back only ends the turning back");

        listen.Cancel();
        Assert.IsFalse(listen.Steers, "a chase begins: the noise lets go");
    }

    [Test]
    public void TheNoiseBus_PassesOnWhereAndHowLoud()
    {
        Vector3 heardAt = Vector3.zero;
        float heard = 0f;
        int count = 0;
        void Listener(Vector3 point, float loudness)
        {
            heardAt = point;
            heard = loudness;
            count++;
        }

        GameNoise.Made += Listener;
        try
        {
            GameNoise.Make(new Vector3(2f, 1f, 3f), GameNoise.Squeak);
            GameNoise.Make(Vector3.one, 0f);
        }
        finally
        {
            GameNoise.Made -= Listener;
        }

        Assert.AreEqual(1, count, "a loudness of 0 is no noise");
        Assert.AreEqual(new Vector3(2f, 1f, 3f), heardAt);
        Assert.AreEqual(GameNoise.Squeak, heard);
    }

    [Test]
    public void TheDaySettings_HaveTheHearing_AndTheAssetToo()
    {
        GuardDaySettings defaults = GuardDaySettings.CreateDefault();
        try
        {
            Assert.IsNotNull(defaults.Hearing);
            Assert.Greater(defaults.Hearing.Range, 5f, "he hears down the corridor");
            Assert.That(defaults.Hearing.WallFactor, Is.InRange(0.1f, 0.6f), "a wall takes most of it");
            Assert.That(defaults.Hearing.LookSeconds, Is.InRange(1f, 6f), "a few seconds");
            Assert.Greater(defaults.Hearing.TurnSpeed, 90f);
        }
        finally
        {
            Object.DestroyImmediate(defaults);
        }

        var asset = AssetDatabase.LoadAssetAtPath<GuardDaySettings>("Assets/Config/Guards/GuardDaySettings.asset");
        Assert.IsNotNull(asset);
        Assert.IsNotNull(asset.Hearing);
        Assert.Greater(asset.Hearing.Range, 0f);
    }
}
