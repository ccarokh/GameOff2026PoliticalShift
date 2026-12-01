using System;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * What one hit of each of the player's weapons does to a voter (#3678), in points of its
     * health (60 for the smallest voter, 140 for the biggest, BonkRules.HpFor). Every weapon
     * goes over the same scale (BonkRules.ReactionTo): from 30 % taken the voter fights back,
     * from 80 % it runs, at 100 % it is knocked out. Kept in the ToolModels asset next to the
     * fists' settings.
     */
    [Serializable]
    public class WeaponDamage
    {
        [Tooltip("One punch (#3678). Small voter (60): runs after 2, down after 3; big voter (140): runs after 5.")]
        [Min(0)]
        public int Punch = BonkRules.DefaultFistDamage;

        [Tooltip("One blow of the squeaky hammer (#3678). Small voter (60): runs after 3, down after 4; big voter (140): runs after 7.")]
        [Min(0)]
        public int Hammer = BonkRules.DefaultBatDamage;

        [Tooltip("One squirt of the water pistol: one stream on one voter, however long it is held (#3678). Small voter: runs after 3, down after 4; big voter: runs after 7, down after 9.")]
        [Min(0)]
        public int Squirt = BonkRules.DefaultSplashDamage;

        [Tooltip("One foam dart (#3678). Small voter: runs after 2, down after 3; big voter: runs after 5, down after 6.")]
        [Min(0)]
        public int Dart = BonkRules.DefaultDartDamage;

        /// <summary>The damage of one hit of <paramref name="weapon"/>.</summary>
        public int For(PlayerAttack weapon) => weapon switch
        {
            PlayerAttack.Punch => Punch,
            PlayerAttack.Hammer => Hammer,
            PlayerAttack.Water => Squirt,
            PlayerAttack.Dart => Dart,
            _ => 0,
        };

        private static readonly WeaponDamage s_Default = new();

        /// <summary>The damage of the ToolModels asset, the defaults without it (tests, a build without the asset).</summary>
        public static WeaponDamage Current
        {
            get
            {
                ToolModels models = ToolModels.Instance;
                return models != null && models.Damage != null ? models.Damage : s_Default;
            }
        }
    }
}
