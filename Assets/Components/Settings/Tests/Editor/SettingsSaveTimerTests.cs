using NUnit.Framework;
using Settings;

/**
 * Saving the volumes without quitting the app (#3500): a moment after the last change
 * of a slider, not with every step of the drag.
 */
public class SettingsSaveTimerTests
{
    [Test]
    public void NothingChanged_NothingToSave()
    {
        var timer = new SettingsSaveTimer(1f);

        Assert.IsFalse(timer.IsPending);
        Assert.IsFalse(timer.IsDue(100f));
    }

    [Test]
    public void SavedOneSecondAfterTheChange()
    {
        var timer = new SettingsSaveTimer(1f);
        timer.Changed(10f);

        Assert.IsFalse(timer.IsDue(10.9f));
        Assert.IsTrue(timer.IsDue(11f));
    }

    [Test]
    public void Dragging_PushesTheSaveBack()
    {
        var timer = new SettingsSaveTimer(1f);

        // A slider dragged for two seconds sends a value every frame.
        for (float t = 0f; t <= 2f; t += 0.02f)
        {
            timer.Changed(t);
            Assert.IsFalse(timer.IsDue(t), "not while dragging");
        }

        Assert.IsTrue(timer.IsDue(3.1f), "once, after the slider was let go");
    }

    [Test]
    public void AfterSaving_NothingPending()
    {
        var timer = new SettingsSaveTimer(1f);
        timer.Changed(0f);
        timer.Saved();

        Assert.IsFalse(timer.IsPending);
        Assert.IsFalse(timer.IsDue(5f));
    }

    [Test]
    public void NegativeDelay_SavesRightAway()
    {
        var timer = new SettingsSaveTimer(-3f);
        timer.Changed(2f);

        Assert.AreEqual(0f, timer.Delay);
        Assert.IsTrue(timer.IsDue(2f));
    }
}
