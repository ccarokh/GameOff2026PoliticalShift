using NUnit.Framework;
using Vitals;

/**
 * The hit point pool (#3484): starts full, takes damage, says how much is left and tells
 * once when it runs out. It knows nothing about voters, weapons or the game - everything
 * that decides what a hit MEANS reads Fraction and makes up its own mind.
 */
public class HealthTests
{
    [Test]
    public void APoolStartsFull()
    {
        var health = new Health(140);

        Assert.AreEqual(140, health.Max);
        Assert.AreEqual(140, health.Current);
        Assert.AreEqual(1f, health.Fraction, 0.0001f);
        Assert.IsFalse(health.IsEmpty);
    }

    [Test]
    public void DamageComesOff_AndTheFractionFollows()
    {
        var health = new Health(100);

        Assert.AreEqual(25, health.TakeDamage(25), "it reports what it took");
        Assert.AreEqual(75, health.Current);
        Assert.AreEqual(0.75f, health.Fraction, 0.0001f);
    }

    [Test]
    public void ThePoolNeverGoesBelowNothing()
    {
        var health = new Health(60);

        Assert.AreEqual(60, health.TakeDamage(500), "only what was left could be taken");
        Assert.AreEqual(0, health.Current);
        Assert.AreEqual(0f, health.Fraction, 0.0001f);
        Assert.IsTrue(health.IsEmpty);

        Assert.AreEqual(0, health.TakeDamage(25), "hitting something empty costs nothing");
    }

    [Test]
    public void NegativeDamage_HealsNobody()
    {
        var health = new Health(100);
        health.TakeDamage(40);

        Assert.AreEqual(0, health.TakeDamage(-30));
        Assert.AreEqual(60, health.Current);
    }

    [Test]
    public void EmptiedIsRaisedOnce()
    {
        var health = new Health(50);
        int damaged = 0;
        int emptied = 0;
        health.Damaged += amount => damaged += amount;
        health.Emptied += () => emptied++;

        health.TakeDamage(20);
        Assert.AreEqual(0, emptied, "still standing");

        health.TakeDamage(40);
        Assert.AreEqual(1, emptied);
        Assert.AreEqual(50, damaged, "the event reports what was taken, not what was asked for");

        health.TakeDamage(10);
        Assert.AreEqual(1, emptied, "it only runs out once");
    }

    [Test]
    public void ResetFillsItUp_AndCanChangeTheMaximum()
    {
        var health = new Health(80);
        health.TakeDamage(80);

        health.Reset();
        Assert.AreEqual(80, health.Current);

        health.Reset(120);
        Assert.AreEqual(120, health.Max);
        Assert.AreEqual(120, health.Current);

        health.Reset(0);
        Assert.AreEqual(120, health.Max, "0 keeps the maximum it had");
    }

    [Test]
    public void APoolIsNeverSmallerThanOne()
    {
        var health = new Health(0);

        Assert.AreEqual(1, health.Max, "a pool of nothing would divide by zero");
        Assert.AreEqual(1f, health.Fraction, 0.0001f);
    }
}
