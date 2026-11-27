using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.GuardRoom;

/**
 * The easter egg phone in the guard room (#3498): rings after a random pause, only
 * then it can be picked up, once per call, quiet in the pause and after the day.
 */
public class DeskPhoneStateTests
{
    /// <summary>A phone whose random numbers come from <paramref name="rolls"/> (repeating the last).</summary>
    private static DeskPhoneState Phone(params float[] rolls)
    {
        var queue = new Queue<float>(rolls.Length > 0 ? rolls : new[] { 0f });
        float last = 0f;
        return new DeskPhoneState(8f, 60f, 180f, () =>
        {
            if (queue.Count > 0)
            {
                last = queue.Dequeue();
            }

            return last;
        });
    }

    [Test]
    public void StartsQuiet_RingsAfterThePause()
    {
        DeskPhoneState phone = Phone(0.5f); // pause 120 s
        int rings = 0;
        phone.StartedRinging += () => rings++;

        Assert.AreEqual(DeskPhonePhase.Waiting, phone.Phase);
        Assert.AreEqual(120f, phone.WaitLeft, 1e-4f);

        phone.Tick(119.9f, false);
        Assert.AreEqual(DeskPhonePhase.Waiting, phone.Phase);
        Assert.IsFalse(phone.CanPickUp, "not while quiet");

        phone.Tick(0.2f, false);
        Assert.AreEqual(DeskPhonePhase.Ringing, phone.Phase);
        Assert.IsTrue(phone.CanPickUp);
        Assert.AreEqual(1, rings);
    }

    [TestCase(0f, 60f)]
    [TestCase(1f, 180f)]
    [TestCase(0.25f, 90f)]
    public void ThePause_IsBetween60And180Seconds(float roll, float expected)
    {
        Assert.AreEqual(expected, Phone().PauseFor(roll), 1e-4f);
    }

    [Test]
    public void NotPickedUp_StopsAfterEightSeconds_AndWaitsAgain()
    {
        DeskPhoneState phone = Phone(0f, 1f); // first pause 60 s, the next 180 s
        bool stopped = false;
        phone.StoppedRinging += () => stopped = true;
        phone.Tick(60f, false);

        phone.Tick(7.9f, false);
        Assert.IsTrue(phone.CanPickUp, "still ringing");

        phone.Tick(0.2f, false);
        Assert.IsTrue(stopped);
        Assert.AreEqual(DeskPhonePhase.Waiting, phone.Phase);
        Assert.AreEqual(180f, phone.WaitLeft, 1e-4f, "a new random pause");
        Assert.AreEqual(-1, phone.PickUp(7), "missed");
    }

    [Test]
    public void PickedUp_Talks_OnlyOncePerCall()
    {
        DeskPhoneState phone = Phone(0f);
        phone.Tick(60f, false);

        int call = phone.PickUp(7);
        Assert.GreaterOrEqual(call, 0);
        Assert.Less(call, 7);
        Assert.AreEqual(DeskPhonePhase.Talking, phone.Phase);

        Assert.AreEqual(-1, phone.PickUp(7), "once per call");
        Assert.IsFalse(phone.CanPickUp);

        phone.Tick(100f, false);
        Assert.AreEqual(DeskPhonePhase.Talking, phone.Phase, "talking does not run out by time");
    }

    [Test]
    public void CallFinished_WaitsForTheNextCall()
    {
        DeskPhoneState phone = Phone(0f);
        phone.Tick(60f, false);
        phone.PickUp(7);

        phone.CallFinished();

        Assert.AreEqual(DeskPhonePhase.Waiting, phone.Phase);
        Assert.AreEqual(60f, phone.WaitLeft, 1e-4f);
    }

    [Test]
    public void Quiet_NoTimePasses()
    {
        DeskPhoneState phone = Phone(0f);
        phone.Tick(59f, false);
        phone.Tick(500f, true);

        Assert.AreEqual(DeskPhonePhase.Waiting, phone.Phase);
        Assert.AreEqual(1f, phone.WaitLeft, 1e-4f);
    }

    [Test]
    public void Quiet_StopsARingingPhone()
    {
        DeskPhoneState phone = Phone(0f);
        bool stopped = false;
        phone.StoppedRinging += () => stopped = true;
        phone.Tick(60f, false);

        phone.Tick(0.1f, true);

        Assert.IsTrue(stopped);
        Assert.IsFalse(phone.CanPickUp);
    }

    [Test]
    public void PickCall_NeverTheSameTwiceInARow()
    {
        for (int last = 0; last < 7; last++)
        {
            for (float roll = 0f; roll < 1f; roll += 0.01f)
            {
                int call = DeskPhoneState.PickCall(roll, 7, last);
                Assert.AreNotEqual(last, call);
                Assert.That(call, Is.InRange(0, 6));
            }
        }
    }

    [Test]
    public void PickCall_ReachesEveryLine()
    {
        var seen = new HashSet<int>();
        for (float roll = 0f; roll < 1f; roll += 0.01f)
        {
            seen.Add(DeskPhoneState.PickCall(roll, 7, -1));
        }

        Assert.AreEqual(7, seen.Count);
    }

    [Test]
    public void PickCall_EdgeCases()
    {
        Assert.AreEqual(-1, DeskPhoneState.PickCall(0.5f, 0, -1), "no lines");
        Assert.AreEqual(0, DeskPhoneState.PickCall(0.5f, 1, 0), "only one: it may repeat");
        Assert.AreEqual(1, DeskPhoneState.PickCall(0.99f, 2, 0));
    }

    [Test]
    public void RingNow_RingsRightAway()
    {
        DeskPhoneState phone = Phone(1f);
        phone.RingNow();

        Assert.IsTrue(phone.CanPickUp);
    }

    [Test]
    public void FillIn_PutsTheCandidatesIn()
    {
        Assert.AreEqual("The Don calls Tired Joey", DeskPhone.FillIn("{red} calls {blue}", "The Don", "Tired Joey"));
        Assert.AreEqual("no names", DeskPhone.FillIn("no names", "A", "B"));
        Assert.AreEqual(string.Empty, DeskPhone.FillIn(null, "A", "B"));
    }
}
