using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Characters;
using PoliticalShift.EndScreen;
using PoliticalShift.Voters;

/// <summary>
/// Which face a voter shows (#3516, VoterMoodRules): the state gives the ground, events on
/// top win by priority, the fright at the first hit runs before the hit's own reaction and
/// falls back afterwards, a knock-out beats everything.
/// </summary>
public class VoterMoodRulesTests
{
    private static readonly int[] Priorities = VoterMoodRules.DefaultPriorities();

    [TestCase(VoterState.WalkingToBooth, false, Expression.Neutral)]
    [TestCase(VoterState.Waiting, false, Expression.Neutral)]
    [TestCase(VoterState.Voting, false, Expression.Focused)]
    [TestCase(VoterState.Leaving, true, Expression.Happy)]
    [TestCase(VoterState.Leaving, false, Expression.Annoyed)]
    [TestCase(VoterState.Fleeing, false, Expression.Scared)]
    [TestCase(VoterState.Fighting, false, Expression.Attack)]
    [TestCase(VoterState.KnockedOut, false, Expression.KnockedOut)]
    public void EveryState_HasItsFace(VoterState state, bool hasVoted, Expression expected)
    {
        Assert.AreEqual(expected, VoterMoodRules.Choose(new MoodInput { State = state, HasVoted = hasVoted }, Priorities));
    }

