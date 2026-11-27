using NUnit.Framework;
using PoliticalShift.Guard;
using PoliticalShift.Tools;
using UnityEngine;

/**
 * The player attacks a guard himself (#3561): a punch, a hammer blow, the water stream or a
 * foam dart on the election supervisor or the guard at his post is an arrest - wherever he
 * looks, since he can't miss it -, never during the truce, and only the player's own attacks
 * count (a voter's dart is none). The guard shows it: a stumble, a flinch or dripping, and
 * the "!" with the stern face.
 */
public class GuardHitTests
{
    private GameObject m_Guard;

    [SetUp]
    public void SetUp()
    {
        PlayerWeapons.Truce = false;
        m_Guard = new GameObject("GuardHitTests Guard");
    }

    [TearDown]
    public void TearDown()
    {
        PlayerWeapons.Truce = false;
        Object.DestroyImmediate(m_Guard);
    }

    [Test]
    public void AttackOnAGuard_IsAnArrest()
    {
        Assert.IsTrue(GuardHitRules.Arrests(false, true, true, false));
    }

    [Test]
    public void NotDuringTheTruce()
    {
        Assert.IsFalse(GuardHitRules.Arrests(true, true, true, false));
        Assert.IsFalse(PlayerWeapons.CountsAsAttack(true, true));
    }

    [Test]
    public void OnlyThePlayersAttacks_AVotersDartIsNone()
    {
        Assert.IsFalse(GuardHitRules.Arrests(false, false, true, false));
        Assert.IsFalse(PlayerWeapons.CountsAsAttack(false, false));
        Assert.IsTrue(PlayerWeapons.CountsAsAttack(false, true));
    }

    [Test]
    public void NotAfterTheElection_NorTwice()
    {
        Assert.IsFalse(GuardHitRules.Arrests(false, true, false, false), "the election is over");
        Assert.IsFalse(GuardHitRules.Arrests(false, true, true, true), "arrested already");
    }

    [Test]
    public void Blows_MakeHimStumble_ADartFlinch_TheWaterOnlyWets()
    {
        Assert.AreEqual(GuardHitRules.StaggerSeconds, GuardHitRules.StaggerFor(PlayerAttack.Punch));
        Assert.AreEqual(GuardHitRules.StaggerSeconds, GuardHitRules.StaggerFor(PlayerAttack.Hammer));
        Assert.AreEqual(GuardHitRules.FlinchSeconds, GuardHitRules.StaggerFor(PlayerAttack.Dart));
        Assert.AreEqual(0f, GuardHitRules.StaggerFor(PlayerAttack.Water));
        Assert.IsFalse(GuardHitRules.Staggers(PlayerAttack.Water));
        Assert.IsTrue(GuardHitRules.Staggers(PlayerAttack.Dart));
        Assert.Greater(GuardHitRules.AlarmSeconds, 1f, "the \"!\" stays long enough to be seen");
    }

    [Test]
    public void HitTarget_GivesTheGuardABody_TheWeaponsHit()
    {
        GuardHitTarget target = GuardHitTarget.Apply(m_Guard.transform, null);

        Assert.IsNotNull(target.Capsule);
        Assert.IsFalse(target.Capsule.isTrigger, "the sphere casts ignore triggers, darts need a solid body");
        Assert.That(target.Capsule.height, Is.InRange(1.2f, 2.5f));
        Assert.That(target.Capsule.radius, Is.InRange(0.15f, 0.45f));
        Assert.AreSame(target, GuardHitTarget.Apply(m_Guard.transform, null), "only once");
        Assert.AreEqual(1, m_Guard.GetComponents<CapsuleCollider>().Length);
        Assert.AreSame(target, PlayerWeapons.FindAttackTarget(target.Capsule));
    }

    [Test]
    public void EveryWeapon_ReachesTheGuard_NotDuringTheTruce()
    {
        int attacks = 0;
        PlayerAttack last = PlayerAttack.Water;
        GuardHitTarget target = GuardHitTarget.Apply(m_Guard.transform, (attack, eye) =>
        {
            attacks++;
            last = attack;
        });

        foreach (PlayerAttack attack in new[] { PlayerAttack.Punch, PlayerAttack.Hammer, PlayerAttack.Dart })
        {
            Assert.IsTrue(PlayerWeapons.AttackTarget(target.Capsule, attack, Vector3.zero, Vector3.up), attack.ToString());
            Assert.AreEqual(attack, last);
        }

        Assert.AreEqual(3, attacks);
        Assert.AreEqual(3, target.Hits);

        PlayerWeapons.Truce = true;
        Assert.IsFalse(PlayerWeapons.AttackTarget(target.Capsule, PlayerAttack.Hammer, Vector3.zero, Vector3.up));
        target.TakePlayerAttack(PlayerAttack.Punch, Vector3.zero, Vector3.up);
        Assert.AreEqual(3, attacks, "the truce: nothing reaches him");
    }

    [Test]
    public void SomethingElse_IsNoTarget()
    {
        var wall = new GameObject("GuardHitTests Wall").AddComponent<BoxCollider>();
        try
        {
            Assert.IsNull(PlayerWeapons.FindAttackTarget(wall));
            Assert.IsFalse(PlayerWeapons.AttackTarget(wall, PlayerAttack.Punch, Vector3.zero, Vector3.zero));
            Assert.IsNull(PlayerWeapons.FindAttackTarget(null));
        }
        finally
        {
            Object.DestroyImmediate(wall.gameObject);
        }
    }

    [Test]
    public void Alarm_ShowsAtOnce_WhicheverWayHeLooks()
    {
        GuardSight sight = m_Guard.AddComponent<GuardSight>();
        Assert.IsFalse(sight.IsAlarmed);
        sight.Alarm(GuardHitRules.AlarmSeconds);
        Assert.IsTrue(sight.IsAlarmed, "not watching, the player not in his view: the \"!\" all the same");
    }
}
