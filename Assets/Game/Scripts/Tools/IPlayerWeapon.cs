namespace PoliticalShift.Tools
{
    /**
     * A tool that is a weapon (#3548): the hammer (PlayerBat), the water pistol
     * (PlayerWaterGun), the dart blaster (#3550) and the bare fists (#3552). The guards only
     * care whether a CONSPICUOUS one is drawn (PlayerWeapons.AnyDrawn) - empty-handed, with
     * any other tool or with nothing but his fists, the player is nobody to them.
     */
    public interface IPlayerWeapon : IPlayerTool
    {
        /// <summary>In hand (or being taken); false while put away (or being put away).</summary>
        bool IsDrawn { get; }

        /// <summary>The tank or magazine, shown on the slot bar; null for a weapon without ammo (the hammer).</summary>
        WeaponAmmo Ammo { get; }

        /// <summary>
        /// Whether a guard reacts to seeing it (#3539): true for anything the player carries
        /// in his hands, false for the fists. Since #3552 the player has his fists out from
        /// the first day on; counting those would mean suspicion for standing around.
        /// </summary>
        bool Conspicuous { get; }
    }
}
