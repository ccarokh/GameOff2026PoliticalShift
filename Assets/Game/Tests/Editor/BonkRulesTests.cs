using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * What a hit does to a voter (#3484, BonkRules): health from the body, the reaction from the
 * percentage that is left.
 *
 * Why it was changed: with three fixed hits every voter took the same beating, so the bat was
 * a counter and the room had no shape. Health from the body size ties the answer to something
 * the player can see - a big voter standing there is visibly more work than a small one - and
 * the thresholds decide what that work costs him: a shove back while they are fresh, a fight
 * in the middle, and a runner near the end.
 *
 * Since #3678 the scale is the damage TAKEN: under 30 % a shove (annoyed at a distance), from
 * 30 % a fight, from 80 % a runner, at 100 % down - for every weapon. The numbers here: 60 to
 * 140 health, the hammer at 16 damage, 18 % fearful, 30 % of the rest stayers.
 */
public class BonkRulesTests
{
    private const int MinHp = BonkRules.DefaultMinHp;
    private const int MaxHp = BonkRules.DefaultMaxHp;
    private const int BatDamage = BonkRules.DefaultBatDamage;

    /// <summary>The smallest and the biggest body the voter catalog makes (m), as VoterSpawner passes them.</summary>
    private static readonly Vector2 Smallest = new(0.6f, 1.65f);
    private static readonly Vector2 Biggest = new(0.7f, 1.85f);

    #region Health from the body

    [Test]
    public void TheSmallestBody_HasTheLeastHealth_TheBiggestTheMost()
    {
        Assert.AreEqual(MinHp, BonkRules.HpFor(Smallest, Smallest, Biggest, MinHp, MaxHp));
        Assert.AreEqual(MaxHp, BonkRules.HpFor(Biggest, Smallest, Biggest, MinHp, MaxHp));
    }

    [Test]
    public void WidthAndHeight_CountTheSame()
    {
        // Wide and short against narrow and tall: the same health, because each counts half.
        var wideShort = new Vector2(Biggest.x, Smallest.y);
        var narrowTall = new Vector2(Smallest.x, Biggest.y);

        Assert.AreEqual(BonkRules.HpFor(wideShort, Smallest, Biggest, MinHp, MaxHp),
            BonkRules.HpFor(narrowTall, Smallest, Biggest, MinHp, MaxHp));
        Assert.AreEqual((MinHp + MaxHp) / 2, BonkRules.HpFor(wideShort, Smallest, Biggest, MinHp, MaxHp), 1);
    }

    [Test]
    public void BiggerBodies_NeverHaveLessHealth()
    {
        int last = 0;
        for (int step = 0; step <= 10; step++)
        {
            float t = step / 10f;
            var body = new Vector2(Mathf.Lerp(Smallest.x, Biggest.x, t), Mathf.Lerp(Smallest.y, Biggest.y, t));
            int hp = BonkRules.HpFor(body, Smallest, Biggest, MinHp, MaxHp);

            Assert.GreaterOrEqual(hp, last, $"step {step}");
            Assert.GreaterOrEqual(hp, MinHp);
            Assert.LessOrEqual(hp, MaxHp);
            last = hp;
        }
    }

    [Test]
    public void ABodyOutsideTheCatalog_CannotBreakTheScale()
    {
        Assert.AreEqual(MinHp, BonkRules.HpFor(new Vector2(0.1f, 0.5f), Smallest, Biggest, MinHp, MaxHp));
        Assert.AreEqual(MaxHp, BonkRules.HpFor(new Vector2(3f, 4f), Smallest, Biggest, MinHp, MaxHp));

        // A room where everybody is the same size: everybody in the middle, nothing divided by zero.
        int same = BonkRules.HpFor(Smallest, Smallest, Smallest, MinHp, MaxHp);
        Assert.AreEqual((MinHp + MaxHp) / 2, same, 1);
    }

    [Test]
    public void TheHammerTakes_FourBlowsForASmallVoter_AndNineForABigOne()
    {
        // The feel #3484 asks for, in numbers (#3678): the same swing is more than twice the
        // work on the biggest voter in the room as on the smallest.
        Assert.AreEqual(4, Mathf.CeilToInt(MinHp / (float)BatDamage));
        Assert.AreEqual(9, Mathf.CeilToInt(MaxHp / (float)BatDamage));
    }

    #endregion

    #region Who is who

    [TestCase(0f, VoterType.Fearful)]
    [TestCase(0.179f, VoterType.Fearful)]
    [TestCase(0.18f, VoterType.Normal)]
    [TestCase(0.999f, VoterType.Normal)]
    public void RollType_FollowsTheFearfulShare(float roll, VoterType expected)
    {
        Assert.AreEqual(expected, BonkRules.RollType(BonkRules.DefaultFearfulShare, roll));
    }

    [Test]
    public void RollType_AShareOfNoneOrAll()
    {
        Assert.AreEqual(VoterType.Normal, BonkRules.RollType(0f, 0f), "nobody is fearful");
        Assert.AreEqual(VoterType.Fearful, BonkRules.RollType(1f, 0.999f), "everybody is");
        Assert.AreEqual(VoterType.Normal, BonkRules.RollType(-1f, 0f), "a share out of range is clamped");
        Assert.AreEqual(VoterType.Fearful, BonkRules.RollType(5f, 0.5f));
    }

    [Test]
    public void RollType_ManyRolls_MatchTheShare()
    {
        var random = new System.Random(42);
        int fearful = 0;
        for (int i = 0; i < 9000; i++)
        {
            if (BonkRules.RollType(BonkRules.DefaultFearfulShare, (float)random.NextDouble()) == VoterType.Fearful)
            {
                fearful++;
            }
        }

        Assert.AreEqual(9000 * BonkRules.DefaultFearfulShare, fearful, 200);
    }

    [Test]
    public void RollStayer_FollowsItsShare()
    {
        Assert.IsTrue(BonkRules.RollStayer(BonkRules.DefaultStayerShare, 0.29f));
        Assert.IsFalse(BonkRules.RollStayer(BonkRules.DefaultStayerShare, 0.31f));
        Assert.IsFalse(BonkRules.RollStayer(0f, 0f));
        Assert.IsTrue(BonkRules.RollStayer(1f, 0.999f));
    }

    #endregion

    #region What a hit does

    [Test]
    public void HardlyHurt_TheVoterShovesBackAndCarriesOn()
    {
        Assert.AreEqual(HitReaction.Push, React(0f, VoterState.Waiting));
        Assert.AreEqual(HitReaction.Push, React(0.1f, VoterState.WalkingToBooth));
        Assert.AreEqual(HitReaction.Push, React(0.29f, VoterState.Voting), "just under 30 % still pushes");
    }

    [Test]
    public void From30Percent_TheVoterFightsBack()
    {
        Assert.AreEqual(HitReaction.FightBack, React(0.3f, VoterState.Waiting), "the threshold itself fights");
        Assert.AreEqual(HitReaction.FightBack, React(18f / 60f, VoterState.Waiting), "18 of 60, however the float rounds");
        Assert.AreEqual(HitReaction.FightBack, React(0.5f, VoterState.WalkingToBooth));
        Assert.AreEqual(HitReaction.FightBack, React(0.79f, VoterState.Voting), "just under 80 % still fights");
    }

    [Test]
    public void From80Percent_TheVoterRuns_UnlessItIsAStayer()
    {
        Assert.AreEqual(HitReaction.Flee, React(0.8f, VoterState.Waiting), "the threshold itself runs");
        Assert.AreEqual(HitReaction.Flee, React(48f / 60f, VoterState.Waiting), "48 of 60, however the float rounds");
        Assert.AreEqual(HitReaction.Flee, React(0.99f, VoterState.Fighting), "even out of a fight");
        Assert.AreEqual(HitReaction.FightBack, React(0.8f, VoterState.Waiting, stayer: true));
        Assert.AreEqual(HitReaction.CarryOn, React(0.99f, VoterState.Fighting, stayer: true), "a stayer fights on to the last point");
    }

    [Test]
    public void AllOfItTaken_EverybodyGoesDown()
    {
        Assert.AreEqual(HitReaction.KnockOut, React(1f, VoterState.Waiting));
        Assert.AreEqual(HitReaction.KnockOut, React(1f, VoterState.Fighting, stayer: true));
        Assert.AreEqual(HitReaction.KnockOut, BonkRules.ReactionTo(VoterType.Fearful, 1f, VoterState.Fleeing, false));
        Assert.AreEqual(1f, BonkRules.Taken(64, 60), "more than all of it is all of it");
    }

    [Test]
    public void AFearfulVoter_RunsAtTheFirstHit_HoweverFreshItIs()
    {
        Assert.AreEqual(HitReaction.Flee, BonkRules.ReactionTo(VoterType.Fearful, 0.01f, VoterState.Waiting, false));
        Assert.AreEqual(HitReaction.Flee, BonkRules.ReactionTo(VoterType.Fearful, 0.5f, VoterState.Voting, false));
        Assert.AreEqual(HitReaction.CarryOn, BonkRules.ReactionTo(VoterType.Fearful, 0.5f, VoterState.Fleeing, false),
            "already running: it just keeps running");
    }

    [Test]
    public void AVoterThatIsAlreadyDoingIt_JustCarriesOn()
    {
        // No restarting a fight with every blow, and nobody stops running to shove back.
        Assert.AreEqual(HitReaction.CarryOn, React(0.5f, VoterState.Fighting));
        Assert.AreEqual(HitReaction.CarryOn, React(0.5f, VoterState.Fleeing));
        Assert.AreEqual(HitReaction.CarryOn, React(0.05f, VoterState.Fighting), "a tap does not push somebody out of a fight");
        Assert.AreEqual(HitReaction.CarryOn, React(0.05f, VoterState.Fleeing));
    }

    [TestCase(VoterType.Normal)]
    [TestCase(VoterType.Fearful)]
    public void KnockedOut_IgnoresHits(VoterType type)
    {
        Assert.AreEqual(HitReaction.Ignored, BonkRules.ReactionTo(type, 1f, VoterState.KnockedOut, false));
        Assert.AreEqual(HitReaction.Ignored, BonkRules.ReactionTo(type, 0.5f, VoterState.KnockedOut, true));
    }

    [Test]
    public void TheThresholds_AreAdjustable()
    {
        // Pushing switched off (a fight from nothing taken): the first hit already starts a fight.
        Assert.AreEqual(HitReaction.FightBack, BonkRules.ReactionTo(VoterType.Normal, 0.01f, VoterState.Waiting, false, 0f, 0.8f));
        Assert.AreEqual(HitReaction.FightBack, BonkRules.ReactionTo(VoterType.Normal, 0.01f, VoterState.Waiting, false, -5f, 0.8f),
            "a threshold out of range is clamped, it does not invert the rule");

        // Flight switched off (from all of it taken, which is the knock-out): they fight down to the floor.
        Assert.AreEqual(HitReaction.FightBack, BonkRules.ReactionTo(VoterType.Normal, 0.95f, VoterState.Waiting, false, 0.3f, 1f));
    }

    [Test]
    public void TheWholeWayDown_WithTheBat()
    {
        // A big voter, hit with the hammer over and over (#3678): push, push, fight from 30 %,
        // fighting on, runs from 80 %, keeps running, down at 100 %.
        var expected = new[]
        {
            HitReaction.Push, HitReaction.Push, HitReaction.FightBack, HitReaction.CarryOn, HitReaction.CarryOn,
            HitReaction.CarryOn, HitReaction.Flee, HitReaction.CarryOn, HitReaction.KnockOut,
        };

        int taken = 0;
        VoterState state = VoterState.Waiting;
        for (int i = 0; i < expected.Length; i++)
        {
            taken = Mathf.Min(MaxHp, taken + BatDamage);
            HitReaction reaction = BonkRules.ReactionTo(VoterType.Normal, BonkRules.Taken(taken, MaxHp), state, false);

            Assert.AreEqual(expected[i], reaction, $"hit {i + 1}, {taken} taken");
            state = StateAfter(state, reaction);
        }

        Assert.AreEqual(MaxHp, taken, "nine blows and the biggest voter in the room is down");
    }

    #endregion

    [Test]
    public void CanSwing_OnlyWhenFree()
    {
        Assert.IsTrue(BonkRules.CanSwing(true, true, false, false, false, false, 0.5f, 0.5f));
        Assert.IsFalse(BonkRules.CanSwing(false, true, false, false, false, false, 9f, 0.5f), "not in hand");
        Assert.IsFalse(BonkRules.CanSwing(true, false, false, false, false, false, 9f, 0.5f), "input off");
        Assert.IsFalse(BonkRules.CanSwing(true, true, true, false, false, false, 9f, 0.5f), "in a booth");
        Assert.IsFalse(BonkRules.CanSwing(true, true, false, true, false, false, 9f, 0.5f), "fading");
        Assert.IsFalse(BonkRules.CanSwing(true, true, false, false, true, false, 9f, 0.5f), "paused");
        Assert.IsFalse(BonkRules.CanSwing(true, true, false, false, false, true, 9f, 0.5f), "looking at something usable");
        Assert.IsFalse(BonkRules.CanSwing(true, true, false, false, false, false, 0.49f, 0.5f), "cooldown");
    }

    private static HitReaction React(float taken, VoterState state, bool stayer = false)
    {
        return BonkRules.ReactionTo(VoterType.Normal, taken, state, stayer);
    }

    /// <summary>What the voter is doing after <paramref name="reaction"/> - as VoterNpc applies it.</summary>
    private static VoterState StateAfter(VoterState state, HitReaction reaction)
    {
        return reaction switch
        {
            HitReaction.FightBack => VoterState.Fighting,
            HitReaction.Flee => VoterState.Fleeing,
            HitReaction.KnockOut => VoterState.KnockedOut,
            _ => state,
        };
    }
}
