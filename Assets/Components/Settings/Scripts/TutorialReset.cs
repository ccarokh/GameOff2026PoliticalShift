using System;

namespace Settings
{
    /**
     * The "Reset tutorials" row of the settings menu. The Settings component knows nothing
     * about savegames or tutorial cards, so the game hands it the two calls the row needs
     * (in Political Shift: the store of the seen cards). Without a handler the row stays
     * hidden - a game without tutorial cards shows no button.
     *
     * Set once before the first scene (see the game's bridge), so the row is there whenever
     * the menu opens.
     */
    public static class TutorialReset
    {
        /// <summary>Set by the game: are there cards the player has seen, i.e. anything to forget?</summary>
        public static Func<bool> AnySeen;

        /// <summary>Set by the game: forget every card, so all of them show again.</summary>
        public static Action ResetAll;

        /// <summary>Does this game offer the reset at all? Only then the row is shown.</summary>
        public static bool Available => ResetAll != null;

        /// <summary>Is there anything to forget right now? (True while the game does not say.)</summary>
        public static bool AnythingSeen => AnySeen == null || AnySeen();

        /// <summary>Forgets every card, if the game plugged a store in.</summary>
        public static void Reset()
        {
            ResetAll?.Invoke();
        }
    }
}
