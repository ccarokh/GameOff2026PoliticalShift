using NUnit.Framework;
using PoliticalShift.Characters;

/// <summary>#3563: an update every n-th frame, spread over the frames, without losing time.</summary>
public class FrameStrideTests
{
    [Test]
    public void ByDefault_EveryFrame_WithItsOwnTime()
    {
        var stride = new FrameStride();
        for (int frame = 0; frame < 5; frame++)
        {
            Assert.IsTrue(stride.Due(frame, 0.02f, out float deltaTime));
            Assert.AreEqual(0.02f, deltaTime, 1e-6f);
        }
    }

    [Test]
    public void EveryFourth_OnceInFourFrames_WithTheTimeOfAllFour()
    {
        var stride = new FrameStride(7) { Every = 4 };
        int due = 0;
        float total = 0f;
        for (int frame = 100; frame < 140; frame++)
        {
            if (stride.Due(frame, 0.01f, out float deltaTime))
            {
                if (due > 0)
                {
                    Assert.AreEqual(0.04f, deltaTime, 1e-5f, "the time of the three skipped frames and its own");
                }

                due++;
                total += deltaTime;
            }
            else
            {
                Assert.AreEqual(0f, deltaTime);
            }
        }

        Assert.AreEqual(10, due);
        Assert.AreEqual(0.4f, total, 0.031f, "no time lost but the frames after the last turn");
    }

    [Test]
    public void Phases_SpreadTheTurns()
    {
        var turns = new int[4];
        for (int phase = 0; phase < 4; phase++)
        {
            var stride = new FrameStride(phase) { Every = 4 };
            for (int frame = 0; frame < 4; frame++)
            {
                if (stride.Due(frame, 0.01f, out _))
                {
                    turns[frame]++;
                }
            }
        }

        Assert.AreEqual(new[] { 1, 1, 1, 1 }, turns, "four characters, four different frames");
    }

    [Test]
    public void LessThanOne_IsEveryFrame()
    {
        var stride = new FrameStride(3) { Every = 0 };
        Assert.AreEqual(1, stride.Every);
        Assert.IsTrue(stride.Due(1, 0.01f, out _));
        Assert.IsTrue(stride.Due(2, 0.01f, out _));
    }
}
