using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * Something the player can carry in a tool slot (PlayerTools): the bat for now, later
     * whatever the shop (M3) hands out. PlayerTools takes it in hand and puts it away; the
     * tool itself decides what being in hand means (showing up in the view, reacting to
     * the buttons).
     */
    public interface IPlayerTool
    {
        /// <summary>Name of the tool, for debugging and later for hints.</summary>
        string ToolName { get; }

        /// <summary>Taken in hand (true) or put away (false). Put away it must not react to any button.</summary>
        void SetEquipped(bool equipped);

        /// <summary>Draws the placeholder icon of the tool into its box of the slot bar (fills <paramref name="box"/>).</summary>
        void BuildIcon(RectTransform box);
    }
}
