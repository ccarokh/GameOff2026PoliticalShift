using NUnit.Framework;
using PoliticalShift.Voters;

/// <summary>
/// Voters need different times at the booth (#3511): most around the typical time, some
/// quick, few very slow - so the queue stands still for a while and the booths empty
/// irregularly, instead of every half second.
/// </summary>
public class VoteDurationTests
{
    const float Min = 6f, Typical = 12f, Max = 25f;
    const int Steps = 10000;

    [Test]
    public void StaysBetweenMinAndMax_AndRisesWithTheRoll()
    {
        Assert.AreEqual(Min, VoterRules.VoteDuration(0f, Min, Typical, Max), 1e-4f);
        Assert.AreEqual(Max, VoterRules.VoteDuration(1f, Min, Typical, Max), 1e-4f);
        float last = 0f;
        for (int i = 0; i <= Steps; i++)
        {
            float seconds = VoterRules.VoteDuration(i / (float)Steps, Min, Typical, Max);
            Assert.That(seconds, Is.InRange(Min, Max));
            Assert.GreaterOrEqual(seconds, last - 1e-4f);
            last = seconds;
        }
    }

    [Test]
    public void MostAreMedium_SomeQuick_FewVerySlow()
    {
        int quick = 0, medium = 0, slow = 0;
        float sum = 0f;
        for (int i = 0; i < Steps; i++)
        {
            // Evenly spread rolls stand for Random.value.
            float seconds = VoterRules.VoteDuration((i + 0.5f) / Steps, Min, Typical, Max);
            sum += seconds;
            if (seconds < 9f) quick++;
            else if (seconds <= 18f) medium++;
            else if (seconds > 20f) slow++;
        }

        Assert.Greater(medium, Steps / 2, "most need 9-18 s");
        Assert.That(quick, Is.InRange(Steps / 20, Steps / 5), "some are quick");
        Assert.That(slow, Is.InRange(Steps / 50, Steps / 6), "few are very slow");
        Assert.That(sum / Steps, Is.InRange(12f, 15f), "on average a bit above the typical time");
    }

    [Test]
    public void TheTypicalTimeIsTheMostCommon()
    {
        // Per second band: the band round the typical time is the fullest.
        var bands = new int[(int)Max + 1];
        for (int i = 0; i < Steps; i++)
            bands[(int)VoterRules.VoteDuration((i + 0.5f) / Steps, Min, Typical, Max)]++;
        int fullest = 0;
        for (int b = 1; b < bands.Length; b++)
            if (bands[b] > bands[fullest]) fullest = b;
        Assert.That(fullest, Is.InRange(11, 12));
    }

    [Test]
    public void OddSettings_StillGiveSensibleTimes()
    {
        Assert.AreEqual(8f, VoterRules.VoteDuration(0.7f, 8f, 3f, 8f), 1e-4f, "min = max");
        Assert.That(VoterRules.VoteDuration(0.3f, 25f, 12f, 6f), Is.InRange(6f, 25f), "min and max swapped");
        Assert.That(VoterRules.VoteDuration(0.5f, 6f, 40f, 25f), Is.InRange(6f, 25f), "typical outside the range");
        Assert.AreEqual(25f, VoterRules.VoteDuration(2f, 6f, 12f, 25f), 1e-4f, "roll above 1");
    }
}
