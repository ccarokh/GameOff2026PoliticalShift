using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Shop
{
    /**
     * What the items bought at the upgrade computer do, read from the shop (ShopState):
     * every owned item adds its effect (ShopItem.Effect) with its value. The systems ask
     * here instead of looking for certain items - a second item with the same effect
     * just works:
     *
     * - MoveSpeed: the bonuses add up (two +15 % items = +30 %)
     * - CostumeCount, BoothTime, BallotStack, StreakMax: the highest value wins, never below
     *   the base value
     * - GuardBreaks: the highest factor wins, never below 1 - how much more often the
     *   supervisor takes a break (nothing bought = today's patrol)
     * - Pockets, Printer: the highest value wins (pocket size, printer level, #3631)
     * - VotingStamp, AutoFold, Bat, WaterGun, DartBlaster: owned or not
     *
     * Plain C#, so the rules can be tested in EditMode.
     */
    public static class UpgradeEffects
    {
        /// <summary>
        /// The numbers the description of item shows, for its {0} / {1} placeholders - taken
        /// from the item's effect value and the base values of the game, so a text never
        /// says something else than the balancing data:
        /// MoveSpeed {0} = bonus in percent; CostumeCount and BoothTime {0} = new value,
        /// {1} = base value; BallotStack {0} = number of ballots;
        /// StreakMax {0} = the new cap (2.5 ...); GuardBreaks {0} = how many percent more
        /// breaks the supervisor takes (factor 1.5 = 50); Pockets {0} = the new pocket size,
        /// {1} = the base one; Printer {0} = sheets per game hour, {1} = what the tray holds (#3631).
        /// </summary>
        public static object[] DescriptionValues(ShopItem item, int baseCostumeCount, float baseBoothSeconds)
        {
            return DescriptionValues(item, baseCostumeCount, baseBoothSeconds, Printing.PrinterRules.DefaultPocket, Printing.PrinterRules.DefaultLevels());
        }

        /// <summary>As above, with the printer's balancing values (GameSettings) for its {0} / {1}.</summary>
        public static object[] DescriptionValues(ShopItem item, int baseCostumeCount, float baseBoothSeconds,
            int basePocket, IReadOnlyList<Printing.PrinterLevel> printerLevels)
        {
            if (item == null)
            {
                return System.Array.Empty<object>();
            }

            float value = item.EffectValue;
            return item.EffectId switch
            {
                ShopEffect.MoveSpeed => new object[] { Mathf.RoundToInt(value * 100f) },
                ShopEffect.CostumeCount => new object[] { Mathf.RoundToInt(value), baseCostumeCount },
                ShopEffect.BoothTime => new object[] { Mathf.RoundToInt(value), Mathf.RoundToInt(baseBoothSeconds) },
                ShopEffect.Pockets => new object[] { Mathf.RoundToInt(value), basePocket },
                ShopEffect.BallotStack => new object[] { Mathf.RoundToInt(value) },
                ShopEffect.StreakMax => new object[] { value },
                ShopEffect.GuardBreaks => new object[] { Mathf.RoundToInt((Mathf.Max(1f, value) - 1f) * 100f) },
                ShopEffect.Printer => PrinterValues(Printing.PrinterRules.Level(printerLevels, Mathf.RoundToInt(value))),
                ShopEffect.Rebooking => new object[] { Mathf.RoundToInt(value) },
                ShopEffect.BoughtHelperLevel => new object[] { Mathf.RoundToInt(value) },
                // {0} how many complices, {1} the votes a day they bring at most (#3504).
                ShopEffect.Accomplices => new object[]
                {
                    Mathf.RoundToInt(value),
                    Automation.AccompliceRules.MaxVotes(Mathf.RoundToInt(value), Automation.AccompliceRules.DefaultCostumes),
                },
                // {0} extra booth visits each, {1} what two complices then bring at most.
                ShopEffect.AccompliceCostumes => new object[]
                {
                    Mathf.RoundToInt(value),
                    Automation.AccompliceRules.MaxVotes(Automation.AccompliceRules.MaxCount,
                        Automation.AccompliceRules.Costumes(Automation.AccompliceRules.DefaultCostumes, Mathf.RoundToInt(value))),
                },
                // The eraser's level says nothing on its own - its text names what it does.
                ShopEffect.Eraser => new object[] { Mathf.RoundToInt((BigEraserRadius - 1f) * 100f), Mathf.RoundToInt((PremiumEraserSpeed - 1f) * 100f) },
                _ => System.Array.Empty<object>(),
            };
        }

        /// <summary>{0} sheets per hour (one decimal only when it has one), {1} what the tray holds.</summary>
        private static object[] PrinterValues(Printing.PrinterLevel level)
        {
            float perHour = level.SheetsPerHour;
            object rate = Mathf.Approximately(perHour, Mathf.Round(perHour)) ? Mathf.RoundToInt(perHour) : (object)perHour;
            return new[] { rate, level.TrayCapacity };
        }

        /// <summary>At least one item with effect is owned.</summary>
        public static bool Has(ShopState shop, string effect)
        {
            foreach (KeyValuePair<ShopItem, int> pair in Owned(shop))
            {
                if (pair.Key.EffectId == effect)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Factor for the player's walking and sprinting speed: 1 + all MoveSpeed bonuses.</summary>
        public static float MoveSpeedMultiplier(ShopState shop)
        {
            return Mathf.Max(0f, 1f + Sum(shop, ShopEffect.MoveSpeed));
        }

        /// <summary>Costumes per election: the base count, or more with a CostumeCount item.</summary>
        public static int CostumeCount(ShopState shop, int baseCount)
        {
            return Mathf.Max(baseCount, Mathf.RoundToInt(Highest(shop, ShopEffect.CostumeCount)));
        }

        /// <summary>Seconds in the booth until the poll worker checks it: the base time, or more with a BoothTime item.</summary>
        public static float BoothSeconds(ShopState shop, float baseSeconds)
        {
            return Mathf.Max(baseSeconds, Highest(shop, ShopEffect.BoothTime));
        }

        /// <summary>
        /// How many ready-made ballots the player can carry (#3631): the base size, or more with
        /// Deep Pockets - the biggest one owned wins, they do not add up.
        /// </summary>
        public static int PocketSize(ShopState shop, int baseSize)
        {
            return Mathf.Max(Mathf.Max(0, baseSize), Mathf.RoundToInt(Highest(shop, ShopEffect.Pockets)));
        }

        /// <summary>The ballot printer's level (#3631): 0 none, 1 or 2 - the highest owned wins, a second item upgrades the same machine.</summary>
        public static int PrinterLevel(ShopState shop)
        {
            return Mathf.Max(0, Mathf.RoundToInt(Highest(shop, ShopEffect.Printer)));
        }

        /// <summary>Ballots one booth visit hands out: the base number, or more with a BallotStack item.</summary>
        public static int BallotStack(ShopState shop, int baseCount)
        {
            return Mathf.Max(baseCount, Mathf.RoundToInt(Highest(shop, ShopEffect.BallotStack)));
        }

        /// <summary>Highest streak multiplier in the booth: the base cap, or more with a StreakMax item.</summary>
        public static float StreakMax(ShopState shop, float baseMax)
        {
            return Mathf.Max(baseMax, Highest(shop, ShopEffect.StreakMax));
        }

        /// <summary>
        /// How much more often the election supervisor takes a break: 1 without a GuardBreaks
        /// item, else its factor - the highest one wins, never below 1. His breaks stay as
        /// short as they are, only his spells at the check-in post are divided by this
        /// (GuardDaySettings' phase rules).
        /// </summary>
        public static float GuardBreakFactor(ShopState shop)
        {
            return Mathf.Max(1f, Highest(shop, ShopEffect.GuardBreaks));
        }

        #region Counting night (#3543)

        /// <summary>
        /// The sorter's level at the counting table: 0 none, 1 files what is already a vote for
        /// the player, 2 the opponent's ballots too. Invalid and blank ones are never filed at
        /// any level - the sorter takes away what is decided, not what is still worth something.
        /// </summary>
        public static int SortLevel(ShopState shop)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Highest(shop, ShopEffect.AutoSort)), 0, 2);
        }

        /// <summary>
        /// The eraser's level: 0 the clumsy starting one, 1 the big one, 2 the premium one.
        /// Use <see cref="EraserRadiusFactor"/> and <see cref="EraserSpeedFactor"/> for what it does.
        /// </summary>
        public static int EraserLevel(ShopState shop)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Highest(shop, ShopEffect.Eraser)), 0, 2);
        }

        /// <summary>How much wider the eraser rubs than the starting one (level 1 and 2 are the same here).</summary>
        public static float EraserRadiusFactor(ShopState shop)
        {
            return EraserLevel(shop) >= 1 ? BigEraserRadius : 1f;
        }

        /// <summary>How much faster it may be moved before it smears - only the premium one raises this.</summary>
        public static float EraserSpeedFactor(ShopState shop)
        {
            return EraserLevel(shop) >= 2 ? PremiumEraserSpeed : 1f;
        }

        /// <summary>
        /// How far the poll worker on the payroll goes: 0 nobody, 1 he marks opponent ballots
        /// invalid, 2 he counts them as the player's (#3505). The highest level owned wins -
        /// buying the second item raises the same man, it does not hire another one.
        /// </summary>
        public static int BoughtHelperLevel(ShopState shop)
        {
            return Mathf.Max(0, Mathf.RoundToInt(Highest(shop, ShopEffect.BoughtHelperLevel)));
        }

        /// <summary>Postal votes that can be rebooked at the terminal per night (0 = no access).</summary>
        public static int Rebookings(ShopState shop)
        {
            return Mathf.Max(0, Mathf.RoundToInt(Highest(shop, ShopEffect.Rebooking)));
        }

        #endregion

        #region The player's complices (#3504)

        /// <summary>
        /// How many complices vote for the player by themselves: 0 none, 1 or 2 with the shop's
        /// two levels. The highest level owned wins - the second item is another person, not a
        /// doubling of the first.
        /// </summary>
        public static int Accomplices(ShopState shop)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Highest(shop, ShopEffect.Accomplices)), 0, Automation.AccompliceRules.MaxCount);
        }

        /// <summary>Spare costumes every complice gets on top of the one he starts with.</summary>
        public static int AccompliceCostumes(ShopState shop)
        {
            return Mathf.Max(0, Mathf.RoundToInt(Highest(shop, ShopEffect.AccompliceCostumes)));
        }

        #endregion

        #region Counting night values

        /// <summary>The big eraser rubs this much wider than the starting one.</summary>
        public const float BigEraserRadius = 1.7f;

        /// <summary>The premium eraser may be moved this much faster before it smears.</summary>
        public const float PremiumEraserSpeed = 1.5f;

        #endregion

        /// <summary>Eggs for the microwave left (#3567): the units of every egg item owned.</summary>
        public static int Eggs(ShopState shop)
        {
            int eggs = 0;
            foreach (KeyValuePair<ShopItem, int> pair in Owned(shop))
            {
                if (pair.Key.EffectId == ShopEffect.Eggs)
                {
                    eggs += pair.Value;
                }
            }

            return eggs;
        }

        /// <summary>Uses up one egg (#3567); false if there is none.</summary>
        public static bool TryUseEgg(ShopState shop)
        {
            if (shop == null)
            {
                return false;
            }

            ShopItem eggs = null;
            foreach (KeyValuePair<ShopItem, int> pair in Owned(shop))
            {
                if (pair.Key.EffectId == ShopEffect.Eggs && pair.Value > 0)
                {
                    eggs = pair.Key;
                    break;
                }
            }

            return eggs != null && shop.TryConsume(eggs);
        }

        private static float Sum(ShopState shop, string effect)
        {
            float sum = 0f;
            foreach (KeyValuePair<ShopItem, int> pair in Owned(shop))
            {
                if (pair.Key.EffectId == effect)
                {
                    sum += pair.Key.EffectValue * Mathf.Max(1, pair.Value);
                }
            }

            return sum;
        }

        private static float Highest(ShopState shop, string effect)
        {
            float highest = float.MinValue;
            foreach (KeyValuePair<ShopItem, int> pair in Owned(shop))
            {
                if (pair.Key.EffectId == effect)
                {
                    highest = Mathf.Max(highest, pair.Key.EffectValue);
                }
            }

            return highest;
        }

        private static IEnumerable<KeyValuePair<ShopItem, int>> Owned(ShopState shop)
        {
            if (shop == null)
            {
                yield break;
            }

            foreach (KeyValuePair<ShopItem, int> pair in shop.Owned)
            {
                if (pair.Key != null && pair.Value > 0)
                {
                    yield return pair;
                }
            }
        }
    }
}
