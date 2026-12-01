using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Hud
{
    /**
     * One explanation card at a time (#3621). The cards live in four HUDs that do not know of each
     * other - the booth's, the counting night's (night, table, warning), the day's (smuggler,
     * complice) and the punch clock's - and they used to open whenever their moment came. Measured
     * on 2026-11-28: "The counting night" and "Somebody stuffs the box" stood on top of each other
     * with two hold buttons, and one press of Space closed both, so the one behind was never read.
     *
     * The slot is the queue: a card opens only while nobody else holds it, the next one waits for
     * the next frame after it was given back (so the press that closed one card does not close the
     * next), and nothing opens or is confirmed while something covers the cards - a shift screen
     * or the pause menu (Cover). A card that waits simply asks again every frame.
     *
     * The rules are plain C# (CardSlotState, tested in CardSlotTests); CardSlot is the one shared
     * instance with the real frame counter. A destroyed holder or cover lets go by itself, so a
     * level that is left with a card open never blocks the next one.
     */
    public sealed class CardSlotState
    {
        private Object m_Host;
        private string m_Key;
        private int m_ChangedFrame = int.MinValue;
        private readonly List<Object> m_Covers = new();

        /// <summary>Somebody covers the cards (a shift screen, the pause), or the game says it is paused.</summary>
        public bool IsCovered(bool paused)
        {
            m_Covers.RemoveAll(c => c == null);
            return paused || m_Covers.Count > 0;
        }

        /// <summary>The card <paramref name="key"/> of <paramref name="host"/> holds the slot.</summary>
        public bool Holds(Object host, string key)
        {
            return m_Host != null && host != null && m_Host == host && m_Key == key;
        }

        /// <summary>Nobody holds the slot (a destroyed holder counts as nobody).</summary>
        public bool IsFree => m_Host == null;

        /// <summary>
        /// Takes the slot for the card if it is free, nothing covers the cards and it was not handed
        /// back or uncovered this very frame. True if the card holds it now (also when it already did).
        /// </summary>
        public bool TryTake(Object host, string key, int frame, bool paused)
        {
            if (Holds(host, key))
            {
                return true;
            }

            if (host == null || !IsFree || IsCovered(paused) || frame == m_ChangedFrame)
            {
                return false;
            }

            m_Host = host;
            m_Key = key;
            m_ChangedFrame = frame;
            return true;
        }

        /// <summary>The card gives the slot back (does nothing if it does not hold it).</summary>
        public void Release(Object host, string key, int frame)
        {
            if (!Holds(host, key))
            {
                return;
            }

            m_Host = null;
            m_Key = null;
            m_ChangedFrame = frame;
        }

        /// <summary>
        /// Whether the card may take a press now: it holds the slot, nothing covers it and the slot
        /// did not change hands this frame - the press that closed one card or screen is not the next one's.
        /// </summary>
        public bool CanConfirm(Object host, string key, int frame, bool paused)
        {
            return Holds(host, key) && !IsCovered(paused) && frame != m_ChangedFrame;
        }

        /// <summary>
        /// A card is open, or one was closed this very frame (#3691): a table that takes Space must
        /// not take it now - the press belongs to the card.
        /// </summary>
        public bool IsBusy(int frame)
        {
            return !IsFree || frame == m_ChangedFrame;
        }

        /// <summary><paramref name="cover"/> lies over the cards from now on (a shift screen).</summary>
        public void Cover(Object cover, int frame)
        {
            if (cover != null && !m_Covers.Contains(cover))
            {
                m_Covers.Add(cover);
                m_ChangedFrame = frame;
            }
        }

        /// <summary><paramref name="cover"/> is gone; the press that closed it does not reach a card.</summary>
        public void Uncover(Object cover, int frame)
        {
            if (m_Covers.Remove(cover))
            {
                m_ChangedFrame = frame;
            }
        }
    }

    /// <summary>The one card slot of the running game (#3621), see <see cref="CardSlotState"/>.</summary>
    public static class CardSlot
    {
        private static readonly CardSlotState s_State = new();

        private static bool Paused => GameManager.Instance != null && GameManager.Instance.IsPaused;

        public static bool TryTake(Object host, string key) => s_State.TryTake(host, key, Time.frameCount, Paused);

        public static void Release(Object host, string key) => s_State.Release(host, key, Time.frameCount);

        public static bool Holds(Object host, string key) => s_State.Holds(host, key);

        public static bool CanConfirm(Object host, string key) => s_State.CanConfirm(host, key, Time.frameCount, Paused);

        public static void Cover(Object cover) => s_State.Cover(cover, Time.frameCount);

        /// <summary>A card is open or was closed this frame (CardSlotState.IsBusy).</summary>
        public static bool IsBusy => s_State.IsBusy(Time.frameCount);

        public static void Uncover(Object cover) => s_State.Uncover(cover, Time.frameCount);
    }
}
