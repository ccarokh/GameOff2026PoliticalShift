using System.Collections.Generic;
using Hud;
using NUnit.Framework;

public class HudModeInputTests
{
    [Test]
    public void ShortPress_SwitchesForGood()
    {
        var mode = new HudModeInput(0.3f);

        mode.Press(0f);
        mode.Release(0.1f);
        Assert.IsTrue(mode.Expanded);

        mode.Press(1f);
        mode.Release(1.1f);
        Assert.IsFalse(mode.Expanded);
    }

    [Test]
    public void Holding_ShowsTheOtherMode_OnlyWhileHeld()
    {
        var mode = new HudModeInput(0.3f);

        mode.Press(0f);
        mode.Update(0.2f);
        Assert.IsFalse(mode.Expanded, "not held long enough yet");

        mode.Update(0.31f);
        Assert.IsTrue(mode.Holding);
        Assert.IsTrue(mode.Expanded);

        mode.Release(2f);
        Assert.IsFalse(mode.Expanded);
        Assert.IsFalse(mode.BaseExpanded);
    }

    [Test]
    public void Holding_FromExpanded_ShowsMinimal()
    {
        var mode = new HudModeInput(0.3f);
        mode.Press(0f);
        mode.Release(0.1f);

        mode.Press(1f);
        mode.Update(1.5f);
        Assert.IsFalse(mode.Expanded);

        mode.Release(2f);
        Assert.IsTrue(mode.Expanded);
    }

    [Test]
    public void LongPress_WithoutUpdate_StillCountsAsHold()
    {
        var mode = new HudModeInput(0.3f);

        mode.Press(0f);
        mode.Release(1f);

        Assert.IsFalse(mode.Expanded);
    }

    [Test]
    public void Cancel_EndsAHold_AndKeepsTheBaseMode()
    {
        var mode = new HudModeInput(0.3f);
        mode.Press(0f);
        mode.Update(0.5f);

        mode.Cancel();

        Assert.IsFalse(mode.Holding);
        Assert.IsFalse(mode.Expanded);
        Assert.IsFalse(mode.IsPressed);
    }

    [Test]
    public void ExpandedChanged_ComesOncePerChange()
    {
        var mode = new HudModeInput(0.3f);
        var changes = new List<bool>();
        mode.ExpandedChanged += changes.Add;

        mode.Press(0f);
        mode.Update(0.5f);
        mode.Update(0.6f);
        mode.Release(1f);

        CollectionAssert.AreEqual(new[] { true, false }, changes);
    }
}

public class CountingBalanceTests
{
    private static CountingBalance Make()
    {
        var balance = new CountingBalance { HoldBefore = 1f, CountDuration = 2f, HoldAfter = 1f };
        balance.SetImmediate(10);
        return balance;
    }

    [Test]
    public void Income_StandsFirst_ThenCountsDown_WhileTheBalanceCountsUp()
    {
        CountingBalance balance = Make();
        balance.Add(12);

        balance.Tick(0.5f);
        Assert.AreEqual(CountingBalance.Phase.Hold, balance.CurrentPhase);
        Assert.AreEqual(10, balance.ShownRounded);
        Assert.AreEqual(12, balance.DeltaShown);
        Assert.IsTrue(balance.DeltaVisible);

        balance.Tick(1.5f); // 1 s into counting = halfway
        Assert.AreEqual(CountingBalance.Phase.Count, balance.CurrentPhase);
        Assert.AreEqual(16, balance.ShownRounded);
        Assert.AreEqual(6, balance.DeltaShown);

        balance.Tick(1f);
        Assert.AreEqual(22, balance.ShownRounded);
        Assert.AreEqual(0, balance.DeltaShown);
        Assert.IsFalse(balance.DeltaVisible, "green is gone once counted");
    }

    [Test]
    public void Expense_CountsUp_WhileTheBalanceCountsDown_ThenStays()
    {
        CountingBalance balance = Make();
        balance.Add(-20);

        balance.Tick(0.01f);
        Assert.AreEqual(CountingBalance.Phase.Count, balance.CurrentPhase, "no hold before an expense");

        balance.Tick(0.99f);
        Assert.AreEqual(0, balance.ShownRounded);
        Assert.AreEqual(10, balance.DeltaShown);

        balance.Tick(1f);
        Assert.AreEqual(-10, balance.ShownRounded);
        Assert.AreEqual(20, balance.DeltaShown);
        Assert.AreEqual(CountingBalance.Phase.After, balance.CurrentPhase);
        Assert.IsTrue(balance.DeltaVisible, "red stays after counting");

        balance.Tick(1.1f);
        Assert.AreEqual(CountingBalance.Phase.Idle, balance.CurrentPhase);
        Assert.IsFalse(balance.DeltaVisible);
    }

    [Test]
    public void Changes_PlayOneAfterTheOther()
    {
        CountingBalance balance = Make();
        int shown = 0;
        balance.ChangeShown += () => shown++;
        balance.Add(5);
        balance.Add(-3);

        for (int i = 0; i < 200; i++)
        {
            balance.Tick(0.05f);
        }

        Assert.AreEqual(2, shown);
        Assert.AreEqual(12, balance.ShownRounded);
        Assert.IsFalse(balance.IsBusy);
    }

    [Test]
    public void Zero_IsIgnored()
    {
        CountingBalance balance = Make();
        balance.Add(0);

        Assert.IsFalse(balance.IsBusy);
    }
}

public class MessageQueueTests
{
    [Test]
    public void Messages_ShowOneAfterTheOther_ForTheirDuration()
    {
        var queue = new MessageQueue<string> { Duration = 2f };
        queue.Enqueue("a");
        queue.Enqueue("b");

        queue.Tick(0.1f);
        Assert.AreEqual("a", queue.Current);

        queue.Tick(2f);
        Assert.AreEqual("b", queue.Current);

        queue.Tick(2f);
        Assert.IsFalse(queue.HasCurrent);
    }

    [Test]
    public void Urgent_GoesFirst_ButDoesNotCutOffTheCurrentOne()
    {
        var queue = new MessageQueue<string> { Duration = 2f };
        queue.Enqueue("a");
        queue.Enqueue("b");
        queue.Tick(0.1f);

        queue.Enqueue("urgent", true);
        Assert.AreEqual("a", queue.Current);

        queue.Tick(2f);
        Assert.AreEqual("urgent", queue.Current);
    }

    [Test]
    public void Version_ChangesWithEveryMessage_EvenBackToBack()
    {
        var queue = new MessageQueue<string> { Duration = 1f };
        queue.Enqueue("a");
        queue.Enqueue("b");
        queue.Tick(0.1f);
        int first = queue.Version;

        queue.Tick(1f);

        Assert.AreNotEqual(first, queue.Version);
        Assert.AreEqual("b", queue.Current);
    }
}
