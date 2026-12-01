using NUnit.Framework;

namespace Player.Tests
{
    /**
     * EditMode tests for capturing the cursor with the click (#3527): which press only
     * captures the cursor, when a lock asked for by a menu button is given back, and that
     * the browser plugin stays silent outside WebGL builds.
     */
    public class PointerLockTests
    {
        [Test]
        public void IsClickForCursor_WhileWaitingForTheLock()
        {
            Assert.IsTrue(PlayerController.IsClickForCursor(true, false, false));
            Assert.IsTrue(PlayerController.IsClickForCursor(true, false, true));
        }

        [Test]
        public void IsClickForCursor_InTheFrameTheLockArrives()
        {
            // In the browser the lock comes with the click itself.
            Assert.IsTrue(PlayerController.IsClickForCursor(true, true, false));
        }

        [Test]
        public void IsClickForCursor_NotOnceLocked()
        {
            Assert.IsFalse(PlayerController.IsClickForCursor(true, true, true));
        }

        [Test]
        public void IsClickForCursor_NotWhileTheCursorIsMeantToBeFree()
        {
            // Menus and mini games free the cursor on purpose; their clicks count.
            Assert.IsFalse(PlayerController.IsClickForCursor(false, false, false));
            Assert.IsFalse(PlayerController.IsClickForCursor(false, true, false));
        }

        [Test]
        public void ShouldRelease_OnlyARequestWithoutAClick()
        {
            Assert.IsTrue(PointerLockButton.ShouldRelease(true, false));
            Assert.IsFalse(PointerLockButton.ShouldRelease(true, true));
            Assert.IsFalse(PointerLockButton.ShouldRelease(false, false));
            Assert.IsFalse(PointerLockButton.ShouldRelease(false, true));
        }

        [Test]
        public void BrowserPointerLock_DoesNothingInTheEditor()
        {
            Assert.IsFalse(BrowserPointerLock.IsAvailable);
            BrowserPointerLock.SetArmed(true, true);
            Assert.IsFalse(BrowserPointerLock.TakeRequest());
            Assert.IsFalse(BrowserPointerLock.IsLocked);
            BrowserPointerLock.Release();
            BrowserPointerLock.Request(); // the direct request (#3696) is silent here too
            Assert.IsFalse(BrowserPointerLock.IsLocked);
            BrowserPointerLock.SetArmed(false, false);
        }
    }
}
