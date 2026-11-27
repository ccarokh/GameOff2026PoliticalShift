using System;
using UnityEngine;

namespace PoliticalShift.Duels
{
    /**
     * One candidate of a duel (#3512): the name on every board and screen, the campaign
     * poster and its lines, and the cans the vending machine sells for him.
     *
     * The poster is the artwork without its lettering (5:7, like the poster in the corridor);
     * the name, the slogan and the claim are laid over it as text, so they follow the
     * language (DuelPoster, DayBoard). Every line is a key of the string table "Hud" - only
     * the name is the same in every language.
     */
    [Serializable]
    public class DuelCandidate
    {
        [Tooltip("The candidate's name. Not localized - a name stays a name.")]
        public string Name = string.Empty;

        [Tooltip("The campaign poster without its lettering, 5:7 (corridor, day board).")]
        public Texture2D Poster;

        [Tooltip("Hud key: the small line under the portrait.")]
        public string SloganKey = string.Empty;

        [Tooltip("Hud key: the banner at the foot of the poster.")]
        public string ClaimKey = string.Empty;

        [Tooltip("Hud key: the name of his can at the vending machine (\"Red Cola\"), on the button and in the HUD line.")]
        public string ColaKey = string.Empty;

        [Tooltip("The colour of his cans in the vending machine.")]
        public Color CanColor = Color.white;

        [Tooltip("His party colour - the colour field of his poster. It replaces the place's red or blue " +
                 "everywhere the game shows the party: HUD, ballots, trays, caps, signs, stands, billboard " +
                 "and the decoration that takes it up. Fully transparent = the place's colour from the settings.")]
        public Color PartyColor = Color.clear;

        [Tooltip("Hud key: the name of his party colour (\"BLACK PARTY\"). Empty = the place's (party_red / party_blue).")]
        public string PartyKey = string.Empty;

        [Tooltip("Hud keys: the shelf labels of his two rows in the vending machine, upper row first.")]
        public string[] ShelfKeys = Array.Empty<string>();
    }

    /**
     * A pair of candidates the election is fought between (#3512), on the red and the blue place.
     * Red and blue stay the places of the game (Party.Red / Party.Blue, ballot option 0/1) -
     * the duel says who stands on them and in which colour (DuelCandidate.PartyColor: Olaf
     * against Fritz is red against black). The list of duels lives in the GameSettings;
     * which one runs and which side the player rigs it for comes from the campaign
     * (DuelRotation).
     */
    [Serializable]
    public class Duel
    {
        [Tooltip("A short id for the savegame and the tests, e.g. \"don-joey\".")]
        public string Id = string.Empty;

        public DuelCandidate Red = new();

        public DuelCandidate Blue = new();

        [Tooltip("Hud keys of the duel's own news ticker lines, mixed in with the general jokes. A joke listed by any duel only runs in that duel.")]
        public string[] TickerKeys = Array.Empty<string>();

        /// <summary>The candidate standing on <paramref name="party"/>'s place.</summary>
        public DuelCandidate Of(Party party)
        {
            return party == Party.Red ? Red : Blue;
        }
    }
}
