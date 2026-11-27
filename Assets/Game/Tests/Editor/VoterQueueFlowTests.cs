using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * The queue in the corridor is used (#3507): full at the opening, the front goes to a
 * booth every 1-3 seconds until only the kept-free booths are left, then only when a
 * booth is left; new voters keep the queue full and always join at the back.
 */
public class VoterQueueFlowTests
{
    private static readonly Vector2 BoothInterval = new(1f, 3f);

    [TestCase(5, 5)]
    [TestCase(0, 0)]
    [TestCase(-2, 0)]
    public void AtTheOpening_TheQueueIsFull(int places, int expected)
    {
        Assert.AreEqual(expected, VoterRules.OpeningQueueCount(places));
    }

    [TestCase(0f, 1f)]
    [TestCase(0.5f, 2f)]
    [TestCase(0.999f, 2.998f)]
    public void BoothDelay_IsBetweenOneAndThreeSeconds(float roll, float expected)
    {
        Assert.AreEqual(expected, VoterRules.NextBoothDelay(BoothInterval, roll), 0.001f);
    }

    [Test]
    public void BoothDelay_AnyOrder_NeverNegative()
    {
        Assert.AreEqual(2f, VoterRules.NextBoothDelay(new Vector2(3f, 1f), 0.5f), 0.001f);
        Assert.AreEqual(0f, VoterRules.NextBoothDelay(new Vector2(-4f, -1f), 0.7f));
    }

    [TestCase(10, true)]
    [TestCase(3, true)]
    [TestCase(2, false)]
    [TestCase(1, false)]
    public void TwoBoothsStayFree(int freeBooths, bool goes)
    {
        Assert.AreEqual(goes, VoterRules.ShouldSendToBooth(true, true, freeBooths, 2));
    }

    [Test]
    public void NotBeforeItsTime_NotWhileTheFrontIsAway()
    {
        Assert.IsFalse(VoterRules.ShouldSendToBooth(false, true, 10, 2), "the 1-3 s are not over yet");
        Assert.IsFalse(VoterRules.ShouldSendToBooth(true, false, 10, 2), "the front voter is fighting or shoved away");
    }

    [Test]
    public void NewVoters_KeepTheQueueFull_AndNobodyOvertakes()
    {
        Assert.IsTrue(VoterRules.ShouldSpawn(true, false, false), "a free place: somebody new comes");
        Assert.IsFalse(VoterRules.ShouldSpawn(true, false, true), "full: nobody");
        Assert.IsFalse(VoterRules.ShouldSpawn(true, true, false), "somebody waits outside: they come first");
        Assert.IsFalse(VoterRules.ShouldSpawn(false, false, false), "closed: nobody");
    }

    /// <summary>
    /// The start of a day with the rules as VoterSpawner uses them: 10 booths, 2 kept free,
    /// a voting time longer than the test, the front always waiting.
    /// </summary>
    [Test]
    public void DayStart_OneEveryOneToThreeSeconds_UntilTwoAreLeft_ThenOnlyWhenOneIsLeft()
    {
        const int booths = 10;
        const float step = 0.05f;
        var random = new System.Random(3507);
        int taken = 0;
        float delay = VoterRules.NextBoothDelay(BoothInterval, (float)random.NextDouble());
        var sent = new List<float>();

        for (float t = 0f; t < 60f; t += step)
        {
            // At 40 s one voter leaves a booth.
            if (Mathf.Abs(t - 40f) < step / 2f)
            {
                taken--;
            }

            delay -= step;
            if (VoterRules.ShouldSendToBooth(delay <= 0f, true, booths - taken, VoterRules.DefaultKeepFreeBooths))
            {
                taken++;
                sent.Add(t);
                delay = VoterRules.NextBoothDelay(BoothInterval, (float)random.NextDouble());
            }
        }

        Assert.AreEqual(9, sent.Count, "8 at the start, one more after a booth was left");
        for (int i = 1; i < 8; i++)
        {
            float gap = sent[i] - sent[i - 1];
            Assert.That(gap, Is.InRange(1f - step, 3f + step), $"gap {i}");
        }

        Assert.Less(sent[7], 40f, "the eight come before anybody leaves");
        Assert.AreEqual(40f, sent[8], step * 1.5f, "the next one goes right when a booth is left");
    }
}
