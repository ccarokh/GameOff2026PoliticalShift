using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Tools;
using PoliticalShift.Voters;
using UnityEditor.Localization;
using UnityEngine;

/**
 * Caught by a guard, the player loses the weapon he attacked with for the rest of the day
 * (#3677): the hammer, the water pistol or the dart blaster - never the fists. The others
 * stay; the next day (and the same day played again) all are back.
 */
public class ConfiscatedWeaponsTests
{
    private static readonly PlayerAttack[] Weapons = { PlayerAttack.Hammer, PlayerAttack.Water, PlayerAttack.Dart };

    [Test]
    public void TheFists_CannotBeTaken_EveryOtherWeaponCan()
    {
        Assert.IsFalse(ConfiscatedWeapons.CanTake(PlayerAttack.Punch));
        foreach (PlayerAttack weapon in Weapons)
        {
            Assert.IsTrue(ConfiscatedWeapons.CanTake(weapon), weapon.ToString());
        }

        var taken = new ConfiscatedWeapons();
        Assert.IsFalse(taken.Take(PlayerAttack.Punch));
        Assert.IsFalse(taken.Take(null), "no attack, nothing to take");
        Assert.AreEqual(0, taken.Count);
        Assert.IsFalse(taken.IsTaken(PlayerAttack.Punch));
    }

    [TestCase(PlayerAttack.Hammer)]
    [TestCase(PlayerAttack.Water)]
    [TestCase(PlayerAttack.Dart)]
    public void Caught_ExactlyThatWeaponIsGone_TheOthersStay(PlayerAttack weapon)
    {
        var taken = new ConfiscatedWeapons();
        var events = new List<PlayerAttack>();
        taken.Taken += events.Add;

        Assert.IsTrue(taken.Take(weapon));
        Assert.IsTrue(taken.IsTaken(weapon));
        foreach (PlayerAttack other in Weapons)
        {
            if (other != weapon)
            {
                Assert.IsFalse(taken.IsTaken(other), $"{other} stays");
            }
        }

        Assert.AreEqual(1, taken.Count);
        CollectionAssert.AreEqual(new[] { weapon }, events);

        // Caught again for the same weapon (it can't be: it is gone) - nothing new.
        Assert.IsFalse(taken.Take(weapon));
        Assert.AreEqual(1, events.Count);
    }

    [Test]
    public void TheNextDay_EverythingIsBack()
    {
        var taken = new ConfiscatedWeapons();
        taken.Take(PlayerAttack.Hammer);
        taken.Take(PlayerAttack.Water);
        Assert.AreEqual(2, taken.Count, "caught twice in a day: two weapons gone");

        taken.Reset(); // GameManager, with every level: a new day, the day again, a loaded campaign
        Assert.AreEqual(0, taken.Count);
        foreach (PlayerAttack weapon in Weapons)
        {
            Assert.IsFalse(taken.IsTaken(weapon));
        }

        Assert.IsFalse(taken.TryTakeNews(out _), "no old news on a new day");
        Assert.IsTrue(taken.Take(PlayerAttack.Hammer), "and can be taken again");
    }

    [Test]
    public void TheNews_IsToldOnce()
    {
        var taken = new ConfiscatedWeapons();
        Assert.IsFalse(taken.TryTakeNews(out _));
        taken.Take(PlayerAttack.Dart);
        Assert.IsTrue(taken.TryTakeNews(out PlayerAttack weapon));
        Assert.AreEqual(PlayerAttack.Dart, weapon);
        Assert.IsFalse(taken.TryTakeNews(out _), "once");
    }

    [Test]
    public void Slots_AndNews_OfEveryWeapon()
    {
        Assert.AreEqual(PlayerTools.BatSlot, ConfiscatedWeapons.SlotOf(PlayerAttack.Hammer));
        Assert.AreEqual(PlayerTools.WaterGunSlot, ConfiscatedWeapons.SlotOf(PlayerAttack.Water));
        Assert.AreEqual(PlayerTools.DartBlasterSlot, ConfiscatedWeapons.SlotOf(PlayerAttack.Dart));
        Assert.AreEqual(-1, ConfiscatedWeapons.SlotOf(PlayerAttack.Punch));
        Assert.IsNull(ConfiscatedWeapons.NewsKey(PlayerAttack.Punch));

        var keys = new HashSet<string>();
        foreach (PlayerAttack weapon in Weapons)
        {
            Assert.IsTrue(keys.Add(ConfiscatedWeapons.NewsKey(weapon)), weapon.ToString());
        }
    }

