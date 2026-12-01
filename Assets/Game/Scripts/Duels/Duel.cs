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
        /// <summary>
        /// The candidate's head and shoulders on his poster (uv, origin bottom left): the middle of
        /// the oval, the portrait on the ballots (#3619) - uniform or bare chest included.
        /// </summary>
        public static readonly Rect PortraitArea = new(0.272f, 0.27f, 0.456f, 0.44f);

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

        [Tooltip("How likely this duel is to run when its turn comes in a round of all duels (#3684): 1 = always; less, and the round skips it this time. Zlaude against ChatGBT is rare.")]
        [Range(0f, 1f)]
        public float Chance = 1f;

        public DuelCandidate Red = new();

        public DuelCandidate Blue = new();

        [Tooltip("Hud keys of the duel's own news ticker lines, mixed in with the general jokes. A joke listed by any duel only runs in that duel.")]
        public string[] TickerKeys = Array.Empty<string>();

        [Tooltip("Hud key: the end screen's line when the red candidate has won (#3618).")]
        public string EndRedWinsKey = string.Empty;

        [Tooltip("Hud key: the end screen's line when the blue candidate has won (#3618).")]
        public string EndBlueWinsKey = string.Empty;

        [Tooltip("Hud key: the end screen's line for a tie (#3618).")]
        public string EndTieKey = string.Empty;

        /// <summary>The candidate standing on <paramref name="party"/>'s place.</summary>
        public DuelCandidate Of(Party party)
        {
            return party == Party.Red ? Red : Blue;
        }

        /// <summary>
        /// The end screen's line of this duel (#3618) for the candidate on <paramref name="winner"/>'s
        /// place winning, or for a tie (null) - seen from the duel, not from the player: the player
        /// may have rigged it for either side. Empty when the duel has none.
        /// </summary>
        public string EndKey(Party? winner)
        {
            string key = winner == null ? EndTieKey : winner == Party.Red ? EndRedWinsKey : EndBlueWinsKey;
            return key ?? string.Empty;
        }
    }
}
