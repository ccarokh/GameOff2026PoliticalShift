using NUnit.Framework;
using PoliticalShift.Tools;

/**
 * Reloading the dart blaster's magazine (#3550): only with darts missing, it takes its
 * time, at the end the magazine is full; cancelled (put away) it stays as it was.
 */
public class WeaponReloadTests
{
    [Test]
    public void FullMagazine_DoesNotReload()
    {
        var ammo = new WeaponAmmo(6);
        var reload = new WeaponReload(1.6f);

        Assert.IsFalse(reload.TryStart(ammo));
        Assert.IsFalse(reload.IsRunning);
    }

    [Test]
    public void Reload_TakesItsTime_ThenTheMagazineIsFull()
    {
        var ammo = new WeaponAmmo(6);
        while (ammo.TryUse()) { }
        var reload = new WeaponReload(1.6f);

        Assert.IsTrue(reload.TryStart(ammo));
        Assert.IsFalse(reload.Tick(1f, ammo));
        Assert.AreEqual(0, ammo.Count, "still empty halfway");
        Assert.That(reload.Progress, Is.EqualTo(1f / 1.6f).Within(1e-4f));

        Assert.IsTrue(reload.Tick(0.7f, ammo));
        Assert.AreEqual(6, ammo.Count);
        Assert.IsFalse(reload.IsRunning);
        Assert.AreEqual(0f, reload.Progress);
    }

    [Test]
    public void PartlyEmpty_CanReloadToo()
    {
        var ammo = new WeaponAmmo(6);
        ammo.TryUse();
        var reload = new WeaponReload(1f);

        Assert.IsTrue(reload.TryStart(ammo));
        reload.Tick(1f, ammo);
        Assert.AreEqual(6, ammo.Count);
    }

    [Test]
    public void Running_DoesNotStartAgain()
    {
        var ammo = new WeaponAmmo(6);
        ammo.TryUse();
        var reload = new WeaponReload(1f);
        reload.TryStart(ammo);
        reload.Tick(0.6f, ammo);

        Assert.IsFalse(reload.TryStart(ammo));
        Assert.That(reload.Elapsed, Is.EqualTo(0.6f).Within(1e-4f), "the running one goes on");
    }

    [Test]
    public void Cancel_KeepsTheMagazineAsItWas()
    {
        var ammo = new WeaponAmmo(6);
        ammo.TryUse();
        ammo.TryUse();
        var reload = new WeaponReload(1f);
        reload.TryStart(ammo);
        reload.Tick(0.9f, ammo);

        reload.Cancel();
        Assert.IsFalse(reload.Tick(1f, ammo));
        Assert.AreEqual(4, ammo.Count);
    }

    [Test]
    public void Magazine_HoldsSixDarts()
    {
        Assert.AreEqual(6, PlayerDartBlaster.MagazineDarts);
    }
}
