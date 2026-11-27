using System.Linq;
using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.Cola;
using PoliticalShift.Counting;
using UnityEngine;

/**
 * #3571: the vending machine - a can costs 2, its effect is rolled anew from a pool of three
 * good and three bad ones (the colour only shifts the weights), it lasts a minute, a new can
 * replaces it instead of stacking, and the effects push the game the right way.
 */
public class ColaRulesTests
{
    private ColaSettings m_Settings;

    [SetUp]
    public void SetUp() => m_Settings = ColaSettings.CreateDefault();

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(m_Settings);

    [Test]
    public void Price_IsTwo_AndTooLittleMoneyLocks()
    {
        Assert.AreEqual(2, m_Settings.CanPrice);
        Assert.IsTrue(ColaRules.CanBuy(2, m_Settings.CanPrice));
        Assert.IsFalse(ColaRules.CanBuy(1, m_Settings.CanPrice));
    }

    [Test]
    public void Pool_ThreeGood_ThreeBad()
    {
        Assert.AreEqual(6, ColaRules.Pool.Length);
        Assert.AreEqual(3, ColaRules.Pool.Count(ColaRules.IsGood));
        Assert.IsFalse(ColaRules.Pool.Contains(ColaEffect.None));
    }

    [Test]
    public void Weights_BothColours_AreACoinToss()
    {
        Assert.AreEqual(0.5f, ColaRules.GoodShare(m_Settings.WeightsOf(ColaFlavor.Red)), 1e-5f);
        Assert.AreEqual(0.5f, ColaRules.GoodShare(m_Settings.WeightsOf(ColaFlavor.Blue)), 1e-5f);
    }

    [Test]
    public void Weights_RedLeansToTheBoost_BlueToTheCalm()
    {
        float[] red = m_Settings.WeightsOf(ColaFlavor.Red), blue = m_Settings.WeightsOf(ColaFlavor.Blue);
        int boost = System.Array.IndexOf(ColaRules.Pool, ColaEffect.SpeedBoost);
        int calm = System.Array.IndexOf(ColaRules.Pool, ColaEffect.Unnoticed);
        Assert.Greater(red[boost], blue[boost]);
        Assert.Greater(blue[calm], red[calm]);
    }

    [Test]
    public void Pick_FollowsTheWeights_EveryEffectPossible()
    {
        var counts = ColaRules.Pool.ToDictionary(e => e, _ => 0);
        float[] weights = m_Settings.WeightsOf(ColaFlavor.Red);
        const int n = 1200;
        for (int i = 0; i < n; i++)
        {
            counts[ColaRules.Pick(weights, (i + 0.5f) / n)]++;
        }

        float total = weights.Sum();
        for (int i = 0; i < ColaRules.Pool.Length; i++)
        {
            Assert.AreEqual(weights[i] / total, counts[ColaRules.Pool[i]] / (float)n, 0.01f, ColaRules.Pool[i].ToString());
        }
    }

    [Test]
    public void Pick_Edges()
    {
        float[] weights = { 0f, 1f, 0f, 0f, 0f, 1f };
        Assert.AreEqual(ColaEffect.Unnoticed, ColaRules.Pick(weights, 0f));
        Assert.AreEqual(ColaEffect.Spiked, ColaRules.Pick(weights, 1f));
        Assert.AreEqual(ColaEffect.SpeedBoost, ColaRules.Pick(new float[6], 0f), "no weights: the pool, evenly");
        Assert.AreEqual(ColaEffect.Spiked, ColaRules.Pick(null, 0.999f));
    }

    [Test]
    public void State_LastsItsDuration_ThenWearsOff()
    {
        var state = new ColaState();
        state.Drink(ColaEffect.SpeedBoost, 60f);
        Assert.IsTrue(state.IsActive);
        state.Tick(59f);
        Assert.AreEqual(ColaEffect.SpeedBoost, state.Effect);
        state.Tick(1.5f);
        Assert.IsFalse(state.IsActive);
        Assert.AreEqual(ColaEffect.None, state.Effect);
    }

