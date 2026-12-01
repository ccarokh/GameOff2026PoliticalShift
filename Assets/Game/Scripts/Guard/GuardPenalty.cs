using PoliticalShift.Counting;

namespace PoliticalShift.Guard
{
    /**
     * What being caught by a guard during the voting day costs (#3539).
     *
     * It used to be the whole election: a swing in a guard's drawn view called
     * GameManager.Arrest, the day was over and lost on the spot. A campaign measurement
     * found that this never actually happened - not once in 25 election days - because the
     * punishment was so heavy that a skilled player simply waited for the guard to go on his
     * break before touching the hammer at all: 53 to 107 seconds of a day spent standing
     * around. The deterrent worked, and what it produced was dead time.
     *
     * So the guard reaches for his taser instead. The player goes down where he stands, loses
     * the hour every knock-out costs (PlayerHealth, GameSettings.PlayerKnockOutGameMinutes)
     * and his suspicion jumps by CountingSettings.SuspicionPerCatch. Three of those and the
     * suspicion is full - and THAT is still the arrest. Being caught is a price now, not the
     * end, so swinging in front of a guard becomes a decision instead of something nobody
     * ever risks.
     *
     * And he keeps the weapon (#3677): the one of the attack that set him on the player - the
     * hammer, the water pistol or the dart blaster, not the fists - is gone for the rest of
     * the day (GameManager.Confiscated, PlayerTools); the next day it is back.
     */
    public static class GuardPenalty
    {
        /// <summary>
        /// The guard tasers the player: down for the usual hour, and the suspicion of a catch
        /// on top. False when it doesn't land - no player, no election running, already down
        /// (then he is lying on the floor anyway) or already arrested; nothing is charged then,
        /// so one incident cannot be paid for twice. <paramref name="weapon"/>: what the player
        /// attacked with - he takes it for the rest of the day (#3677); null if it was no attack.
        /// </summary>
        public static bool Taser(GameManager manager, PoliticalShift.Tools.PlayerAttack? weapon = null)
        {
            if (manager == null || manager.Player == null || manager.IsInMainMenu
                || manager.IsElectionOver || manager.IsArrested)
            {
                return false;
            }

            PoliticalShift.Health.PlayerHealth health = manager.Player.GetComponent<PoliticalShift.Health.PlayerHealth>();
            if (health == null || !health.Taser())
            {
                return false;
            }

            // Zzzt, and the whistle of being caught, where the player goes down (#3591).
            UnityEngine.Vector3 player = manager.Player.transform.position + UnityEngine.Vector3.up;
            PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.Taser, player);
            PoliticalShift.Sounds.Sfx.Play(PoliticalShift.Sounds.SfxSound.Caught, player);

            CountingSettings settings = manager.CountingSettings;
            manager.Suspicion.Add(settings != null ? settings.SuspicionPerCatch : CountingSettings.DefaultSuspicionPerCatch);
            manager.Confiscated.Take(weapon);
            return true;
        }
    }
}
