// Pointer lock inside the browser's own input handler (#3527), see BrowserPointerLock.cs.
//
// Browsers grant requestPointerLock() only while a user input (click, key) is being
// handled. Unity reacts to a click one frame later and then waits for the next input
// event, so a menu button that starts the game used to need a second click. Armed by
// the button the pointer is over (or the selected one for Enter), the next left click /
// Enter asks for the lock right here, in the same click that presses the button.
var BrowserPointerLockPlugin = {
    $BrowserPointerLockState: {
        installed: false,
        armedPointer: false,
        armedKey: false,
        requested: false
    },

    BrowserPointerLock_Install: function () {
        var state = BrowserPointerLockState;
        if (state.installed) {
            return;
        }

        state.installed = true;

        var request = function () {
            var canvas = Module['canvas'];
            if (!canvas || !canvas.requestPointerLock || document.pointerLockElement === canvas) {
                return;
            }

            state.requested = true;
            try {
                var result = canvas.requestPointerLock();
                if (result && typeof result.catch === 'function') {
                    // Newer browsers return a promise - a refusal is not an error here,
                    // the game then shows "click to play".
                    result.catch(function () {});
                }
            } catch (e) {
            }
        };

        // Capture phase on window: runs before Unity's own handlers, still inside the event.
        window.addEventListener('mouseup', function (event) {
            if (state.armedPointer && event.button === 0 && event.target === Module['canvas']) {
                request();
            }
        }, true);

        window.addEventListener('keydown', function (event) {
            if (state.armedKey && !event.repeat && (event.key === 'Enter' || event.code === 'NumpadEnter')) {
                request();
            }
        }, true);
    },

    BrowserPointerLock_SetArmed: function (pointer, key) {
        BrowserPointerLockState.armedPointer = pointer !== 0;
        BrowserPointerLockState.armedKey = key !== 0;
    },

    BrowserPointerLock_TakeRequest: function () {
        var requested = BrowserPointerLockState.requested;
        BrowserPointerLockState.requested = false;
        return requested ? 1 : 0;
    },

    BrowserPointerLock_IsLocked: function () {
        var canvas = Module['canvas'];
        return canvas && document.pointerLockElement === canvas ? 1 : 0;
    },

    // The game takes the pointer back by itself (#3696), e.g. after a mini game that freed it.
    // Outside a user input the browser grants this only when the page itself let go with
    // exitPointerLock() - otherwise it refuses, quietly here, and the game shows "click to play".
    BrowserPointerLock_Request: function () {
        var canvas = Module['canvas'];
        if (!canvas || !canvas.requestPointerLock || document.pointerLockElement === canvas) {
            return;
        }

        try {
            var result = canvas.requestPointerLock();
            if (result && typeof result.catch === 'function') {
                result.catch(function () {});
            }
        } catch (e) {
        }
    },

    BrowserPointerLock_Exit: function () {
        if (document.pointerLockElement && document.exitPointerLock) {
            document.exitPointerLock();
        }
    }
};

autoAddDeps(BrowserPointerLockPlugin, '$BrowserPointerLockState');
mergeInto(LibraryManager.library, BrowserPointerLockPlugin);
