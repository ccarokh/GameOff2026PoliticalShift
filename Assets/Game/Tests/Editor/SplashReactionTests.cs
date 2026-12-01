using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/**
 * How a squirted voter shows it (#3609): it jolts back a step with its arms up in front of its
 * face, wide-eyed and with its mouth open, shouts and shakes the water off - body and hands -
 * indignant, then carries on annoyed. Already wet, it only flinches again, at most once per
 * cooldown - the stream runs for as long as the button is held. What the water does to the
 * voter is damage on the scale of every weapon since #3678 (VoterDamageTests).
 */
public class SplashReactionTests
{
    [TestCase(0f, SplashPhase.Flinch)]
    [TestCase(0.79f, SplashPhase.Flinch)]
    [TestCase(0.8f, SplashPhase.ShakeOff)]
    [TestCase(1.54f, SplashPhase.ShakeOff)]
    [TestCase(1.55f, SplashPhase.None)]
    [TestCase(-0.1f, SplashPhase.None)]
    public void TheFirstTime_FlinchThenShakeOffThenOver(float since, SplashPhase expected)
    {
        Assert.AreEqual(expected, SplashRules.PhaseAt(since, true));
    }

    [TestCase(0f, SplashPhase.Flinch)]
    [TestCase(0.44f, SplashPhase.Flinch)]
    [TestCase(0.45f, SplashPhase.None)]
    [TestCase(1f, SplashPhase.None)]
    public void AlreadyWet_OnlyAShortFlinch(float since, SplashPhase expected)
    {
        Assert.AreEqual(expected, SplashRules.PhaseAt(since, false));
    }

    [Test]
    public void ItStandsForTheWholeReaction_AndOnlyBrieflyAtMoreWater()
    {
        Assert.AreEqual(SplashRules.FlinchSeconds + SplashRules.ShakeSeconds, SplashRules.StandSeconds(true), 1e-5f);
        Assert.AreEqual(SplashRules.AgainSeconds, SplashRules.StandSeconds(false), 1e-5f);
        Assert.Less(SplashRules.StandSeconds(false), SplashRules.StandSeconds(true));
    }

    [TestCase(true, VoterState.Leaving, 1.5f, true)]
    [TestCase(true, VoterState.Waiting, 10f, true)]
    [TestCase(true, VoterState.Leaving, 1.49f, false)]
    [TestCase(true, VoterState.KnockedOut, 10f, false)]
    [TestCase(false, VoterState.Leaving, 10f, false)]
    public void FlinchesAgain_WetNotKnockedOutAndNotTooSoon(bool wet, VoterState state, float sinceLast, bool expected)
    {
        Assert.AreEqual(expected, SplashRules.FlinchesAgain(wet, state, sinceLast));
    }

    [Test]
    public void AStreamHeldOrTappedOnAWetVoter_FlinchesAtMostOncePerCooldown()
    {
        // Ten seconds of 60 frames a second; a new stream every 0.2 s, as fast as one can tap.
        float last = 0f; // the first squirt, which soaked it
        int flinches = 0;
        for (int frame = 1; frame <= 600; frame++)
        {
            float time = frame / 60f;
            bool newStream = frame % 12 == 0;
            if (newStream && SplashRules.FlinchesAgain(true, VoterState.Leaving, time - last))
            {
                last = time;
                flinches++;
            }
        }

        Assert.LessOrEqual(flinches, Mathf.CeilToInt(10f / SplashRules.FlinchCooldown));
        Assert.GreaterOrEqual(flinches, 5, "it does flinch again, just not every frame");
    }

    private const string LibraryPath = "Assets/Components/CharacterGenerator/Data/ExpressionLibrary.asset";

    /// <summary>The face <paramref name="look"/> shows, on the presets of the game (as VoterMood.ShowSplash builds it).</summary>
    private static FaceParams FaceOf(MoodLook look)
    {
        var library = AssetDatabase.LoadAssetAtPath<ExpressionLibrary>(LibraryPath);
        Assert.IsNotNull(library);
        ExpressionPreset preset = library.Get(look.Preset);
        Assert.IsNotNull(preset, look.Preset.ToString());
        return FaceParams.Add(FaceParams.LerpUnclamped(FaceParams.Neutral, preset.Face, look.Intensity), look.Delta);
    }

