using UnityEngine;

namespace PoliticalShift.Hud
{
    /// <summary>The colours of the Capsule TV look, shared by the corridor and the booth HUD.</summary>
    public static class HudColors
    {
        public static readonly Color Panel = new(9f / 255f, 13f / 255f, 22f / 255f, 0.8f);
        public static readonly Color PanelStrong = new(9f / 255f, 13f / 255f, 22f / 255f, 0.86f);
        public static readonly Color PanelSoft = new(9f / 255f, 13f / 255f, 22f / 255f, 0.72f);
        public static readonly Color Paper = new Color32(0xF3, 0xF1, 0xEA, 0xFF);
        public static readonly Color Ink = new Color32(0x11, 0x11, 0x11, 0xFF);
        public static readonly Color Red = new Color32(0xC8, 0x32, 0x2A, 0xFF);
        public static readonly Color Yellow = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        public static readonly Color Amber = new Color32(0xFF, 0xB0, 0x20, 0xFF);
        public static readonly Color Danger = new Color32(0xFF, 0x4B, 0x3E, 0xFF);
        public static readonly Color GreenBox = new Color32(0x17, 0x80, 0x4B, 0xFF);
        public static readonly Color GreenText = new Color32(0x6E, 0xE7, 0xA0, 0xFF);
        public static readonly Color RedText = new Color32(0xFF, 0x8A, 0x7E, 0xFF);
        public static readonly Color OpenDot = new Color32(0x4A, 0xDE, 0x80, 0xFF);
        public static readonly Color ClosedDot = new Color32(0x7D, 0x87, 0x96, 0xFF);
        public static readonly Color White = Color.white;
        public static readonly Color Muted = new(1f, 1f, 1f, 0.7f);

        /// <summary>Rich-text colour tag, e.g. for the red +++ of the ticker.</summary>
        public static string Hex(Color color)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(color);
        }
    }
}
