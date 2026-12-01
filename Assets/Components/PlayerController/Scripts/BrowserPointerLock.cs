using System.Runtime.InteropServices;
using UnityEngine;

namespace Player
{
    /**
     * Pointer lock that happens in the click itself, for the browser (WebGL, #3527).
     *
     * Browsers grant the pointer lock only while they handle a user input (a click, a
     * key). Unity sees a click one frame later and then waits for the next input event
     * to lock, so a menu button that starts the game needed a second click. Armed, the
     * plugin (Plugins/WebGL/PointerLock.jslib) asks for the lock in the browser's own
     * handler of the next left click on the canvas (armed for the pointer) or Enter
     * (armed for the keyboard) - the click that presses the button. PointerLockButton
     * arms it for the menu buttons that start the game, PlayerController while it waits
     * for the click that takes the cursor back.
     *
     * Unity's Cursor.lockState in the browser stays Locked when the browser lets go on
     * its own (Esc, focus lost) or refuses the lock - IsLocked asks the browser.
     *
     * Everywhere else (desktop, editor) every call does nothing: there Cursor.lockState
     * locks right away and is always right.
     */
    public static class BrowserPointerLock
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void BrowserPointerLock_Install();

        [DllImport("__Internal")]
        private static extern void BrowserPointerLock_SetArmed(int pointer, int key);

        [DllImport("__Internal")]
        private static extern int BrowserPointerLock_TakeRequest();

        [DllImport("__Internal")]
        private static extern int BrowserPointerLock_IsLocked();

        [DllImport("__Internal")]
        private static extern void BrowserPointerLock_Request();

        [DllImport("__Internal")]
        private static extern void BrowserPointerLock_Exit();

        public static bool IsAvailable => true;
#else
        private static void BrowserPointerLock_Install() { }

        private static void BrowserPointerLock_SetArmed(int pointer, int key) { }

        private static int BrowserPointerLock_TakeRequest() => 0;

        private static int BrowserPointerLock_IsLocked() => 0;

        private static void BrowserPointerLock_Request() { }

        private static void BrowserPointerLock_Exit() { }

        /// <summary>Only in a WebGL build - false in the editor and on the desktop.</summary>
        public static bool IsAvailable => false;
#endif

        private static bool s_Installed;

        /// <summary>Whether the browser has the pointer locked on the game's canvas right now.</summary>
        public static bool IsLocked => BrowserPointerLock_IsLocked() != 0;

        /// <summary>
        /// Arms (or disarms) the lock for the next left click on the canvas (pointer)
        /// and for the next Enter (key).
        /// </summary>
        public static void SetArmed(bool pointer, bool key)
        {
            if (!s_Installed)
            {
                s_Installed = true;
                BrowserPointerLock_Install();
            }

            BrowserPointerLock_SetArmed(pointer ? 1 : 0, key ? 1 : 0);
        }

        /// <summary>Whether an armed click / Enter asked for the lock since the last call. Clears it.</summary>
        public static bool TakeRequest() => BrowserPointerLock_TakeRequest() != 0;

        /// <summary>
        /// Asks the browser for the lock right now, outside a user input (#3696). Granted when
        /// the game itself let go before (e.g. for a mini game); otherwise the browser refuses
        /// quietly and the next click takes it (armed). Does nothing outside the browser.
        /// </summary>
        public static void Request() => BrowserPointerLock_Request();

        /// <summary>Gives the pointer back, e.g. when the armed click did not press the button after all.</summary>
        public static void Release() => BrowserPointerLock_Exit();
    }
}