    [Test]
    public void TheFlinch_JoltsBack_ArmsUpInFrontOfTheFace_Frightened()
    {
        MoodLook look = VoterMoodRules.SplashLook(SplashPhase.Flinch, true).Value;
        Assert.AreEqual(Expression.Surprised, look.Preset);
        Assert.AreEqual(HandPose.CoverFace, look.Hands);
        Assert.AreEqual(BodyMotion.Recoil, look.Body);
        Assert.AreEqual(1f, look.Intensity);
    }

    [Test]
    public void TheFrightenedFace_EyesWideOpen_MouthWideOpen()
    {
        FaceParams face = FaceOf(VoterMoodRules.SplashLook(SplashPhase.Flinch, true).Value);
        Assert.GreaterOrEqual(face.EyeScale, 1.4f, "the eyes wide");
        Assert.LessOrEqual(face.LidTop, 0.02f, "the lids all the way up");
        Assert.LessOrEqual(face.Pupil, 0.45f, "small pupils: a fright");
        Assert.GreaterOrEqual(face.MouthOpen, 0.95f);
        Assert.GreaterOrEqual(face.MouthWidth, 30f, "a wide open mouth, not a small o");
    }

    [Test]
    public void TheIndignantFace_WideEyed_MouthOpenInProtest()
    {
        foreach (MoodLook look in new[] { VoterMoodRules.SplashLook(SplashPhase.Flinch, false).Value, VoterMoodRules.SplashLook(SplashPhase.ShakeOff, true).Value })
        {
            Assert.AreEqual(Expression.Annoyed, look.Preset);
            FaceParams face = FaceOf(look);
            FaceParams annoyed = FaceOf(MoodLook.Of(Expression.Annoyed, 1f));
            Assert.Less(face.LidTop, annoyed.LidTop - 0.3f, "not the half-shut lids of the plain annoyed face");
            Assert.GreaterOrEqual(face.MouthOpen, 0.7f, "the mouth open in protest");
            Assert.Greater(face.Teeth, 0.5f);
            Assert.Less(face.MouthCurve, 0f, "the corners down");
            Assert.Greater(face.Flush, 0f, "red in the face");
        }
    }

    [Test]
    public void TheFlinchAtMoreWater_ArmsUp_Indignant()
    {
        MoodLook look = VoterMoodRules.SplashLook(SplashPhase.Flinch, false).Value;
        Assert.AreEqual(Expression.Annoyed, look.Preset);
        Assert.AreEqual(HandPose.CoverFace, look.Hands);
        Assert.AreEqual(BodyMotion.Recoil, look.Body);
    }

    [Test]
    public void TheJolt_UpAndBack_AtOnce_ThenItHoldsBack()
    {
        HumanEmote.BodyPose jolt = HumanEmote.BodyFor(BodyMotion.Recoil, HumanEmote.RecoilJoltSeconds * 0.5f);
        HumanEmote.BodyPose held = HumanEmote.BodyFor(BodyMotion.Recoil, 1f);
        Assert.AreEqual(HumanEmote.RecoilHop, jolt.Lift, 1e-4f, "a jump at the fright");
        Assert.Greater(HumanEmote.RecoilHop, 0.04f);
        Assert.Less(jolt.HeadPitch, held.HeadPitch - 5f, "the head jerked back");
        Assert.Less(jolt.SpinePitch, held.SpinePitch, "the body further back with the jolt");
        Assert.AreEqual(0f, held.Lift, 1e-5f, "back on its feet");
        Assert.Less(held.SpinePitch, 0f, "and leaning back");
        Assert.AreEqual(0f, HumanEmote.BodyFor(BodyMotion.Recoil, 0f).Lift, 1e-5f, "from where it stood");

        // On the time since it was shown, and snapping in like the fists - not eased in over a fifth of a second.
        Assert.IsTrue(HumanEmote.RunsFromShow(BodyMotion.Recoil));
        Assert.IsFalse(HumanEmote.RunsFromShow(BodyMotion.ShakeOff));
        Assert.AreEqual(HumanEmote.GuardFadeSpeed, HumanEmote.FadeSpeedFor(HandPose.CoverFace, BodyMotion.Recoil));
        Assert.AreEqual(HumanEmote.FadeSpeed, HumanEmote.FadeSpeedFor(HandPose.CoverFace, BodyMotion.Tremble), "the scared voter as before");
        Assert.AreEqual(HumanEmote.GuardFadeSpeed, HumanEmote.FadeSpeedFor(HandPose.Fists, BodyMotion.Stomp));
    }

