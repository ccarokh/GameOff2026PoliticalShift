using Gibberish;
using NUnit.Framework;
using PoliticalShift.Tools;
using PoliticalShift.Voters;

/**
 * Every weapon does damage on one scale (#3678): from 30 % of its health taken a voter fights
 * back, from 80 % it runs, at 100 % it is down - the fists 24, the hammer 16, a squirt of the
 * water pistol 16 (one stream on one voter), a foam dart 24. A small voter (60) gives in with
 * fewer hits than a big one (140), with every weapon. Water and darts no longer send a voter
 * home at once: hardly hurt it is Soaked or Nerfed and carries on. How a voter runs off
 * depends on what drove it off and how often it was hit.
 */
public class VoterDamageTests
{
    private const int Small = BonkRules.DefaultMinHp;
    private const int Big = BonkRules.DefaultMaxHp;

    private static readonly PlayerAttack[] Weapons = { PlayerAttack.Punch, PlayerAttack.Hammer, PlayerAttack.Water, PlayerAttack.Dart };

    [Test]
    public void TheDamage_OfEveryWeapon()
    {
        var damage = new WeaponDamage();
        Assert.AreEqual(24, damage.For(PlayerAttack.Punch));
        Assert.AreEqual(16, damage.For(PlayerAttack.Hammer));
        Assert.AreEqual(16, damage.For(PlayerAttack.Water));
        Assert.AreEqual(24, damage.For(PlayerAttack.Dart));
        Assert.AreEqual(0.3f, BonkRules.DefaultFightFrom);
        Assert.AreEqual(0.8f, BonkRules.DefaultFleeFrom);
    }

    /// <summary>The asset the game reads (ToolModels) holds the same numbers - nothing overrides them unseen.</summary>
    [Test]
    public void TheGame_UsesTheseNumbers()
    {
        WeaponDamage current = WeaponDamage.Current;
        foreach (PlayerAttack weapon in Weapons)
        {
            Assert.AreEqual(new WeaponDamage().For(weapon), current.For(weapon), weapon.ToString());
        }
    }

    // The numbers of the ticket: hits until a voter fights, runs, is down.
    [TestCase(PlayerAttack.Punch, Small, 1, 2, 3)]
    [TestCase(PlayerAttack.Hammer, Small, 2, 3, 4)]
    [TestCase(PlayerAttack.Water, Small, 2, 3, 4)]
    [TestCase(PlayerAttack.Dart, Small, 1, 2, 3)]
    [TestCase(PlayerAttack.Punch, Big, 2, 5, 6)]
    [TestCase(PlayerAttack.Hammer, Big, 3, 7, 9)]
    [TestCase(PlayerAttack.Water, Big, 3, 7, 9)]
    [TestCase(PlayerAttack.Dart, Big, 2, 5, 6)]
    public void HitsUntil_FightRunAndFloor(PlayerAttack weapon, int maxHp, int fight, int run, int down)
    {
        int damage = new WeaponDamage().For(weapon);
        Assert.AreEqual(fight, BonkRules.HitsUntil(BonkRules.DefaultFightFrom, damage, maxHp), "fights back");
        Assert.AreEqual(run, BonkRules.HitsUntil(BonkRules.DefaultFleeFrom, damage, maxHp), "runs");
        Assert.AreEqual(down, BonkRules.HitsUntil(1f, damage, maxHp), "down");
    }

    /// <summary>Hit after hit, as the voter takes it: the reactions line up with the numbers above.</summary>
    [TestCase(PlayerAttack.Water, Small)]
    [TestCase(PlayerAttack.Water, Big)]
    [TestCase(PlayerAttack.Dart, Small)]
    [TestCase(PlayerAttack.Dart, Big)]
    [TestCase(PlayerAttack.Punch, Small)]
    [TestCase(PlayerAttack.Hammer, Big)]
    public void HitAfterHit_AnnoyedFightingRunningDown(PlayerAttack weapon, int maxHp)
    {
        int damage = new WeaponDamage().For(weapon);
        int fight = BonkRules.HitsUntil(BonkRules.DefaultFightFrom, damage, maxHp);
        int run = BonkRules.HitsUntil(BonkRules.DefaultFleeFrom, damage, maxHp);
        int down = BonkRules.HitsUntil(1f, damage, maxHp);
        int taken = 0;
        VoterState state = VoterState.Waiting;
        for (int hit = 1; hit <= down; hit++)
        {
            taken += damage;
            HitReaction reaction = BonkRules.ForWeapon(BonkRules.ReactionTo(VoterType.Normal, BonkRules.Taken(taken, maxHp), state, false), weapon);
            HitReaction expected = hit == down ? HitReaction.KnockOut
                : hit == run ? HitReaction.Flee
                : hit > run ? HitReaction.CarryOn
                : hit == fight ? HitReaction.FightBack
                : hit > fight ? HitReaction.CarryOn
                : Annoyed(weapon);
            Assert.AreEqual(expected, reaction, $"{weapon}, {maxHp} health, hit {hit}");
            state = reaction switch
            {
                HitReaction.FightBack => VoterState.Fighting,
                HitReaction.Flee => VoterState.Fleeing,
                _ => state,
            };
        }
    }

