namespace PoliticalShift.GuardRoom
{
    /// <summary>What taking an egg out of the carton comes to (#3660).</summary>
    public enum EggTake
    {
        /// <summary>One goes into the pocket.</summary>
        Ok,

        /// <summary>The carton is empty - or there is none yet.</summary>
        NoneLeft,

        /// <summary>The pocket holds one already: one at a time.</summary>
        PocketFull,
    }

    /// <summary>
    /// The eggs for the microwave (#3660). Bought at the upgrade computer they are delivered in a
    /// carton onto the pallet by the roller door in the management office - the carton is the
    /// eggs owned (UpgradeEffects.Eggs). The player takes them out one by one: the pocket holds
    /// one egg at most, and it stays there - drawing a weapon, in a booth, at the counting table -
    /// until the microwave takes it. Pure C#: tested in EggDeliveryTests.
    /// </summary>
    public static class EggRules
    {
        /// <summary>Eggs the pocket holds at most.</summary>
        public const int PocketSize = 1;

        /// <summary>Eggs the carton shows at most - a box of a dozen; more are there all the same.</summary>
        public const int CartonSlots = 12;

        /// <summary>Whether one can be taken out of a carton of <paramref name="carton"/>, and why not.</summary>
        public static EggTake CanTake(int carton, bool inPocket)
        {
            if (inPocket)
            {
                return EggTake.PocketFull;
            }

            return carton > 0 ? EggTake.Ok : EggTake.NoneLeft;
        }

        /// <summary>Whether the carton stands on the pallet: as long as there are eggs in it.</summary>
        public static bool CartonShown(int carton) => carton > 0;

        /// <summary>How many eggs lie in the carton for the eye.</summary>
        public static int EggsShown(int carton) => carton < 0 ? 0 : carton > CartonSlots ? CartonSlots : carton;

        /// <summary>
        /// Whether the microwave tells the player to fetch one: no egg in the pocket, but some in
        /// the carton. Without eggs bought it says nothing - it is only a microwave then.
        /// </summary>
        public static bool AsksForEgg(bool inPocket, int carton) => !inPocket && carton > 0;
    }

    /// <summary>
    /// The egg in the player's pocket (#3660): one or none. One instance for the session like the
    /// ballots in the pockets (GameManager.Egg); kept from day to day and in the savegame, back to
    /// the day's start on a restarted day, none with a new campaign.
    /// </summary>
    public sealed class EggPocket
    {
        /// <summary>An egg is in the pocket.</summary>
        public bool HasEgg { get; private set; }

        /// <summary>Puts the pocket as it was (a savegame, a restarted day).</summary>
        public void Restore(bool hasEgg) => HasEgg = hasEgg;

        /// <summary>Nothing in it - a new campaign.</summary>
        public void Reset() => HasEgg = false;

        /// <summary>Takes one out of the carton into the pocket (one unit of the eggs owned): false if not (EggRules.CanTake).</summary>
        public bool TryTake(PoliticalShift.Shop.ShopState shop)
        {
            int carton = PoliticalShift.Shop.UpgradeEffects.Eggs(shop);
            if (EggRules.CanTake(carton, HasEgg) != EggTake.Ok || !PoliticalShift.Shop.UpgradeEffects.TryUseEgg(shop))
            {
                return false;
            }

            HasEgg = true;
            return true;
        }

        /// <summary>The microwave takes the egg out of the pocket: false if there is none.</summary>
        public bool TryUse()
        {
            if (!HasEgg)
            {
                return false;
            }

            HasEgg = false;
            return true;
        }
    }
}
