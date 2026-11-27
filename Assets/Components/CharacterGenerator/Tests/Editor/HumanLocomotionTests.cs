using NUnit.Framework;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The speed rule of the walk animation (#3494): metres per second become leg lengths
    /// per second (so short and tall characters step the same), and above the fastest clip
    /// the animation plays faster instead of sliding.
    /// </summary>
    public class HumanLocomotionTests
    {
        [Test]
        public void NormalizedSpeed_IsInLegLengths()
        {
            Assert.AreEqual(2f, HumanLocomotion.NormalizedSpeed(1.2f, 0.6f), 1e-5f);
            Assert.AreEqual(0f, HumanLocomotion.NormalizedSpeed(1.2f, 0f), "no avatar scale yet");
        }

        [Test]
        public void ShorterLegs_NeedMoreSteps_ForTheSameSpeed()
        {
            Assert.Greater(HumanLocomotion.NormalizedSpeed(1.4f, 0.5f), HumanLocomotion.NormalizedSpeed(1.4f, 0.7f));
        }

        [Test]
        public void PlaybackSpeed_OnlyAboveTheFastestClip()
        {
            Assert.AreEqual(1f, HumanLocomotion.PlaybackSpeed(3f, 7.73f));
            Assert.AreEqual(2f, HumanLocomotion.PlaybackSpeed(15.46f, 7.73f), 1e-4f);
        }
    }
}