    [Test]
    public void State_NotStackable_ANewCanReplaces_NeverLongerThanItsDuration()
    {
        var state = new ColaState();
        int changes = 0;
        state.Changed += () => changes++;
        state.Drink(ColaEffect.Unnoticed, 60f);
        state.Tick(20f);
        state.Drink(ColaEffect.Unnoticed, 60f);
        Assert.AreEqual(60f, state.Remaining, 1e-4f, "back to its duration, not 100");
        state.Drink(ColaEffect.Hiccups, 60f);
        Assert.AreEqual(ColaEffect.Hiccups, state.Effect, "the new effect replaces the old one");
        Assert.AreEqual(3, changes);
    }

    [Test]
    public void Duration_OneMinute_OverridablePerEffect()
    {
        foreach (ColaEffect effect in ColaRules.Pool)
        {
            Assert.AreEqual(60f, m_Settings.SecondsOf(effect), effect.ToString());
        }
    }

    [Test]
    public void Effects_PushTheRightWay()
    {
        Assert.Greater(m_Settings.MoveSpeedOf(ColaEffect.SpeedBoost), 1f);
        Assert.Less(m_Settings.CooldownOf(ColaEffect.SpeedBoost), 1f);
        Assert.Less(m_Settings.GuardViewOf(ColaEffect.Unnoticed), 1f);
        Assert.Less(m_Settings.SuspicionOf(ColaEffect.Unnoticed), 1f);
        Assert.Less(m_Settings.ClockOf(ColaEffect.SlowMotion), 1f);
        Assert.Greater(m_Settings.GuardViewOf(ColaEffect.Hiccups), 1f);
        Assert.Greater(m_Settings.SuspicionOf(ColaEffect.Hiccups), 1f);
        Assert.Less(m_Settings.MoveSpeedOf(ColaEffect.SugarCrash), 1f);
        Assert.Greater(m_Settings.SpikedSway, 0f);
        Assert.Greater(m_Settings.SpikedScramble, 0f);
        foreach (ColaEffect effect in new[] { ColaEffect.None, ColaEffect.Spiked })
        {
            Assert.AreEqual(1f, m_Settings.MoveSpeedOf(effect));
            Assert.AreEqual(1f, m_Settings.GuardViewOf(effect));
            Assert.AreEqual(1f, m_Settings.SuspicionOf(effect));
            Assert.AreEqual(1f, m_Settings.ClockOf(effect));
        }
    }

    [Test]
    public void Suspicion_OnlyTheSlopeChanges_NothingIsTakenAway()
    {
        Assert.AreEqual(5, SuspicionState.Scaled(10, 0.5f));
        Assert.AreEqual(15, SuspicionState.Scaled(10, 1.5f));
        Assert.AreEqual(1, SuspicionState.Scaled(1, 0.5f), "a rise stays a rise");
        Assert.AreEqual(0, SuspicionState.Scaled(0, 1.5f));
        Assert.AreEqual(35, SuspicionState.Scaled(35, 1f));
    }

    [Test]
    public void Scramble_KeepsLengthLettersAndEnds()
    {
        const string text = "VOTE BLUE JOEY, NOT RED DONALD";
        string mixed = ColaRules.Scramble(text, 1f, 42);
        Assert.AreEqual(text.Length, mixed.Length);
        Assert.AreNotEqual(text, mixed);
        string[] a = text.Split(' '), b = mixed.Split(' ');
        for (int i = 0; i < a.Length; i++)
        {
            Assert.AreEqual(new string(a[i].OrderBy(c => c).ToArray()), new string(b[i].OrderBy(c => c).ToArray()), "same letters");
            Assert.AreEqual(a[i][0], b[i][0], "first letter stays");
            Assert.AreEqual(a[i][a[i].Length - 1], b[i][b[i].Length - 1], "last character stays");
        }

        Assert.AreEqual(mixed, ColaRules.Scramble(text, 1f, 42), "the same every time it is printed");
        Assert.AreEqual(text, ColaRules.Scramble(text, 0f, 42));
        Assert.AreEqual("RED", ColaRules.Scramble("RED", 1f, 42), "short words stay");
    }

    [Test]
    public void Hud_TimeLeft_AndKeys()
    {
        Assert.AreEqual("1:00", ColaHud.TimeLeft(60f));
        Assert.AreEqual("0:42", ColaHud.TimeLeft(41.2f));
        Assert.AreEqual("0:00", ColaHud.TimeLeft(-1f));
        Assert.AreEqual("cola_effect_slowmotion", ColaHud.EffectKey(ColaEffect.SlowMotion));
        Assert.AreEqual("cola_red", ColaHud.FlavorKey(ColaFlavor.Red));
    }