    [Test]
    public void LongInTheQueue_GetsBored()
    {
        var input = new MoodInput { State = VoterState.Waiting, WaitingSeconds = VoterMoodRules.BoredAfterSeconds - 0.1f };
        Assert.AreEqual(Expression.Neutral, VoterMoodRules.Choose(input, Priorities));
        input.WaitingSeconds = VoterMoodRules.BoredAfterSeconds;
        Assert.AreEqual(Expression.Bored, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void HigherPriority_Wins()
    {
        // Bored (1) < annoyed (2) < suspicious (3).
        var input = new MoodInput { State = VoterState.Waiting, WaitingSeconds = 60f, AnnoyedLeft = 1f };
        Assert.AreEqual(Expression.Annoyed, VoterMoodRules.Choose(input, Priorities));
        input.SeesRecognizedPlayer = true;
        Assert.AreEqual(Expression.Suspicious, VoterMoodRules.Choose(input, Priorities));

        // Fighting (attack 7) doesn't care about the disguise.
        input.State = VoterState.Fighting;
        Assert.AreEqual(Expression.Attack, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void SamePriority_TheEventBeatsTheState()
    {
        // Sent home without a vote (annoyed 2) - but the end screen (sad 2) came after.
        var input = new MoodInput { State = VoterState.Leaving, Outcome = Expression.Sad };
        Assert.AreEqual(Expression.Sad, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void Fright_RunsBeforeTheHitsReaction_ThenFallsBack()
    {
        // A fearful voter flees at once, but first it is frightened.
        var input = new MoodInput { State = VoterState.Fleeing, SurpriseLeft = 0.2f };
        Assert.AreEqual(Expression.Surprised, VoterMoodRules.Choose(input, Priorities));
        input.SurpriseLeft = 0f;
        Assert.AreEqual(Expression.Scared, VoterMoodRules.Choose(input, Priorities), "fright over: back to the state");

        // A defiant one: fright, then attack.
        input = new MoodInput { State = VoterState.Fighting, SurpriseLeft = 0.2f };
        Assert.AreEqual(Expression.Surprised, VoterMoodRules.Choose(input, Priorities));
        input.SurpriseLeft = 0f;
        Assert.AreEqual(Expression.Attack, VoterMoodRules.Choose(input, Priorities));

        // A stoic one: fright, then dizzy, then back to the booth.
        input = new MoodInput { State = VoterState.Voting, SurpriseLeft = 0.2f, DizzyLeft = 2f };
        Assert.AreEqual(Expression.Surprised, VoterMoodRules.Choose(input, Priorities));
        input.SurpriseLeft = 0f;
        Assert.AreEqual(Expression.Dizzy, VoterMoodRules.Choose(input, Priorities));
        input.DizzyLeft = 0f;
        Assert.AreEqual(Expression.Focused, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void KnockOut_BeatsEverything()
    {
        var input = new MoodInput
        {
            State = VoterState.KnockedOut, SurpriseLeft = 0.2f, DizzyLeft = 1f, AnnoyedLeft = 1f,
            SeesRecognizedPlayer = true, Outcome = Expression.Triumph,
        };
        Assert.AreEqual(Expression.KnockedOut, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void TheResult_DependsOnTheVotersParty()
    {
        var won = new ElectionResult(Party.Red, 10, 4, 0);
        Assert.AreEqual(Expression.Triumph, VoterMoodRules.ForOutcome(Party.Red, won));
        Assert.AreEqual(Expression.Sad, VoterMoodRules.ForOutcome(Party.Blue, won));

        var arrested = new ElectionResult(Party.Red, 10, 4, 0, true);
        Assert.AreEqual(Expression.Sad, VoterMoodRules.ForOutcome(Party.Red, arrested), "arrested: the opponent wins");

        Assert.IsNull(VoterMoodRules.ForOutcome(Party.Red, new ElectionResult(Party.Red, 5, 5, 0)), "tie: nobody cares");
    }

    [Test]
    public void PrioritiesFromTheData_AreUsed()
    {
        // Somebody turned the bored face up above suspicion in the presets.
        var priorities = (int[])Priorities.Clone();
        priorities[(int)Expression.Bored] = 9;
        var input = new MoodInput { State = VoterState.Waiting, WaitingSeconds = 60f, SeesRecognizedPlayer = true };
        Assert.AreEqual(Expression.Bored, VoterMoodRules.Choose(input, priorities));
    }

    [Test]
    public void SameSeed_SameTemperament_DifferentSeeds_AllSorts()
    {
        VoterTemperament a = VoterTemperament.FromSeed(4711);
        VoterTemperament b = VoterTemperament.FromSeed(4711);
        Assert.AreEqual(a.Cheer, b.Cheer);
        Assert.AreEqual(a.Patience, b.Patience);
        Assert.AreEqual(a.Expressiveness, b.Expressiveness);
        Assert.AreEqual(a.SpecialEyes, b.SpecialEyes);

        float minCheer = 1f, maxCheer = 0f, minBored = 99f, maxBored = 0f;
        int special = 0;
        const int Voters = 300;
        for (int seed = 1; seed <= Voters; seed++)
        {
            VoterTemperament t = VoterTemperament.FromSeed(seed);
            minCheer = UnityEngine.Mathf.Min(minCheer, t.Cheer);
            maxCheer = UnityEngine.Mathf.Max(maxCheer, t.Cheer);
            minBored = UnityEngine.Mathf.Min(minBored, t.BoredAfter);
            maxBored = UnityEngine.Mathf.Max(maxBored, t.BoredAfter);
            Assert.That(t.Expressiveness, Is.InRange(0.7f, 1.15f));
            special += t.SpecialEyes ? 1 : 0;
        }

        Assert.Less(minCheer, 0.1f, "grumpy ones");
        Assert.Greater(maxCheer, 0.9f, "sunny ones");
        Assert.Less(minBored, 15f, "impatient ones");
        Assert.Greater(maxBored, 30f, "patient ones");
        Assert.That(special, Is.InRange(Voters / 5, Voters * 3 / 5), "^^ eyes for some, not all");

        // No two voters share a temperament by accident (System.Random takes |seed|).
        var seen = new HashSet<float>();
        for (int seed = 3000; seed < 3400; seed++)
        {
            Assert.IsTrue(seen.Add(VoterTemperament.FromSeed(seed).Cheer), $"seed {seed} repeats another voter's temperament");
        }
    }

    [Test]
    public void LeavingHappy_LooksDifferent_FromVoterToVoter()
    {
        var variants = new HashSet<string>();
        int arcs = 0, waves = 0;
        const int Voters = 200;
        for (int seed = 1; seed <= Voters; seed++)
        {
            MoodLook look = VoterMoodRules.LookFor(Expression.Happy, VoterTemperament.FromSeed(seed), new System.Random(seed));
            variants.Add($"{look.Preset} {look.Intensity:F1} {look.Delta.BrowAngle:F1} {look.Hands} {look.Body}");
            arcs += look.Preset == Expression.Happy && look.SpecialEyes ? 1 : 0;
            waves += look.Hands == HandPose.Wave ? 1 : 0;
        }

        Assert.GreaterOrEqual(variants.Count, 6, "beaming, content, relieved, smug, bored - and more or less of each");
        Assert.That(arcs, Is.InRange(5, Voters / 2), "^^ eyes for a part only");
        Assert.That(waves, Is.InRange(5, Voters / 2), "not everybody waves");
    }

    [Test]
    public void EveryCalmState_Varies()
    {
        foreach (Expression expression in new[] { Expression.Neutral, Expression.Bored, Expression.Focused, Expression.Annoyed })
        {
            var variants = new HashSet<string>();
            for (int seed = 1; seed <= 100; seed++)
            {
                MoodLook look = VoterMoodRules.LookFor(expression, VoterTemperament.FromSeed(seed), new System.Random(seed));
                variants.Add($"{look.Preset} {look.Intensity:F2} {look.Hands} {look.Body}");
            }

            Assert.GreaterOrEqual(variants.Count, 3, expression.ToString());
        }
    }

    [TestCase(Expression.Surprised)]
    [TestCase(Expression.Scared)]
    [TestCase(Expression.Attack)]
    [TestCase(Expression.Dizzy)]
    [TestCase(Expression.KnockedOut)]
    public void HardReactions_StayAsTheyAre_AndComeAtOnce(Expression expression)
    {
        for (int seed = 1; seed <= 50; seed++)
        {
            MoodLook look = VoterMoodRules.LookFor(expression, VoterTemperament.FromSeed(seed), new System.Random(seed));
            Assert.AreEqual(expression, look.Preset);
            Assert.IsTrue(look.SpecialEyes, "X, spiral: always");
            Assert.IsTrue(look.Effects);
            Assert.IsNull(look.Hands);
            Assert.IsNull(look.Body);
            Assert.GreaterOrEqual(look.Intensity, 0.95f);
        }

        Assert.AreEqual(0f, VoterMoodRules.DelayFor(Expression.Neutral, expression, 0.9f), "at once");
        Assert.AreEqual(0f, VoterMoodRules.DelayFor(expression, Expression.Neutral, 0.9f), "and back at once");
    }

    [Test]
    public void CalmChanges_ComeLate_NotInUnison()
    {
        Assert.AreEqual(0f, VoterMoodRules.DelayFor(Expression.Neutral, Expression.Bored, 0f));
        Assert.AreEqual(VoterMoodRules.MaxDelay, VoterMoodRules.DelayFor(Expression.Neutral, Expression.Bored, 1f), 1e-5f);
        Assert.AreEqual(0.75f, VoterMoodRules.DelayFor(Expression.Focused, Expression.Happy, 0.5f), 1e-5f);
    }

    [Test]
    public void Patience_DecidesWhenTheQueueGetsBoring()
    {
        var input = new MoodInput { State = VoterState.Waiting, WaitingSeconds = 14f, BoredAfter = 12f };
        Assert.AreEqual(Expression.Bored, VoterMoodRules.Choose(input, Priorities), "impatient");
        input.BoredAfter = 30f;
        Assert.AreEqual(Expression.Neutral, VoterMoodRules.Choose(input, Priorities), "patient");
    }

    [Test]
    public void Fidgets_GlanceAside_OrSmirk()
    {
        FaceParams neutral = FaceParams.Neutral;
        Assert.AreEqual(-0.8f, VoterMoodRules.Fidget(neutral, 0, -1f).LookX, 1e-5f);
        FaceParams smirk = VoterMoodRules.Fidget(neutral, 1, 1f);
        Assert.Greater(smirk.MouthCurve, neutral.MouthCurve);
        Assert.AreEqual(0.5f, smirk.MouthSkew, 1e-5f);
    }

    [Test]
    public void LeavingWithTheVote_IsGlad_NeverBoredOrSad()
    {
        for (int seed = 1; seed <= 500; seed++)
        {
            MoodLook look = VoterMoodRules.LookFor(Expression.Happy, VoterTemperament.FromSeed(seed), new System.Random(seed));
            Assert.That(look.Preset, Is.EqualTo(Expression.Happy).Or.EqualTo(Expression.Triumph), $"seed {seed}");
            FaceParams face = FaceOf(look);
            Assert.Greater(face.MouthCurve, 0.15f, $"seed {seed}: smiling");
            Assert.Greater(face.BrowAngle, -0.2f, $"seed {seed}: no inner brows up (that reads as sad)");
        }
    }

    [Test]
    public void BoredOnlyInTheQueue_SadOnlyAtTheEnd()
    {
        foreach (Expression expression in System.Enum.GetValues(typeof(Expression)))
        {
            if (expression == Expression.Sad || VoterMoodRules.IsHard(expression))
            {
                continue;
            }

            for (int seed = 1; seed <= 200; seed++)
            {
                MoodLook look = VoterMoodRules.LookFor(expression, VoterTemperament.FromSeed(seed), new System.Random(seed));
                Assert.AreNotEqual(Expression.Sad, look.Preset, $"{expression} seed {seed}");
                if (expression != Expression.Bored)
                {
                    Assert.AreNotEqual(Expression.Bored, look.Preset, $"{expression} seed {seed}: boredom is for the queue");
                }

                FaceParams face = FaceOf(look);
                Assert.IsFalse(face.BrowAngle < -0.25f && face.MouthCurve < 0f, $"{expression} seed {seed} looks sad");
            }
        }
    }

    [Test]
    public void EachVoter_KeepsItsLook_AfterAShortReaction()
    {
        for (int seed = 1; seed <= 100; seed++)
        {
            var book = new LookBook(VoterTemperament.FromSeed(seed), new System.Random(seed));
            MoodLook leaving = book.For(Expression.Happy);
            book.For(Expression.Suspicious);
            book.For(Expression.Annoyed);
            MoodLook again = book.For(Expression.Happy);
            Assert.AreEqual(leaving.Preset, again.Preset, $"seed {seed}");
            Assert.AreEqual(leaving.Intensity, again.Intensity);
            Assert.AreEqual(leaving.SpecialEyes, again.SpecialEyes);
            Assert.AreEqual(leaving.Hands, again.Hands);
            Assert.AreEqual(leaving.Body, again.Body);
            Assert.AreEqual(leaving.Delta, again.Delta);
        }
    }

    #region Faking (#3580)

    [Test]
    public void Faking_LooksSuspicious()
    {
        // A smuggler in a booth is Voting, which on its own is Focused (priority 1).
        var input = new MoodInput { State = VoterState.Voting, Faking = true };
        Assert.AreEqual(Expression.Suspicious, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void NotFaking_InABooth_IsJustFocused()
    {
        var input = new MoodInput { State = VoterState.Voting };
        Assert.AreEqual(Expression.Focused, VoterMoodRules.Choose(input, Priorities));
    }

    [TestCase(VoterState.Fleeing, Expression.Scared)]
    [TestCase(VoterState.Fighting, Expression.Attack)]
    [TestCase(VoterState.KnockedOut, Expression.KnockedOut)]
    public void HardReactions_BeatFaking(VoterState state, Expression expected)
    {
        // Somebody who has just been hit with a hammer has stopped worrying about being watched.
        var input = new MoodInput { State = state, Faking = true };
        Assert.AreEqual(expected, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void TheFright_BeatsFaking()
    {
        var input = new MoodInput { State = VoterState.Voting, Faking = true, SurpriseLeft = 0.4f };
        Assert.AreEqual(Expression.Surprised, VoterMoodRules.Choose(input, Priorities));
    }

    [Test]
    public void TheSign_ReplacesTheThinkingDots()
    {
        // Both hang on the Symbol bone over the head (FaceRig): the sign the player acts on wins.
        FaceEffects suspicious = FaceEffects.Dots | FaceEffects.ShiftyEyes;
        FaceEffects with = VoterMoodRules.WithTell(suspicious, FaceEffects.Exclaim | FaceEffects.ShiftyEyes);
        Assert.AreEqual(FaceEffects.None, with & FaceEffects.Dots);
        Assert.AreEqual(FaceEffects.Exclaim, with & FaceEffects.Exclaim);
        Assert.AreEqual(FaceEffects.ShiftyEyes, with & FaceEffects.ShiftyEyes, "the wandering eyes stay");
    }

    [Test]
    public void WithoutASign_TheDotsStay()
    {
        FaceEffects suspicious = FaceEffects.Dots | FaceEffects.ShiftyEyes;
        Assert.AreEqual(suspicious, VoterMoodRules.WithTell(suspicious, FaceEffects.None));
    }

    #endregion

    /// <summary>The face a look shows: its preset's (concept values) at its intensity, plus its changes.</summary>
    private static FaceParams FaceOf(MoodLook look)
    {
        ExpressionPreset preset = UnityEngine.ScriptableObject.CreateInstance<ExpressionPreset>();
        try
        {
            ExpressionDefaults.Apply(preset, look.Preset);
            return FaceParams.Add(FaceParams.LerpUnclamped(FaceParams.Neutral, preset.Face, look.Intensity), look.Delta);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(preset);
        }
    }
}
