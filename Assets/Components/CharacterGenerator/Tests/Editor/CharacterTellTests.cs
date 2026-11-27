using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// What the tell of an automated figure looks like (#3580, TellRules and the glance of
    /// HumanEmote): red "!" for the player's own people, yellow "?" for the opponent's, the
    /// wandering eyes of somebody afraid of being caught, and never two signs on one bone.
    /// </summary>
    public class CharacterTellTests
    {
        [Test]
        public void OwnPeople_CarryTheRedExclamation()
        {
            FaceEffects effects = TellRules.EffectsFor(TellSign.Alert, false);
            Assert.AreEqual(FaceEffects.Exclaim, effects & FaceEffects.Exclaim, "the red ! is the sign of the player's own people");
            Assert.AreEqual(FaceEffects.None, effects & FaceEffects.Question, "never both signs");
        }

        [Test]
        public void OpponentsPeople_CarryTheYellowQuestion()
        {
            FaceEffects effects = TellRules.EffectsFor(TellSign.Doubt, false);
            Assert.AreEqual(FaceEffects.Question, effects & FaceEffects.Question);
            Assert.AreEqual(FaceEffects.None, effects & FaceEffects.Exclaim);
        }

        [Test]
        public void Faking_WandersWithTheEyesAndSweats()
        {
            FaceEffects effects = TellRules.EffectsFor(TellSign.None, true);
            Assert.AreEqual(FaceEffects.ShiftyEyes, effects & FaceEffects.ShiftyEyes, "the eyes go from side to side");
            Assert.AreEqual(FaceEffects.Sweat, effects & FaceEffects.Sweat);
        }

        [Test]
        public void NothingToShow_IsAPlainFace()
        {
            Assert.AreEqual(FaceEffects.None, TellRules.EffectsFor(TellSign.None, false));
        }

        [Test]
        public void SignAndNerves_RunTogether()
        {
            // The whole point of the two being separate: a bought poll worker about to be
            // checked is both faking and worth warning, and has to show both at once.
            FaceEffects effects = TellRules.EffectsFor(TellSign.Alert, true);
            Assert.AreEqual(FaceEffects.Exclaim, effects & FaceEffects.Exclaim);
            Assert.AreEqual(FaceEffects.ShiftyEyes, effects & FaceEffects.ShiftyEyes);
        }

        [Test]
        public void TheSign_NeverBringsTheThinkingDots()
        {
            // The "..." hangs on the same Symbol bone as the "!" and the "?" (FaceRig): two of
            // them would sit in one spot.
            foreach (TellSign sign in new[] { TellSign.Alert, TellSign.Doubt })
            {
                Assert.AreEqual(FaceEffects.None, TellRules.EffectsFor(sign, true) & FaceEffects.Dots, sign.ToString());
            }
        }

        [Test]
        public void TheSignColours_AreRedAndYellow()
        {
            Color.RGBToHSV(TellRules.ColorOf(TellSign.Alert), out float alertHue, out float alertSat, out _);
            Color.RGBToHSV(TellRules.ColorOf(TellSign.Doubt), out float doubtHue, out float doubtSat, out _);
            Assert.AreEqual(0f, alertHue, 0.02f, "the ! is red, like FaceRig draws it");
            Assert.AreEqual(0.14f, doubtHue, 0.02f, "the ? is yellow, like FaceRig draws it");
            Assert.Greater(alertSat, 0.5f, "a washed-out sign is no sign");
            Assert.Greater(doubtSat, 0.5f);
        }

        [Test]
        public void Glancing_LooksToBothSidesAndComesBack()
        {
            // Over a few seconds it has to reach both sides, or it is a figure staring past the
            // player instead of checking who is watching.
            //
            // Measured over SEVERAL swings on purpose: the slow drift rides on top of the main
            // swing, so a single swing leans to one side (it reaches +32 one way but only -20
            // the other) and only a few of them together use the whole range. That lean is the
            // point - it is what keeps a row of figures from glancing in step.
            float period = 1f / HumanEmote.GlanceHertz;
            float left = float.MinValue;
            float right = float.MaxValue;
            for (int i = 0; i <= 1000; i++)
            {
                float yaw = HumanEmote.GlanceYaw(i / 1000f * period * 5f);
                left = Mathf.Max(left, yaw);
                right = Mathf.Min(right, yaw);
            }

            Assert.Greater(left, HumanEmote.GlanceHalfAngle * 0.8f, "it turns far enough to one side to be seen");
            Assert.Less(right, -HumanEmote.GlanceHalfAngle * 0.8f, "and to the other");
            Assert.Less(Mathf.Abs(HumanEmote.GlanceYaw(0f)), 1f, "it starts looking straight ahead");
        }

        [Test]
        public void Glancing_IsNotAMetronome()
        {
            // Two sines of different speed, so a row of figures glancing side by side never
            // moves in step: one period apart the angle must not be the same again.
            float period = 1f / HumanEmote.GlanceHertz;
            float first = HumanEmote.GlanceYaw(period * 0.25f);
            float second = HumanEmote.GlanceYaw(period * 1.25f);
            Assert.Greater(Mathf.Abs(first - second), 0.5f, "a plain sine would repeat here to the degree");
        }

        [Test]
        public void TheGlance_IsTheOnlyMotionThatTurnsTheHead()
        {
            // It is why BodyPose has a yaw at all (#3580). If another motion starts using it,
            // this test is the place to say so on purpose: shaking the water off twists the
            // shoulders (#3609).
            foreach (BodyMotion motion in (BodyMotion[])System.Enum.GetValues(typeof(BodyMotion)))
            {
                HumanEmote.BodyPose pose = HumanEmote.BodyFor(motion, 0.31f);
                bool turns = Mathf.Abs(pose.HeadYaw) > 0.001f || Mathf.Abs(pose.SpineYaw) > 0.001f;
                Assert.AreEqual(motion == BodyMotion.Glance || motion == BodyMotion.ShakeOff, turns, motion.ToString());
            }
        }

        [Test]
        public void TheGlance_TurnsTheShouldersALittleLate()
        {
            HumanEmote.BodyPose pose = HumanEmote.BodyFor(BodyMotion.Glance, 0.31f);
            Assert.Greater(Mathf.Abs(pose.HeadYaw), Mathf.Abs(pose.SpineYaw), "the head leads, the shoulders follow");
            Assert.LessOrEqual(Mathf.Abs(pose.SpineYaw), HumanEmote.GlanceShoulders + 0.001f);
            Assert.IsFalse(pose.IsEmpty, "a glance is a pose, so it has to survive the IsEmpty check");
        }

        [Test]
        public void Breathing_StaysOutOfTheWay()
        {
            Assert.IsTrue(HumanEmote.BodyFor(BodyMotion.Breathe, 1f).IsEmpty, "breathing leaves the body to the animation");
        }
    }
}
