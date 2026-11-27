using PoliticalShift.Characters;

namespace PoliticalShift.Guard
{
    /**
     * When the player is told that a guard sees them (#3530), and how the guard shows it:
     * the moment the player stands in a guard's drawn view with a weapon drawn (the hammer
     * or the water pistol, #3548), a red "!" pops up over his head (the sign of the voters'
     * faces, #3516), his view on the floor pulses red and the HUD says so; all of it goes
     * the moment the player is out of every view or puts the weapon away. Empty-handed in
     * his view, the player is nobody to him.
     *
     * Since #3539 it costs as well: standing in his view with a weapon out raises the
     * suspicion, at most once every cooldown, for as long as the player stays there. That is
     * the first rung of the ladder that ends in an arrest at full suspicion - the swing that
     * he actually sees is the second (the taser, GuardPenalty).
     *
     * Pure C#: tested in GuardSeenRulesTests.
     */
    public static class GuardSeenRules
    {
        /// <summary>HUD text key in the Hud table.</summary>
        public const string HudKey = "GuardSeesYou";

        /// <summary>
        /// One guard sees the player as a threat: he is watching, the player stands in his
        /// view and has a weapon drawn. Only then he turns stern and his view turns red.
        /// </summary>
        public static bool IsSeen(bool watching, bool playerInView, bool batDrawn) => watching && playerInView && batDrawn;

        /// <summary>
        /// Whether this guard charges suspicion for what he sees right now (#3539): he has to
        /// see the player as a threat, and the <paramref name="cooldown"/> since the last
        /// charge has to be over. Standing in his view therefore keeps costing, but slowly -
        /// and walking past him once costs exactly one charge.
        /// </summary>
        public static bool ChargesSuspicion(bool seen, float sinceLastCharge, float cooldown)
        {
            return seen && sinceLastCharge >= System.Math.Max(0f, cooldown);
        }

        /// <summary>The HUD line shows while at least one guard sees the player and the HUD may show at all.</summary>
        public static bool ShowsLine(int guardsSeeing, bool hudMayShow) => guardsSeeing > 0 && hudMayShow;

        /// <summary>The guard's face: stern with a "!" while he sees the player, plain again otherwise.</summary>
        public static FaceParams FaceFor(bool seen)
        {
            FaceParams face = FaceParams.Neutral;
            if (seen)
            {
                face.EyeScale = 1.15f;
                face.LidTop = 0.1f;
                face.BrowY = 6f;
                face.BrowAngle = 0.45f;
                face.MouthWidth = 20f;
                face.MouthCurve = -0.35f;
            }

            return face;
        }

        /// <summary>The effects that go with <see cref="FaceFor"/>.</summary>
        public static FaceEffects EffectsFor(bool seen) => seen ? FaceEffects.Exclaim : FaceEffects.None;
    }
}
