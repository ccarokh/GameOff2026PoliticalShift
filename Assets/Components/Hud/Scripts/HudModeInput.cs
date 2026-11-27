using System;

namespace Hud
{
    /**
     * The minimal / expanded switch of a HUD on one button (Tab):
     * - a short press switches the mode for good,
     * - holding the button shows the other mode only while it is held; letting go
     *   returns to the mode before.
     * A press counts as held once it lasts HoldThreshold seconds.
     *
     * Plain C# with the time passed in, so the rules can be tested without a scene.
     */
    public class HudModeInput
    {
        private float m_PressedAt = -1f;

        public HudModeInput(float holdThreshold = 0.3f)
        {
            HoldThreshold = holdThreshold;
        }

        /// <summary>Seconds after which a press counts as held.</summary>
        public float HoldThreshold { get; set; }

        /// <summary>The mode switched to by short presses.</summary>
        public bool BaseExpanded { get; private set; }

        /// <summary>The button is held: the other mode shows for now.</summary>
        public bool Holding { get; private set; }

        public bool IsPressed => m_PressedAt >= 0f;

        /// <summary>What the HUD shows right now.</summary>
        public bool Expanded => BaseExpanded != Holding;

        /// <summary>Raised with the new state whenever Expanded changes.</summary>
        public event Action<bool> ExpandedChanged;

        public void Press(float time)
        {
            if (m_PressedAt < 0f)
            {
                m_PressedAt = time;
            }
        }

        /// <summary>Call every frame: turns a press into a hold once it lasts long enough.</summary>
        public void Update(float time)
        {
            if (m_PressedAt >= 0f && !Holding && time - m_PressedAt >= HoldThreshold)
            {
                Set(BaseExpanded, true);
            }
        }

        public void Release(float time)
        {
            if (m_PressedAt < 0f)
            {
                return;
            }

            Update(time);
            m_PressedAt = -1f;
            if (Holding)
            {
                Set(BaseExpanded, false);
            }
            else
            {
                Set(!BaseExpanded, false);
            }
        }

        /// <summary>Forgets a press in progress (the HUD got hidden, the window lost focus); a hold ends.</summary>
        public void Cancel()
        {
            m_PressedAt = -1f;
            Set(BaseExpanded, false);
        }

        /// <summary>Back to minimal, nothing pressed.</summary>
        public void Reset()
        {
            m_PressedAt = -1f;
            Set(false, false);
        }

        private void Set(bool baseExpanded, bool holding)
        {
            bool before = Expanded;
            BaseExpanded = baseExpanded;
            Holding = holding;
            if (Expanded != before)
            {
                ExpandedChanged?.Invoke(Expanded);
            }
        }
    }
}
