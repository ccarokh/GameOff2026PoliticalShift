using UnityEngine;
using UnityEngine.Localization;

namespace PoliticalShift.Shop
{
    /// <summary>The tab of the upgrade computer an item is listed under.</summary>
    public enum ShopCategory
    {
        /// <summary>Equipment for the player - takes effect at once.</summary>
        Upgrade,

        /// <summary>Tools for the tool slots (the hammer, the water pistol, the dart blaster).</summary>
        Weapon,

        /// <summary>Hired helpers (later).</summary>
        Employee,

        /// <summary>Things that lure a guard away for a while (#3567): the eggs for the microwave, more later.</summary>
        Distraction,
    }

    /// <summary>
    /// The ids of what owning an item does (#3560). Every id has one ShopEffectDefinition asset
    /// (Assets/Config/Shop/Effects) that an item points to; the game asks for the id through
    /// UpgradeEffects, and the value of the item (ShopItem.EffectValue) says how much.
    /// A new effect = a new id here and its asset. Items keep a reference and the assets keep
    /// the id as text - no number that two branches could hand out twice.
    /// </summary>
    public static class ShopEffect
    {
        /// <summary>Walking and sprinting faster: value = bonus (0.15 = +15 %).</summary>
        public const string MoveSpeed = "MoveSpeed";

        /// <summary>Costumes per election: value = the new number of costumes.</summary>
        public const string CostumeCount = "CostumeCount";

        /// <summary>A click on a circle of the ballot stamps the cross - no drawing.</summary>
        public const string VotingStamp = "VotingStamp";

        /// <summary>A ballot folds itself as soon as it is marked - no dragging.</summary>
        public const string AutoFold = "AutoFold";

        /// <summary>Time in the booth until the poll worker checks it: value = seconds.</summary>
        public const string BoothTime = "BoothTime";

        /// <summary>
        /// Deep Pockets (#3631): how many ready-made ballots from the printer the player can carry -
        /// value = the new pocket size (the biggest owned wins, never below the base of GameSettings).
        /// Was "PreparedBallots" (3 folded ballots at every booth visit) until the printer came.
        /// </summary>
        public const string Pockets = "Pockets";

        /// <summary>The bat - the squeaky hammer since #3547 - in tool slot 1.</summary>
        public const string Bat = "Bat";

        /// <summary>Ballots one booth visit hands out: value = the new number (prepared ballots count towards it).</summary>
        public const string BallotStack = "BallotStack";

        /// <summary>Highest streak multiplier in the booth: value = the new cap (2.5, 3 ...).</summary>
        public const string StreakMax = "StreakMax";

        /// <summary>
        /// More breaks for the election supervisor: value = how much more often they come
        /// (1.5 = 50 % more breaks - just as short, but he stands at his post that much less).
        /// </summary>
        public const string GuardBreaks = "GuardBreaks";

        /// <summary>
        /// The sorter at the counting table (#3543): untouched ballots file themselves.
        /// value 1 = only the ones that are already a vote for the player, 2 = the opponent's
        /// as well. Invalid and blank ballots are NEVER filed by it - both are still worth
        /// something by hand. Used to ride on <see cref="AutoFold"/>, which now only folds.
        /// </summary>
        public const string AutoSort = "AutoSort";

        /// <summary>
        /// The eraser at the counting table: value = its level. 0 = the clumsy one everybody
        /// starts with, 1 = the big one (wider radius, fewer strokes), 2 = the premium one
        /// (wider AND a higher safe speed, so it smears far less often).
        /// </summary>
        public const string Eraser = "Eraser";

        /// <summary>
        /// The ballot printer in the management office (#3631): value = its level (1, 2). It prints
        /// ballots already marked for the player while the clock runs; the player takes them into
        /// his pockets, lays them in the booth and swaps them in at the counting table ([W]). Was
        /// "SwapSheets" (a fixed print run per night) until then.
        /// </summary>
        public const string Printer = "Printer";

        /// <summary>
        /// One of the poll workers already in the room is on the player's payroll: value = how
        /// far he goes (#3505). 1 = he marks opponent ballots invalid, as many as the box's
        /// invalid limit swallows; 2 = he counts the opponent's ballots as the player's. Never
        /// a second man - the level buys the same one more nerve.
        /// </summary>
        public const string BoughtHelperLevel = "BoughtHelperLevel";

        /// <summary>
        /// Access to the rebooking terminal: value = how many postal votes can be rebooked per
        /// counting night.
        /// </summary>
        public const string Rebooking = "Rebooking";

        /// <summary>The water pistol in tool slot 3 (#3548).</summary>
        public const string WaterGun = "WaterGun";

        /// <summary>The foam dart blaster in tool slot 4 (#3550).</summary>
        public const string DartBlaster = "DartBlaster";

