using System.Reflection;
using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * The water pistol's stream (#3548): a tank of 100 that the stream drains while the button
 * is held (10 a second by default), empty it stops, a water cooler fills it up again, the
 * slot bar shows the whole fill level ("73"). A voter in the stream takes one squirt per
 * stream (#3678) and the guards hear it once, not every frame - but they see every frame of
 * it (#3658). The dart blaster keeps its single shots.
 */
public class WaterGunStreamTests
{
    private const float Frame = 1f / 60f;

    [Test]
    public void Stream_DrainsItsUsePerSecond()
    {
        var tank = new WeaponAmmo(PlayerWaterGun.TankCharge, false);
        Assert.AreEqual(100, tank.Capacity);
        Assert.AreEqual("100", tank.Label);

        for (int i = 0; i < 60; i++)
        {
            tank.Drain(10f * Frame);
        }

        Assert.That(tank.Level, Is.EqualTo(90f).Within(1e-3f), "one second at 10/s");
        Assert.AreEqual("90", tank.Label);

        tank.Drain(10f * 0.25f);
        Assert.That(tank.Level, Is.EqualTo(87.5f).Within(1e-3f));
        Assert.AreEqual(88, tank.Count, "a whole number - the one started on still counts");
        Assert.AreEqual("88", tank.Label);
        Assert.IsFalse(tank.IsEmpty);
        Assert.IsFalse(tank.IsFull);
    }

    [Test]
    public void Stream_RunsDry_AfterTenSeconds()
    {
        var tank = new WeaponAmmo(PlayerWaterGun.TankCharge, false);
        float seconds = 0f;
        while (!tank.IsEmpty && seconds < 20f)
        {
            tank.Drain(10f * Frame);
            seconds += Frame;
        }

        Assert.That(seconds, Is.EqualTo(10f).Within(2f * Frame));
        Assert.AreEqual(0, tank.Count);
        Assert.AreEqual("0", tank.Label);
        Assert.AreEqual(0f, tank.Drain(1f), "nothing left to take");
        Assert.IsFalse(tank.TryUse());
    }

    [Test]
    public void Drain_TakesAtMostWhatIsLeft()
    {
        var tank = new WeaponAmmo(100, false);
        tank.Drain(99.5f);
        Assert.AreEqual(1, tank.Count);
        Assert.That(tank.Drain(3f), Is.EqualTo(0.5f).Within(1e-4f));
        Assert.IsTrue(tank.IsEmpty);
        Assert.AreEqual(0f, tank.Drain(-1f));
    }

    [Test]
    public void WaterCooler_FillsUpTo100()
    {
        var tank = new WeaponAmmo(PlayerWaterGun.TankCharge, false);
        Assert.IsFalse(tank.Refill(), "full already");

        tank.Drain(26.6f);
        Assert.AreEqual("74", tank.Label);
        Assert.IsTrue(tank.Refill());
        Assert.AreEqual(100f, tank.Level);
        Assert.AreEqual("100", tank.Label);
        Assert.IsTrue(tank.IsFull);

        while (!tank.IsEmpty)
        {
            tank.Drain(1.7f);
        }

        Assert.IsTrue(tank.Refill(), "from empty too");
        Assert.AreEqual(100, tank.Count);
    }

    [Test]
    public void Changed_OnlyWhenTheWholeNumberChanges()
    {
        var tank = new WeaponAmmo(100, false);
        int changes = 0;
        tank.Changed += _ => changes++;

        for (int i = 0; i < 100; i++)
        {
            tank.Drain(0.1f); // 10 in all
        }

        Assert.AreEqual(10, changes, "not on every frame of the stream");
        Assert.AreEqual(90, tank.Count);
    }

    [Test]
    public void VoterInTheStream_IsSquirtedOncePerStream_IsHeardOnce_AndSeenEveryFrame()
    {
        // What PlayerWaterGun.Fire does every frame a big voter is in the stream (#3658, #3678):
        // one squirt - its damage - per stream, heard once, seen every frame.
        var hits = new StreamHits();
        var voter = new object();
        const int maxHp = BonkRules.DefaultMaxHp;
        int taken = 0, squirts = 0, seen = 0, heard = 0, loud = 0;

        void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                bool first = hits.IsFirst(voter);
                HitReaction reaction = HitReaction.Ignored;
                if (first)
                {
                    squirts++;
                    taken += BonkRules.DefaultSplashDamage;
                    reaction = BonkRules.ForWeapon(
                        BonkRules.ReactionTo(VoterType.Normal, BonkRules.Taken(taken, maxHp), VoterState.Waiting, false), PlayerAttack.Water);
                }

                if (PlayerWeapons.Reports(true, false))
                {
                    seen++;
                    if (first)
                    {
                        heard++;
                        loud += PlayerWeapons.NoiseOf(reaction) >= GameNoise.Hit ? 1 : 0;
                    }
                }
            }
        }

        Frames(90);
        Assert.AreEqual(1, squirts, "one squirt on it, not one per frame");
        Assert.AreEqual(BonkRules.DefaultSplashDamage, taken, "one squirt's damage, however long it is held");
        Assert.AreEqual(90, seen, "a guard sees every frame of it");
        Assert.AreEqual(1, heard, "heard once");
        Assert.AreEqual(1, loud, "with the cry of the voter");

        // A new stream at the same voter: another squirt, it hurts again (#3678) - and is seen all the same.
        hits.Clear();
        Frames(90);
        Assert.AreEqual(2, squirts);
        Assert.AreEqual(2 * BonkRules.DefaultSplashDamage, taken);
        Assert.AreEqual(180, seen, "seen all the same (#3658)");
        Assert.AreEqual(2, heard, "heard once more, for the new stream");
        Assert.AreEqual(2, loud, "and as loud: wet already, it still takes the damage");
    }

    [Test]
    public void StreamHits_EveryVoterOncePerStream()
    {
        var hits = new StreamHits();
        object a = new(), b = new();

        Assert.IsTrue(hits.IsFirst(a));
        Assert.IsFalse(hits.IsFirst(a));
        Assert.IsTrue(hits.IsFirst(b));
        Assert.IsFalse(hits.IsFirst(null));
        Assert.AreEqual(2, hits.Count);

        hits.Clear();
        Assert.AreEqual(0, hits.Count);
        Assert.IsTrue(hits.IsFirst(a), "a new stream starts afresh");
    }

    [Test]
    public void WaterGun_Streams_DartBlaster_StillShootsSingleDarts()
    {
        var go = new GameObject("WaterGunStreamTests");
        try
        {
            var water = go.AddComponent<PlayerWaterGun>();
            var blaster = go.AddComponent<PlayerDartBlaster>();

            Assert.AreEqual(100, water.Capacity);
            Assert.AreEqual(10f, StreamPerSecond(water), "10/s - 10 s of stream per tank");
            Assert.AreEqual(water.UsePerSecond, StreamPerSecond(water));

            Assert.AreEqual(PlayerDartBlaster.MagazineDarts, blaster.Capacity);
            Assert.AreEqual(6, blaster.Capacity);
            Assert.AreEqual(0f, StreamPerSecond(blaster), "single shots, no stream");
            Assert.IsFalse(blaster.IsStreaming);
            Assert.IsFalse(blaster.StartStream(), "the blaster has no stream");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Magazine_KeepsItsShotsLabel()
    {
        var magazine = new WeaponAmmo(PlayerDartBlaster.MagazineDarts);
        Assert.AreEqual("6/6", magazine.Label);
        Assert.IsTrue(magazine.TryUse());
        Assert.AreEqual("5/6", magazine.Label);
        Assert.AreEqual(5f, magazine.Level);
    }

    private static float StreamPerSecond(PlayerGun gun)
    {
        PropertyInfo property = typeof(PlayerGun).GetProperty("StreamPerSecond", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(property, "PlayerGun.StreamPerSecond was renamed - update this test.");
        return (float)property.GetValue(gun);
    }
}
