using Hud;
using NUnit.Framework;

/**
 * Closing an explanation card on purpose (HoldToConfirm): a second of holding the left mouse
 * button or one press of Space - never a plain click.
 */
public class HoldToConfirmTests
{
    private static bool HoldFor(HoldToConfirm hold, float seconds, float step = 0.05f)
    {
        bool confirmed = hold.Tick(true, true, false, step);
        for (float t = step; t < seconds - 1e-4f && !confirmed; t += step)
        {
            confirmed = hold.Tick(false, true, false, step);
        }

        return confirmed;
    }

    [Test]
    public void Click_DoesNotClose()
    {
        var hold = new HoldToConfirm(1f);

        Assert.IsFalse(hold.Tick(true, true, false, 0.05f));
        Assert.IsFalse(hold.Tick(false, false, false, 0.05f));
        Assert.Less(hold.Progress, 0.1f);
    }

    [Test]
    public void HoldingASecond_Closes()
    {
        var hold = new HoldToConfirm(1f);

        Assert.IsFalse(HoldFor(hold, 0.9f), "not quite a second yet");
        Assert.IsTrue(hold.Tick(false, true, false, 0.15f));
        Assert.AreEqual(1f, hold.Progress);
    }

    [Test]
    public void LettingGoEarly_RunsBack()
    {
        var hold = new HoldToConfirm(1f);
        HoldFor(hold, 0.5f);
        float held = hold.Progress;

        hold.Tick(false, false, false, 0.1f);

        Assert.Less(hold.Progress, held);
        Assert.IsFalse(HoldFor(hold, 0.8f), "a new hold starts from (almost) nothing");
    }

    [Test]
    public void ButtonHeldFromBefore_DoesNotCount()
    {
        // The button was already down when the card opened: no press this time, no progress.
        var hold = new HoldToConfirm(1f);
        for (int i = 0; i < 40; i++)
        {
            Assert.IsFalse(hold.Tick(false, true, false, 0.05f));
        }

        Assert.AreEqual(0f, hold.Progress);
    }

    [Test]
    public void Space_ClosesAtOnce()
    {
        var hold = new HoldToConfirm(1f);

        Assert.IsTrue(hold.Tick(false, false, true, 0.01f));
    }
}
