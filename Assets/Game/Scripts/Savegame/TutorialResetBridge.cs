using Settings;
using UnityEngine;

namespace PoliticalShift.Savegame
{
    /**
     * Plugs the store of the seen cards (SeenCards) into the settings menu, which lives in a
     * component that knows no savegame: from then on the General page carries the row
     * "Tutorials" with its reset button. Done before the first scene loads, so the row is
     * there whether the menu opens from the main menu or from the pause menu.
     */
    public static class TutorialResetBridge
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            TutorialReset.AnySeen = () => SeenCards.HasAny;
            TutorialReset.ResetAll = SeenCards.ClearAll;
        }
    }
}
