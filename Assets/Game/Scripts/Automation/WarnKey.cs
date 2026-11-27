using PoliticalShift.Counting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PoliticalShift.Automation
{
    /**
     * The warning key of the counting night (#3582): **G** on the keyboard, the left shoulder on
     * a gamepad. One press warns every one of the player's people who is showing the red "!"
     * right now (CountingCentre.WarnOwnPeople).
     *
     * Why one key for all of them, and not E at the figure the way the day's complices work
     * (#3504): at night the player is sitting in the counting table's mini game. He cannot see
     * the figures from there, and standing up would cost him the very box he is faking himself -
     * so the warning would be a double punishment and the upgrade strictly bad. By day the
     * running over IS the content, which is why that half kept its E.
     *
     * The key therefore works from anywhere in the counting room, and the table counts as in it
     * (CountingCentre.IsPlayerInRoom). It does NOT work from outside - which is what makes
     * leaving the room for the rebooking terminal or the microwave a decision.
     *
     * Mashing it is no strategy and needs no cooldown: a warning costs the man his counting time
     * (CountingHelper.IsPaused), so somebody who warns on every round gets nothing out of the
     * upgrade he paid for. A press that reaches nobody does nothing at all and says nothing -
     * the HUD only reports what actually happened (ElectionHud.Report).
     *
     * Lives on the CountingCentre, which adds it itself, so no scene had to be re-wired.
     */
    public class WarnKey : MonoBehaviour
    {
        /// <summary>What the HUD binds its key hint to, so the text and the binding cannot drift apart.</summary>
        public const string KeyName = "G";

        private InputAction m_Warn;
        private CountingCentre m_Centre;

        /// <summary>Raised with how many people one press warned (never 0).</summary>
        public event System.Action<int> Warned;

        private void Awake()
        {
            m_Centre = GetComponent<CountingCentre>();
            m_Warn = new InputAction("WarnOwnPeople", InputActionType.Button);
            m_Warn.AddBinding("<Keyboard>/g");
            m_Warn.AddBinding("<Gamepad>/leftShoulder");
        }

        private void OnEnable()
        {
            m_Warn.Enable();
        }

        private void OnDisable()
        {
            m_Warn.Disable();
        }

        private void OnDestroy()
        {
            m_Warn.Dispose();
        }

        private void Update()
        {
            if (m_Centre == null || !m_Centre.IsNight || !m_Warn.WasPressedThisFrame())
            {
                return;
            }

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsPaused || manager.IsElectionOver)
            {
                return;
            }

            int warned = m_Centre.WarnOwnPeople(m_Centre.IsPlayerInRoom);
            if (warned > 0)
            {
                Warned?.Invoke(warned);
            }
        }
    }
}
