using PoliticalShift.Tools;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * Marks the voter with the blaster (Flashmob): long black coat, sunglasses, a dart blaster
     * in his hands (VoterBlaster) - otherwise a voter like any other. Hit by one of the
     * player's darts he doesn't go home: he takes the hit himself (IDartHitHandler) and starts
     * the dart battle.
     */
    public class BlasterVoter : MonoBehaviour, IDartHitHandler
    {
        public Flashmob Owner { get; set; }

        public bool HandleDartHit(FoamDart dart)
        {
            if (Owner == null)
            {
                return false;
            }

            if (dart.IsShotByPlayer && !Owner.IsRunning)
            {
                Owner.Begin(GetComponent<VoterNpc>());
            }

            // He is never nerfed - before, during or by a stray dart of the battle.
            return true;
        }
    }
}