    [Test]
    public void ASmallVoter_GivesInSooner_WithEveryWeapon()
    {
        foreach (PlayerAttack weapon in Weapons)
        {
            int damage = new WeaponDamage().For(weapon);
            foreach (float share in new[] { BonkRules.DefaultFightFrom, BonkRules.DefaultFleeFrom, 1f })
            {
                Assert.Less(BonkRules.HitsUntil(share, damage, Small), BonkRules.HitsUntil(share, damage, Big), $"{weapon} to {share:P0}");
            }
        }
    }

    [Test]
    public void WaterAndDarts_NoLongerSendHome_HardlyHurtTheyAnnoy()
    {
        Assert.AreEqual(HitReaction.Soaked, BonkRules.ForWeapon(HitReaction.Push, PlayerAttack.Water));
        Assert.AreEqual(HitReaction.Nerfed, BonkRules.ForWeapon(HitReaction.Push, PlayerAttack.Dart));
        Assert.AreEqual(HitReaction.Push, BonkRules.ForWeapon(HitReaction.Push, PlayerAttack.Hammer), "the hammer: a shove back");
        Assert.AreEqual(HitReaction.Push, BonkRules.ForWeapon(HitReaction.Push, PlayerAttack.Punch), "the fists: a shove back");
        foreach (HitReaction other in new[] { HitReaction.FightBack, HitReaction.Flee, HitReaction.KnockOut, HitReaction.CarryOn, HitReaction.Ignored })
        {
            Assert.AreEqual(other, BonkRules.ForWeapon(other, PlayerAttack.Water), other.ToString());
            Assert.AreEqual(other, BonkRules.ForWeapon(other, PlayerAttack.Dart), other.ToString());
        }
    }

    [Test]
    public void AFearfulVoter_RunsAtTheFirstHit_OfAnyWeapon_AStayerFightsToTheFloor()
    {
        foreach (PlayerAttack weapon in Weapons)
        {
            float first = BonkRules.Taken(new WeaponDamage().For(weapon), Big);
            Assert.AreEqual(HitReaction.Flee, BonkRules.ForWeapon(BonkRules.ReactionTo(VoterType.Fearful, first, VoterState.Waiting, false), weapon), weapon.ToString());
            Assert.AreEqual(HitReaction.FightBack, BonkRules.ReactionTo(VoterType.Normal, 0.95f, VoterState.Waiting, true), "a stayer doesn't run");
            Assert.AreEqual(HitReaction.KnockOut, BonkRules.ReactionTo(VoterType.Normal, 1f, VoterState.Fighting, true), "but goes down");
        }
    }

    [TestCase(PlayerAttack.Water, 3, FleeStyle.Dripping)]
    [TestCase(PlayerAttack.Dart, 2, FleeStyle.Grumbling)]
    [TestCase(PlayerAttack.Hammer, 3, FleeStyle.Hurt)]
    [TestCase(PlayerAttack.Punch, 2, FleeStyle.Hurt)]
    [TestCase(PlayerAttack.Water, 4, FleeStyle.Panic)]
    [TestCase(PlayerAttack.Dart, 5, FleeStyle.Panic)]
    [TestCase(PlayerAttack.Hammer, 7, FleeStyle.Panic)]
    [TestCase(PlayerAttack.Punch, 1, FleeStyle.Hurt)]
    public void HowItRunsOff_ByWeaponAndHits(PlayerAttack weapon, int hits, FleeStyle expected)
    {
        Assert.AreEqual(expected, FleeStyleRules.Choose(weapon, hits));
    }

    [Test]
    public void ThePanic_IsASprintWithACry_TheOthersSlowerAndIndignantOrGroaning()
    {
        Assert.Greater(FleeStyleRules.SpeedFactor(FleeStyle.Panic), FleeStyleRules.SpeedFactor(FleeStyle.Hurt));
        Assert.Greater(FleeStyleRules.SpeedFactor(FleeStyle.Hurt), FleeStyleRules.SpeedFactor(FleeStyle.Dripping));
        Assert.Greater(FleeStyleRules.SpeedFactor(FleeStyle.Dripping), FleeStyleRules.SpeedFactor(FleeStyle.Grumbling));
        Assert.Greater(FleeStyleRules.SpeedFactor(FleeStyle.Grumbling) * 3.5f, 1.4f, "still faster than a walk home");

        Assert.AreEqual(GibberishMood.Panicked, FleeStyleRules.Mood(FleeStyle.Panic));
        Assert.AreEqual(GibberishMood.Groan, FleeStyleRules.Mood(FleeStyle.Hurt));
        Assert.AreEqual(GibberishMood.Indignant, FleeStyleRules.Mood(FleeStyle.Dripping));
        Assert.AreEqual(GibberishMood.Indignant, FleeStyleRules.Mood(FleeStyle.Grumbling));
        foreach (FleeStyle style in System.Enum.GetValues(typeof(FleeStyle)))
        {
            CollectionAssert.IsNotEmpty(VoterVoiceRules.LinesFor(FleeStyleRules.Mood(style)), style.ToString());
        }
    }

    private static HitReaction Annoyed(PlayerAttack weapon) => BonkRules.ForWeapon(HitReaction.Push, weapon);
}