    /// <summary>The news is in the Hud table in English and German (HudLocalization).</summary>
    [Test]
    public void TheNews_InEnglishAndGerman()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection("Hud");
        Assert.IsNotNull(collection);
        foreach (PlayerAttack weapon in Weapons)
        {
            string key = ConfiscatedWeapons.NewsKey(weapon);
            foreach (var table in collection.StringTables)
            {
                var entry = table.GetEntry(key);
                Assert.IsNotNull(entry, $"{key} in {table.LocaleIdentifier.Code}");
                StringAssert.Contains(table.LocaleIdentifier.Code.StartsWith("de") ? "morgen" : "tomorrow", entry.Value);
            }
        }
    }

    /// <summary>The weapon in hand is taken: hands empty at once, the fists as soon as the slots can switch again.</summary>
    [Test]
    public void TheWeaponInHand_TheFistsComeNext()
    {
        var slots = new ToolSlots<string>(PlayerTools.SlotCount);
        slots.Put(PlayerTools.FistsSlot, "fists");
        slots.Put(PlayerTools.BatSlot, "hammer");
        slots.Put(PlayerTools.WaterGunSlot, "water");
        Assert.IsTrue(slots.Press(PlayerTools.BatSlot));

        // Tasered he goes down and puts it away (PlayerHealth) - it still counts as in hand.
        Assert.IsTrue(ConfiscatedWeapons.WasInHand(PlayerAttack.Hammer, slots.Active, slots.LastUsed), "in hand");
        slots.PutAway();
        bool inHand = ConfiscatedWeapons.WasInHand(PlayerAttack.Hammer, slots.Active, slots.LastUsed);
        Assert.IsTrue(inHand, "put away going down: the one used last");
        Assert.IsFalse(ConfiscatedWeapons.WasInHand(PlayerAttack.Water, slots.Active, slots.LastUsed), "another weapon");
        Assert.IsFalse(ConfiscatedWeapons.WasInHand(PlayerAttack.Hammer, PlayerTools.FistsSlot, PlayerTools.BatSlot), "the fists in hand");
        Assert.IsFalse(ConfiscatedWeapons.WasInHand(PlayerAttack.Punch, PlayerTools.FistsSlot, PlayerTools.FistsSlot), "the fists are never taken");

        // What PlayerTools does when the hammer is taken: out of its slot.
        slots.Put(PlayerTools.BatSlot, null);
        Assert.AreEqual(ToolSlots<string>.NoSlot, slots.Active, "out of the hands");
        Assert.IsNull(slots[PlayerTools.BatSlot]);
        Assert.AreEqual("water", slots[PlayerTools.WaterGunSlot], "the water pistol stays");

        // Tasered he can't switch; standing up again, the fists.
        Assert.IsFalse(ConfiscatedWeapons.TakesFists(inHand, true, true));
        Assert.IsTrue(ConfiscatedWeapons.TakesFists(inHand, true, false));
        Assert.IsTrue(slots.Press(PlayerTools.FistsSlot));
        Assert.AreEqual("fists", slots.ActiveTool);

        Assert.IsFalse(ConfiscatedWeapons.TakesFists(false, true, false), "another weapon taken: the hands stay as they are");
        Assert.IsFalse(ConfiscatedWeapons.TakesFists(true, false, false), "something in hand already");

        Assert.IsFalse(slots.Press(PlayerTools.BatSlot) && slots.ActiveTool == "hammer", "the empty slot gives nothing");
    }

    [Test]
    public void TheReport_CarriesTheWeapon()
    {
        var voter = new GameObject("Voter").AddComponent<VoterNpc>();
        var seen = new List<PlayerAttack>();
        void OnAttacked(VoterNpc v, HitReaction r, Vector3 eye, PlayerAttack attack) => seen.Add(attack);
        PlayerWeapons.Truce = false;
        PlayerWeapons.VoterAttacked += OnAttacked;
        try
        {
            foreach (PlayerAttack attack in new[] { PlayerAttack.Punch, PlayerAttack.Hammer, PlayerAttack.Water, PlayerAttack.Dart })
            {
                PlayerWeapons.ReportAttack(voter, HitReaction.CarryOn, Vector3.zero, attack, false);
            }
        }
        finally
        {
            PlayerWeapons.VoterAttacked -= OnAttacked;
            Object.DestroyImmediate(voter.gameObject);
        }

        CollectionAssert.AreEqual(new[] { PlayerAttack.Punch, PlayerAttack.Hammer, PlayerAttack.Water, PlayerAttack.Dart }, seen);
    }
}