    [Test]
    public void ItStepsBack_AwayFromTheWater_OnTheFloor()
    {
        Vector3 voter = new Vector3(2f, 0f, 5f);
        Vector3 away = SplashRules.RecoilDirection(voter, new Vector3(2f, 1.6f, 2f), Vector3.back);
        Assert.AreEqual(1f, away.magnitude, 1e-4f);
        Assert.AreEqual(0f, away.y, 1e-5f, "along the floor, the gun held higher");
        Assert.Greater(away.z, 0.99f, "away from the player");

        Assert.Less(SplashRules.RecoilDirection(voter, null, Vector3.forward).z, -0.99f, "without a source: back from where it faces");
        Assert.Less(SplashRules.RecoilDirection(voter, voter + Vector3.up * 3f, Vector3.forward).z, -0.99f, "from straight above: back as well");

        Assert.Greater(SplashRules.RecoilFor(true), SplashRules.RecoilFor(false));
        Assert.Greater(SplashRules.RecoilFor(false), 0f, "at more water a little step");
        Assert.LessOrEqual(SplashRules.RecoilFor(true), 0.5f, "a step, not a leap: it stays in its place in the hall");
        Assert.LessOrEqual(SplashRules.RecoilSeconds, SplashRules.FlinchSeconds, "done while it flinches");
    }

    [Test]
    public void TheShakeOff_Indignant_AndTheBodyAndHandsShake()
    {
        MoodLook look = VoterMoodRules.SplashLook(SplashPhase.ShakeOff, true).Value;
        Assert.AreEqual(Expression.Annoyed, look.Preset);
        Assert.AreEqual(BodyMotion.ShakeOff, look.Body);
        Assert.AreEqual(HandPose.Flick, look.Hands);
        Assert.IsNull(VoterMoodRules.SplashLook(SplashPhase.None, true));

        // Quick: the shoulders twist to the other side within a fraction of a second.
        float quarter = 0.25f / HumanEmote.ShakeHertz;
        HumanEmote.BodyPose one = HumanEmote.BodyFor(BodyMotion.ShakeOff, quarter);
        HumanEmote.BodyPose other = HumanEmote.BodyFor(BodyMotion.ShakeOff, 3f * quarter);
        Assert.IsFalse(one.IsEmpty);
        Assert.Greater(one.SpineYaw, HumanEmote.ShakeTwist * 0.9f);
        Assert.Less(other.SpineYaw, -HumanEmote.ShakeTwist * 0.9f);
        Assert.IsTrue(HumanEmote.HasPose(HandPose.Flick, BodyMotion.ShakeOff));
        Assert.Greater(HumanEmote.ShakeTwist, 20f, "a twist one sees from across the hall");
    }

    [Test]
    public void TheShout_IsShortAndIndignant()
    {
        Assert.Greater(VoterVoiceRules.Splashed.Length, 2);
        foreach (string line in VoterVoiceRules.Splashed)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(line));
            Assert.LessOrEqual(line.Length, 24, line);
        }

        Assert.Contains(VoterVoiceRules.Pick(VoterVoiceRules.Splashed, 0.99f), VoterVoiceRules.Splashed);
    }
}
