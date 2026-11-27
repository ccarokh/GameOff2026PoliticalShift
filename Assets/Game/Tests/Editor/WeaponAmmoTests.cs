using NUnit.Framework;
using PoliticalShift.Tools;

/**
 * The ammo of a weapon (#3548): the water pistol's tank, later the dart blaster's
 * magazine. Starts full, a shot takes one, empty takes nothing, a refill fills up.
 */
public class WeaponAmmoTests
{
    [Test]
    public void StartsFull()
    {
        var ammo = new WeaponAmmo(8);

        Assert.AreEqual(8, ammo.Count);
        Assert.IsTrue(ammo.IsFull);
        Assert.IsFalse(ammo.IsEmpty);
        Assert.AreEqual("8/8", ammo.Label);
    }

    [Test]
    public void EveryShotTakesOne_UntilEmpty()
    {
        var ammo = new WeaponAmmo(8);
        for (int i = 0; i < 8; i++)
        {
            Assert.IsTrue(ammo.TryUse(), $"shot {i + 1}");
        }

        Assert.IsTrue(ammo.IsEmpty);
        Assert.IsFalse(ammo.TryUse());
        Assert.AreEqual(0, ammo.Count);
        Assert.AreEqual("0/8", ammo.Label);
    }

    [Test]
    public void Refill_FillsUp_AndSaysWhenItWasFull()
    {
        var ammo = new WeaponAmmo(8);
        Assert.IsFalse(ammo.Refill(), "full already");

        ammo.TryUse();
        ammo.TryUse();
        Assert.IsTrue(ammo.Refill());
        Assert.AreEqual(8, ammo.Count);
    }

    [Test]
    public void Changed_OnlyOnRealChanges()
    {
        var ammo = new WeaponAmmo(2);
        int changes = 0;
        ammo.Changed += _ => changes++;

        ammo.Refill();
        ammo.TryUse();
        ammo.TryUse();
        ammo.TryUse();
        ammo.Refill();

        Assert.AreEqual(3, changes);
    }

    [Test]
    public void Capacity_AtLeastOne()
    {
        Assert.AreEqual(1, new WeaponAmmo(0).Capacity);
        Assert.AreEqual(1, new WeaponAmmo(-3).Capacity);
    }
}
