using UnityEngine;
using UnityEngine.InputSystem;

namespace Hud
{
    /**
     * Closing an explanation card on purpose: hold the left mouse button (or a touch) for
     * HoldSeconds - or press the confirm key (Space, gamepad A) once. A plain click does
     * nothing, so a card is never clicked away by accident while the player tries to play.
     *
     * Only a press that started while the card is open counts; letting go early runs the
     * progress back quickly. Progress (0..1) is for a fill bar on the card.
     *
     * Pure state fed every frame (Tick), testable; TickFromDevices reads the input devices.
     */
    public sealed class HoldToConfirm
    {
        public const float DefaultHoldSeconds = 1f;

        /// <summary>How fast the progress runs back after letting go (share per second).</summary>
        private const float FallBackPerSecond = 4f;

        public HoldToConfirm(float holdSeconds = DefaultHoldSeconds)
        {
            HoldSeconds = Mathf.Max(0.01f, holdSeconds);
        }

        public float HoldSeconds { get; }

        /// <summary>0 = not held, 1 = confirmed.</summary>
        public float Progress { get; private set; }

        /// <summary>The pointer is held right now (and counts).</summary>
        public bool IsHolding { get; private set; }

        /// <summary>The frame the card was confirmed (Time.frameCount), -1 if not yet.</summary>
        public int ConfirmedFrame { get; private set; } = -1;

        /// <summary>
        /// Advances by <paramref name="deltaTime"/>: <paramref name="pointerPressed"/> = the pointer
        /// went down this frame, <paramref name="pointerHeld"/> = it is down,
        /// <paramref name="keyPressed"/> = the confirm key went down this frame. True once confirmed.
        /// </summary>
        public bool Tick(bool pointerPressed, bool pointerHeld, bool keyPressed, float deltaTime)
        {
            if (keyPressed)
            {
                return Confirm();
            }

            if (pointerPressed)
            {
                IsHolding = true;
            }

            if (!pointerHeld)
            {
                IsHolding = false;
            }

            if (IsHolding)
            {
                Progress += deltaTime / HoldSeconds;
                if (Progress >= 1f)
                {
                    return Confirm();
                }
            }
            else
            {
                Progress = Mathf.MoveTowards(Progress, 0f, deltaTime * FallBackPerSecond);
            }

            return false;
        }

        /// <summary>Tick with the left mouse button / touch, Space and gamepad A, in real time.</summary>
        public bool TickFromDevices()
        {
            Pointer pointer = Pointer.current;
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            bool key = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                       || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
            bool confirmed = Tick(
                pointer != null && pointer.press.wasPressedThisFrame,
                pointer != null && pointer.press.isPressed,
                key,
                Time.unscaledDeltaTime);
            if (confirmed)
            {
                ConfirmedFrame = Time.frameCount;
            }

            return confirmed;
        }

        /// <summary>A new card opens: nothing held yet.</summary>
        public void Reset()
        {
            Progress = 0f;
            IsHolding = false;
        }

        private bool Confirm()
        {
            Progress = 1f;
            IsHolding = false;
            return true;
        }
    }
}
