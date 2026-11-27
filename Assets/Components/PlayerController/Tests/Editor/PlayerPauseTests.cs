using NUnit.Framework;
using UnityEngine.InputSystem;

namespace Player.Tests
{
    /**
     * EditMode tests for the pause input of PlayerController: the bindings of the
     * pause action and when a pause may be requested.
     */
    public class PlayerPauseTests
    {
        [Test]
        public void CreatePauseAction_HasEscapeAndGamepadStart()
        {
            InputAction action = PlayerController.CreatePauseAction();
            try
            {
                Assert.AreEqual("Pause", action.name);
                Assert.AreEqual(InputActionType.Button, action.type);
                Assert.AreEqual(2, action.bindings.Count);
                Assert.AreEqual("<Keyboard>/escape", action.bindings[0].path);
                Assert.AreEqual("<Gamepad>/start", action.bindings[1].path);
            }
            finally
            {
                action.Dispose();
            }
        }

        [Test]
        public void CanRequestPause_OnlyWhenNotFocusedAndNotBlocked()
        {
            Assert.IsTrue(PlayerController.CanRequestPause(false, false));
            Assert.IsFalse(PlayerController.CanRequestPause(true, false));
            Assert.IsFalse(PlayerController.CanRequestPause(false, true));
            Assert.IsFalse(PlayerController.CanRequestPause(true, true));
        }
    }
}