    [Test]
    public void Sway_StaysWithinItsDegrees_AndTheHiccupDipsAndComesBack()
    {
        for (float t = 0f; t < 30f; t += 0.1f)
        {
            Vector3 sway = ColaSwayRules.Sway(t, 3f);
            Assert.LessOrEqual(Mathf.Abs(sway.z), 3f + 1e-4f);
            Assert.LessOrEqual(Mathf.Abs(sway.y), 3f + 1e-4f);
        }

        Assert.AreEqual(Vector3.zero, ColaSwayRules.Sway(5f, 0f));
        Assert.Greater(ColaSwayRules.Jolt(0.17f), 1f);
        Assert.AreEqual(0f, ColaSwayRules.Jolt(1f));
    }

    [Test]
    public void Dispenser_PressDropTakeDrink_InThatOrder()
    {
        var dispenser = new ColaDispenser();
        Assert.IsTrue(dispenser.CanPress(2, 2));
        Assert.IsFalse(dispenser.Take(), "no can to take before buying one");
        Assert.IsTrue(dispenser.Press(ColaFlavor.Blue));
        Assert.AreEqual(ColaPhase.Dropping, dispenser.Phase);
        Assert.IsFalse(dispenser.CanTake, "still falling");
        Assert.IsTrue(dispenser.Landed());
        Assert.AreEqual(ColaPhase.InTray, dispenser.Phase);
        Assert.IsTrue(dispenser.CanTake);
        Assert.IsTrue(dispenser.Take());
        Assert.AreEqual(ColaPhase.Drinking, dispenser.Phase);
        Assert.AreEqual(ColaFlavor.Blue, dispenser.Flavor);
        Assert.IsFalse(dispenser.Take(), "taken once");
        Assert.IsTrue(dispenser.Drunk());
        Assert.AreEqual(ColaPhase.Ready, dispenser.Phase);
    }

    [Test]
    public void Dispenser_ACanInTheTray_LocksBothButtons()
    {
        var dispenser = new ColaDispenser();
        dispenser.Press(ColaFlavor.Red);
        Assert.IsFalse(dispenser.CanPress(10, 2), "nothing more while one drops");
        Assert.AreEqual(ColaLock.None, dispenser.LockOf(10, 2), "a moment's wait, no hint");
        dispenser.Landed();
        Assert.IsFalse(dispenser.CanPress(10, 2));
        Assert.IsFalse(dispenser.Press(ColaFlavor.Blue));
        Assert.AreEqual(ColaLock.CanInTray, dispenser.LockOf(10, 2));
        Assert.AreEqual(ColaLock.CanInTray, dispenser.LockOf(0, 2), "the can in the tray comes first");
        Assert.AreEqual(ColaMachineRules.TakeFirstKey, ColaMachineRules.LockKey(ColaLock.CanInTray));
        dispenser.Take();
        dispenser.Drunk();
        Assert.IsTrue(dispenser.CanPress(10, 2), "free again after drinking");
    }

    [Test]
    public void Dispenser_TooPoor_IsTheLock_WhenNothingIsOnItsWay()
    {
        var dispenser = new ColaDispenser();
        Assert.IsFalse(dispenser.CanPress(1, 2));
        Assert.AreEqual(ColaLock.TooPoor, dispenser.LockOf(1, 2));
        Assert.AreEqual(ColaMachineRules.TooPoorKey, ColaMachineRules.LockKey(ColaLock.TooPoor));
        Assert.IsNull(ColaMachineRules.LockKey(ColaLock.None));
        Assert.AreEqual(ColaLock.None, dispenser.LockOf(2, 2));
    }

    [Test]
    public void ClockTempo_FactorsMultiply()
    {
        Assert.AreEqual(1f, ClockTempo.Product(new float[0]));
        Assert.AreEqual(0.5f * 4f, ClockTempo.Product(new[] { 0.5f, 4f }), 1e-5f, "slow motion during a time-lapse");
        Assert.AreEqual(0f, ClockTempo.Product(new[] { -1f }));
    }
}
