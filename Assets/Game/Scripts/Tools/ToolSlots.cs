using System;

namespace PoliticalShift.Tools
{
    /**
     * The player's tool slots as plain C#, so the rules can be tested in EditMode. A slot
     * holds a tool or nothing; at most one slot is active (its tool is in hand), Active =
     * -1 means empty hands. A level starts with empty hands.
     *
     * - Press(slot) (keys 1-4): takes the tool of that slot in hand; the same slot again
     *   puts it away; an empty slot empties the hands.
     * - QuickToggle() (Q / gamepad Y): a tool in hand is put away; with empty hands the
     *   tool used last comes back; if none was used yet, nothing happens.
     * - Next() / Previous() (gamepad d-pad left/right): the next / previous slot that holds
     *   a tool, wrapping around; PutAway() (d-pad down): empty hands.
     * - While Locked (in a booth, the pause menu, a fade) nothing changes.
     *
     * Put / Clear fill and empty slots, e.g. when the shop (M3) hands out a tool; clearing
     * the active slot empties the hands. Changed is raised with (previous, current) slot
     * whenever the active slot changes.
     */
    public class ToolSlots<TTool> where TTool : class
    {
        public const int NoSlot = -1;

        private readonly TTool[] m_Tools;

        public ToolSlots(int count)
        {
            m_Tools = new TTool[Math.Max(0, count)];
        }

        public int Count => m_Tools.Length;

        /// <summary>The tool in <paramref name="slot"/>, null if empty or out of range.</summary>
        public TTool this[int slot] => IsValid(slot) ? m_Tools[slot] : null;

        /// <summary>The slot whose tool is in hand, NoSlot for empty hands.</summary>
        public int Active { get; private set; } = NoSlot;

        /// <summary>The tool in hand, null for empty hands.</summary>
        public TTool ActiveTool => this[Active];

        /// <summary>The slot that was in hand last (for QuickToggle), NoSlot if none yet.</summary>
        public int LastUsed { get; private set; } = NoSlot;

        /// <summary>No switching while locked (booth, pause, fade).</summary>
        public bool Locked { get; set; }

        /// <summary>Raised with (previous, current) active slot after every change.</summary>
        public event Action<int, int> Changed;

        /// <summary>
        /// Whether the player may switch tools: input on, not in a booth (camera handed away),
        /// not during a fade, not paused.
        /// </summary>
        public static bool CanSwitch(bool inputEnabled, bool cameraFocused, bool fading, bool paused)
        {
            return inputEnabled && !cameraFocused && !fading && !paused;
        }

        /// <summary>Puts <paramref name="tool"/> into <paramref name="slot"/>, replacing what was there; false if out of range.</summary>
        public bool Put(int slot, TTool tool)
        {
            if (!IsValid(slot))
            {
                return false;
            }

            if (slot == Active && tool != m_Tools[slot])
            {
                // The tool in hand is swapped: hands empty, the new one has to be taken.
                SetActive(NoSlot);
            }

            m_Tools[slot] = tool;
            return true;
        }

        /// <summary>Empties <paramref name="slot"/>; the hands become empty if it was in hand.</summary>
        public bool Clear(int slot)
        {
            if (!IsValid(slot) || m_Tools[slot] == null)
            {
                return false;
            }

            if (slot == Active)
            {
                SetActive(NoSlot);
            }

            if (slot == LastUsed)
            {
                LastUsed = NoSlot;
            }

            m_Tools[slot] = null;
            return true;
        }

        /// <summary>The key of <paramref name="slot"/>: take its tool, put it away again, or empty hands for an empty slot.</summary>
        public bool Press(int slot)
        {
            if (Locked || !IsValid(slot))
            {
                return false;
            }

            if (slot == Active || m_Tools[slot] == null)
            {
                return SetActive(NoSlot);
            }

            return SetActive(slot);
        }

        /// <summary>Q: puts the tool in hand away, or takes the one used last again.</summary>
        public bool QuickToggle()
        {
            if (Locked)
            {
                return false;
            }

            if (Active != NoSlot)
            {
                return SetActive(NoSlot);
            }

            return LastUsed != NoSlot && m_Tools[LastUsed] != null && SetActive(LastUsed);
        }

        /// <summary>Empty hands.</summary>
        public bool PutAway()
        {
            return !Locked && SetActive(NoSlot);
        }

        /// <summary>The next slot holding a tool after the active one (wrapping); from empty hands the first one.</summary>
        public bool Next()
        {
            return Step(1);
        }

        /// <summary>The previous slot holding a tool before the active one (wrapping); from empty hands the last one.</summary>
        public bool Previous()
        {
            return Step(-1);
        }

        private bool Step(int direction)
        {
            if (Locked || Count == 0)
            {
                return false;
            }

            int start = Active != NoSlot ? Active : (direction > 0 ? -1 : Count);
            for (int i = 1; i <= Count; i++)
            {
                int slot = ((start + direction * i) % Count + Count) % Count;
                if (m_Tools[slot] != null)
                {
                    return SetActive(slot);
                }
            }

            return false;
        }

        private bool SetActive(int slot)
        {
            if (slot == Active)
            {
                return false;
            }

            int previous = Active;
            Active = slot;
            if (slot != NoSlot)
            {
                LastUsed = slot;
            }

            Changed?.Invoke(previous, slot);
            return true;
        }

        private bool IsValid(int slot)
        {
            return slot >= 0 && slot < m_Tools.Length;
        }
    }
}
