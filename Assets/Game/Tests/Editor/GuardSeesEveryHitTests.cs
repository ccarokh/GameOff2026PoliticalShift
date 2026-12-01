using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.Guard;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * A guard sees an attack whatever it does to the voter (#3658): squirting one who is wet
 * already, darting one who is nerfed already, a blow at one on the floor - the voter takes
 * no notice (HitReaction.Ignored), the guard does. Only a truce stops the report. A hit that
 * does nothing is quieter (GameNoise.RepeatHit); the water pistol is heard once per voter
 * and stream, but seen every frame.
 */
public class GuardSeesEveryHitTests
{
    private readonly List<(VoterNpc voter, HitReaction reaction)> m_Reports = new();
    private readonly List<float> m_Noises = new();
    private GameObject m_Voter;

    [SetUp]
    public void SetUp()
    {
        m_Reports.Clear();
        m_Noises.Clear();
        PlayerWeapons.Truce = false;
        PlayerWeapons.VoterAttacked += OnAttacked;
        GameNoise.Made += OnNoise;
        m_Voter = new GameObject("Voter");
    }

    [TearDown]
    public void TearDown()
    {
        PlayerWeapons.VoterAttacked -= OnAttacked;
        GameNoise.Made -= OnNoise;
        PlayerWeapons.Truce = false;
        Object.DestroyImmediate(m_Voter);
    }

    private void OnAttacked(VoterNpc voter, HitReaction reaction, Vector3 eye, PlayerAttack attack) => m_Reports.Add((voter, reaction));

    private void OnNoise(Vector3 point, float loudness) => m_Noises.Add(loudness);

    private VoterNpc Voter() => m_Voter.AddComponent<VoterNpc>();

    [Test]
    public void AHitTheVoterIgnores_IsReported_AndQuieter()
    {
        VoterNpc voter = Voter();
        PlayerWeapons.ReportAttack(voter, HitReaction.Ignored, Vector3.zero, PlayerAttack.Water);

        Assert.AreEqual(1, m_Reports.Count, "the guards hear of it");
        Assert.AreSame(voter, m_Reports[0].voter);
        Assert.AreEqual(HitReaction.Ignored, m_Reports[0].reaction, "as it was: the voter took no notice");
        CollectionAssert.AreEqual(new[] { GameNoise.RepeatHit }, m_Noises);
        Assert.Less(GameNoise.RepeatHit, GameNoise.Hit, "no cry, only the hit");
        Assert.Greater(GameNoise.RepeatHit, 0f, "but a noise all the same");
    }

    [TestCase(HitReaction.Soaked)]
    [TestCase(HitReaction.Nerfed)]
    [TestCase(HitReaction.KnockOut)]
    [TestCase(HitReaction.CarryOn)]
    public void AHitThatCounts_AsBefore(HitReaction reaction)
    {
        PlayerWeapons.ReportAttack(Voter(), reaction, Vector3.zero, PlayerAttack.Water);
        Assert.AreEqual(1, m_Reports.Count);
        CollectionAssert.AreEqual(new[] { GameNoise.Hit }, m_Noises);
    }

    [Test]
    public void Unheard_IsSeen_ButMakesNoNoise()
    {
        PlayerWeapons.ReportAttack(Voter(), HitReaction.Ignored, Vector3.zero, PlayerAttack.Water, false);
        Assert.AreEqual(1, m_Reports.Count);
        Assert.IsEmpty(m_Noises);
    }

    [Test]
    public void DuringATruce_NothingIsReported()
    {
        PlayerWeapons.Truce = true;
        PlayerWeapons.ReportAttack(Voter(), HitReaction.Ignored, Vector3.zero, PlayerAttack.Water);
        PlayerWeapons.ReportAttack(Voter(), HitReaction.Soaked, Vector3.zero, PlayerAttack.Water);
        Assert.IsEmpty(m_Reports);
        Assert.IsEmpty(m_Noises);

        Assert.IsFalse(PlayerWeapons.Reports(true, true));
        Assert.IsTrue(PlayerWeapons.Reports(true, false));
        Assert.IsFalse(PlayerWeapons.Reports(false, false), "no voter, no report");
    }

    [Test]
    public void NoiseOf_OnlyTheIgnoredHitIsQuieter()
    {
        foreach (HitReaction reaction in System.Enum.GetValues(typeof(HitReaction)))
        {
            Assert.AreEqual(reaction == HitReaction.Ignored ? GameNoise.RepeatHit : GameNoise.Hit, PlayerWeapons.NoiseOf(reaction), reaction.ToString());
        }
    }

    [Test]
    public void TheGuard_ChasesWhatHeSees_WhateverItDidToTheVoter()
    {
        Assert.IsTrue(GuardChaseRules.ChasesSeenAttack(true, false, true));
        Assert.IsFalse(GuardChaseRules.ChasesSeenAttack(true, false, false), "out of his view: nothing");
        Assert.IsFalse(GuardChaseRules.ChasesSeenAttack(false, false, true), "not watching (break, night)");
        Assert.IsFalse(GuardChaseRules.ChasesSeenAttack(true, true, true), "arrested already");
    }

    /// <summary>
    /// The voter no weapon can do more to - lying on the floor - gives Ignored by the voter's
    /// own rules (#3678: every weapon on the same scale); the report reaches the guards all the same.
    /// </summary>
    [Test]
    public void Down_StillIgnoredByTheVoter_ButReported()
    {
        var ignored = new[]
        {
            BonkRules.ReactionTo(VoterType.Normal, 0.5f, VoterState.KnockedOut, false),
            BonkRules.ForWeapon(BonkRules.ReactionTo(VoterType.Normal, 0.1f, VoterState.KnockedOut, false), PlayerAttack.Water),
            BonkRules.ForWeapon(BonkRules.ReactionTo(VoterType.Fearful, 1f, VoterState.KnockedOut, true), PlayerAttack.Dart),
        };

        VoterNpc voter = Voter();
        foreach (HitReaction reaction in ignored)
        {
            Assert.AreEqual(HitReaction.Ignored, reaction, "the voter takes no notice (unchanged)");
            PlayerWeapons.ReportAttack(voter, reaction, Vector3.zero, PlayerAttack.Water);
        }

        Assert.AreEqual(ignored.Length, m_Reports.Count, "every one of them reported - and the guard's rule has no say on the reaction");
    }
}
