// The game's storage in the browser that does not depend on the page's URL (#3702), see
// BrowserStorage.cs. Unity keeps PlayerPrefs under a folder named after the page's URL, and
// itch.io serves every upload under a new one - localStorage belongs to the origin and stays.
// Every call catches its errors (storage blocked, quota): the game then falls back to PlayerPrefs.
var BrowserStoragePlugin = {
    BrowserStorage_IsAvailable: function () {
        try {
            var probe = 'PoliticalShift.__probe';
            window.localStorage.setItem(probe, '1');
            window.localStorage.removeItem(probe);
            return 1;
        } catch (e) {
            return 0;
        }
    },

    BrowserStorage_Get: function (key) {
        try {
            var value = window.localStorage.getItem(UTF8ToString(key));
            if (value === null) {
                return 0;
            }

            var size = lengthBytesUTF8(value) + 1;
            var buffer = _malloc(size);
            stringToUTF8(value, buffer, size);
            return buffer;
        } catch (e) {
            return 0;
        }
    },

    BrowserStorage_Set: function (key, value) {
        try {
            window.localStorage.setItem(UTF8ToString(key), UTF8ToString(value));
            return 1;
        } catch (e) {
            return 0;
        }
    },

    BrowserStorage_Delete: function (key) {
        try {
            window.localStorage.removeItem(UTF8ToString(key));
        } catch (e) {
        }
    }
};

mergeInto(LibraryManager.library, BrowserStoragePlugin);
