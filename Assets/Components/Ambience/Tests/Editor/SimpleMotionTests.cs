using Ambience;
using NUnit.Framework;

public class SimpleMotionTests
{
    [Test]
    public void SpinAngle_TurnsWithTimeAndWraps()
    {
        Assert.AreEqual(90f, SimpleMotion.SpinAngle(3f, 30f, 0f), 1e-3f);
        Assert.AreEqual(30f, SimpleMotion.SpinAngle(13f, 30f, 0f), 1e-3f);
    }

    [Test]
    public void SpinAngle_PhaseShiftsTheStart()
    {
        Assert.AreEqual(180f, SimpleMotion.SpinAngle(0f, 30f, 0.5f), 1e-3f);
    }

    [Test]
    public void Oscillate_ReachesTheAmplitudeAtAQuarterPeriod()
    {
        Assert.AreEqual(0f, SimpleMotion.Oscillate(0f, 10f, 2f, 0f), 1e-3f);
        Assert.AreEqual(10f, SimpleMotion.Oscillate(0.5f, 10f, 2f, 0f), 1e-3f);
        Assert.AreEqual(-10f, SimpleMotion.Oscillate(1.5f, 10f, 2f, 0f), 1e-3f);
    }

    [Test]
    public void Oscillate_WithoutPeriod_StandsStill()
    {
        Assert.AreEqual(0f, SimpleMotion.Oscillate(1f, 10f, 0f, 0f));
    }

    [Test]
    public void AmplitudeScale_DefaultsToTheFullSwing()
    {
        var go = new UnityEngine.GameObject("Swing");
        var motion = go.AddComponent<SimpleMotion>();
        Assert.AreEqual(1f, motion.AmplitudeScale, "as set up unless something lets it swing out (#3566)");
        Assert.AreEqual(SimpleMotion.Mode.Spin, motion.Motion);
        UnityEngine.Object.DestroyImmediate(go);
    }
}
