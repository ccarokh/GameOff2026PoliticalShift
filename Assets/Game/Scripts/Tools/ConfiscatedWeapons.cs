using System;

namespace PoliticalShift.Tools
{
    /**
     * The weapons a guard took off the player today (#3677). Caught - tasered after a chase,
     * on the spot on his night round or by the supervisor - the player loses the weapon of
     * the attack that set the guard on him: the hammer, the water pistol or the dart blaster.
     * The fists can't be taken. A weapon taken stays out of the slot bar and out of the hands
     * for the rest of the day (PlayerTools); what was bought for it, its shots and its water
     * stay. Every day starts with all of them again - a new day, the same day played again
     * and a loaded campaign alike (GameManager resets it with every level).
     */
    public sealed class ConfiscatedWeapons
    {
        private readonly bool[] m_Taken = new bool[Enum.GetValues(typeof(PlayerAttack)).Length];
        private PlayerAttack? m_News;

        /// <summary>A weapon was taken now (not one taken already).</summary>
        public event Action<PlayerAttack> Taken;

        /// <summary>How many weapons are taken today.</summary>
        public int Count
        {
            get
            {
                int count = 0;
                foreach (bool taken in m_Taken)
                {
                    count += taken ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Whether a guard can take what <paramref name="attack"/> was made with: every weapon but the fists.</summary>
        public static bool CanTake(PlayerAttack attack) => attack != PlayerAttack.Punch && Enum.IsDefined(typeof(PlayerAttack), attack);

        /// <summary>The slot of the weapon <paramref name="attack"/> was made with (PlayerTools), -1 for the fists.</summary>
        public static int SlotOf(PlayerAttack attack) => attack switch
        {
            PlayerAttack.Hammer => PlayerTools.BatSlot,
            PlayerAttack.Water => PlayerTools.WaterGunSlot,
            PlayerAttack.Dart => PlayerTools.DartBlasterSlot,
            _ => -1,
        };

        /// <summary>The message (Hud table) that the guard took the weapon of <paramref name="attack"/>; null for the fists.</summary>
        public static string NewsKey(PlayerAttack attack) => attack switch
        {
            PlayerAttack.Hammer => "msg_weapon_taken_hammer",
            PlayerAttack.Water => "msg_weapon_taken_water",
            PlayerAttack.Dart => "msg_weapon_taken_blaster",
            _ => null,
        };

        /// <summary>
        /// Whether the weapon of <paramref name="attack"/> was in the player's hands when it was
        /// taken: in hand (<paramref name="active"/>), or the last one used with the hands empty -
        /// the taser knocks him down first, and going down he puts it away (PlayerHealth).
        /// </summary>
        public static bool WasInHand(PlayerAttack attack, int active, int lastUsed)
        {
            int slot = SlotOf(attack);
            return slot >= 0 && (active == slot || (active == ToolSlots<IPlayerTool>.NoSlot && lastUsed == slot));
        }

        /// <summary>
        /// Whether the fists are taken now, after the weapon in hand was taken: once the hands are
        /// empty and the slots can switch again (the player lies tasered first).
        /// </summary>
        public static bool TakesFists(bool weaponInHandTaken, bool handsEmpty, bool locked) => weaponInHandTaken && handsEmpty && !locked;

        /// <summary>Whether the weapon of <paramref name="attack"/> is taken today.</summary>
        public bool IsTaken(PlayerAttack attack) => CanTake(attack) && m_Taken[(int)attack];

        /// <summary>
        /// The guard takes the weapon of <paramref name="attack"/> for the rest of the day. False
        /// for the fists, for no weapon and for one taken already - nothing changes then.
        /// </summary>
        public bool Take(PlayerAttack? attack)
        {
            if (!attack.HasValue || !CanTake(attack.Value) || m_Taken[(int)attack.Value])
            {
                return false;
            }

            m_Taken[(int)attack.Value] = true;
            m_News = attack.Value;
            Taken?.Invoke(attack.Value);
            return true;
        }

        /// <summary>The weapon taken last that the HUD has not told of yet - once (the player is down when it happens).</summary>
        public bool TryTakeNews(out PlayerAttack attack)
        {
            attack = m_News.GetValueOrDefault();
            bool has = m_News.HasValue;
            m_News = null;
            return has;
        }

        /// <summary>A new day: every weapon is back.</summary>
        public void Reset()
        {
            Array.Clear(m_Taken, 0, m_Taken.Length);
            m_News = null;
        }
    }
}