        /// <summary>
        /// Complices who vote for the player all day by themselves (#3504): value = how many,
        /// 1 or 2. Unlike the bought counter of the night (#3505), a level here really is another
        /// person - a complice has nothing to be braver about, he votes and that is all.
        /// </summary>
        public const string Accomplices = "Accomplices";

        /// <summary>
        /// Spare costumes for every complice (#3504): value = how many more booth visits each of
        /// them gets. The costumes are the ceiling of their day, so this is the only thing that
        /// raises their yield - never better play.
        /// </summary>
        public const string AccompliceCostumes = "AccompliceCostumes";

        /// <summary>
        /// Eggs for the microwave in the guard room (#3567): each one, popped, keeps the election
        /// supervisor busy for a while. Used up one by one (ShopItem.UnitsPerPurchase per pack).
        /// </summary>
        public const string Eggs = "Eggs";
    }

    /**
     * One entry of the upgrade computer's shop. A new entry is a new asset (Create >
     * Political Shift > Shop Item) added to the ShopCatalog - no code, as long as it
     * does one of the known effects (ShopEffect). Coming soon entries are shown in their
     * tab but can't be bought.
     */
    [CreateAssetMenu(fileName = "ShopItem", menuName = "Political Shift/Shop Item")]
    public class ShopItem : ScriptableObject
    {
        [Tooltip("Shown in the shop list.")]
        [SerializeField]
        private LocalizedString m_Title = new();

        [Tooltip("One short line under the name.")]
        [SerializeField]
        private LocalizedString m_Description = new();

        [Tooltip("Paid from the wallet (GameManager.Wallet).")]
        [SerializeField]
        [Min(0)]
        private int m_Price = 1;

        [Tooltip("The tab of the shop the item is listed under.")]
        [SerializeField]
        private ShopCategory m_Category = ShopCategory.Upgrade;

        // The effect as the number of the enum it had before (#3560) - only the migration reads
        // it (ShopEffectMigration). The new field is m_EffectDefinition; -1 = an item made after.
        [HideInInspector]
        [SerializeField]
        private int m_Effect = -1;

        [Tooltip("How much of the effect: bonus for MoveSpeed (0.15 = +15 %), number for CostumeCount, pocket size for Pockets, level for Printer, seconds for BoothTime, factor for GuardBreaks (1.5 = 50 % more breaks). Unused by the others.")]
        [SerializeField]
        private float m_EffectValue;

        [Tooltip("Can be bought again and again. Off: once bought it is owned for the rest of the campaign.")]
        [SerializeField]
        private bool m_Repeatable;

        [Tooltip("Shown greyed out with \"Coming soon\" - can't be bought.")]
        [SerializeField]
        private bool m_ComingSoon;

        [Tooltip("The election of the campaign ladder (1 = the first) from which the item can be bought. Before that it is listed greyed out and says when it comes.")]
        [SerializeField]
        [Min(1)]
        private int m_AvailableFromElection = 1;

        [Tooltip("Optional: another item that must be owned before this one can be bought (level I before level II). Leave empty for none.")]
        [SerializeField]
        private ShopItem m_RequiredItem;

        [Tooltip("Units one purchase adds (a pack of 3 eggs: 3). 1 = a plain item. More than 1 makes it a supply that is used up (ShopState.TryConsume, #3567).")]
        [Min(1)]
        [SerializeField]
        private int m_UnitsPerPurchase = 1;

        [Tooltip("What owning the item does (read by UpgradeEffects): one of the assets in Assets/Config/Shop/Effects. Empty only for a coming soon entry.")]
        [SerializeField]
        private ShopEffectDefinition m_EffectDefinition;

        public LocalizedString Name => m_Title;

        public LocalizedString Description => m_Description;

        public int Price => m_Price;

        public ShopCategory Category => m_Category;

        /// <summary>What owning the item does, or null.</summary>
        public ShopEffectDefinition Effect => m_EffectDefinition;

        /// <summary>The id of the effect (one of the ShopEffect names), or null without one.</summary>
        public string EffectId => m_EffectDefinition != null ? m_EffectDefinition.Id : null;

        public float EffectValue => m_EffectValue;

        public bool Repeatable => m_Repeatable;

        public bool ComingSoon => m_ComingSoon;

        /// <summary>The election (1-based) from which the item can be bought.</summary>
        public int AvailableFromElection => Mathf.Max(1, m_AvailableFromElection);

        /// <summary>The item that has to be owned first, or null.</summary>
        public ShopItem RequiredItem => m_RequiredItem;

        /// <summary>Units one purchase adds to what is owned (#3567): 1 for a plain item, the pack size for a supply.</summary>
        public int UnitsPerPurchase => Mathf.Max(1, m_UnitsPerPurchase);
    }
}
