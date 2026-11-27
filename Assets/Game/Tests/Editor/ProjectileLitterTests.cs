using NUnit.Framework;
using PoliticalShift.Tools;

/**
 * Darts lying around (#3550): at most the cap at once, a new one pushes out the oldest,
 * and each despawns once its lifetime is up.
 */
public class ProjectileLitterTests
{
    private sealed class Dart
    {
    }

    [Test]
    public void BelowTheCap_NothingIsPushedOut()
    {
        var litter = new ProjectileLitter<Dart>(3);

        Assert.IsEmpty(litter.Add(new Dart()));
        Assert.IsEmpty(litter.Add(new Dart()));
        Assert.IsEmpty(litter.Add(new Dart()));
        Assert.AreEqual(3, litter.Count);
    }

    [Test]
    public void BeyondTheCap_TheOldestGoes()
    {
        var litter = new ProjectileLitter<Dart>(2);
        var first = new Dart();
        var second = new Dart();
        litter.Add(first);
        litter.Add(second);

        var pushedOut = litter.Add(new Dart());

        Assert.AreEqual(1, pushedOut.Count);
        Assert.AreSame(first, pushedOut[0]);
        Assert.IsFalse(litter.Contains(first));
        Assert.IsTrue(litter.Contains(second));
        Assert.AreEqual(2, litter.Count);
    }

    [Test]
    public void LoweringTheCap_PushesOutOnTheNextAdd()
    {
        var litter = new ProjectileLitter<Dart>(5);
        for (int i = 0; i < 5; i++)
        {
            litter.Add(new Dart());
        }

        litter.Cap = 2;
        Assert.AreEqual(4, litter.Add(new Dart()).Count);
        Assert.AreEqual(2, litter.Count);
    }

    [Test]
    public void Despawned_IsForgotten_AndTheSameDartCountsOnce()
    {
        var litter = new ProjectileLitter<Dart>(3);
        var dart = new Dart();
        litter.Add(dart);
        litter.Add(dart);
        Assert.AreEqual(1, litter.Count);

        Assert.IsTrue(litter.Remove(dart));
        Assert.AreEqual(0, litter.Count);
    }

    [Test]
    public void Cap_AtLeastOne()
    {
        Assert.AreEqual(1, new ProjectileLitter<Dart>(0).Cap);
    }

    [Test]
    public void Despawn_OnceTheLifetimeIsUp()
    {
        Assert.IsFalse(ProjectileRules.IsDue(9.9f, 10f));
        Assert.IsTrue(ProjectileRules.IsDue(10f, 10f));
        Assert.IsTrue(ProjectileRules.IsDue(0.1f, 0f), "a lifetime of 0 still lets it live a moment");
        Assert.IsFalse(ProjectileRules.IsDue(0.05f, 0f));
    }

    [Test]
    public void Defaults_TenSecondsAndACap()
    {
        Assert.AreEqual(10f, FoamDart.DefaultLifetime);
        Assert.That(FoamDart.DefaultMaxLying, Is.GreaterThan(PlayerDartBlaster.MagazineDarts));
    }
}
