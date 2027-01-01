mergeInto(LibraryManager.library, {
  HexoriaStoreRead__deps: ['$stringToNewUTF8'],
  HexoriaStoreRead: function (name) {
    try { return stringToNewUTF8(window.localStorage.getItem(UTF8ToString(name)) || ""); } catch (e) { return stringToNewUTF8(""); }
  },
  HexoriaStoreWrite: function (name, text) {
    var key = UTF8ToString(name), value = UTF8ToString(text);
    try { if (value) window.localStorage.setItem(key, value); else window.localStorage.removeItem(key); return 1; } catch (e) { return 0; }
  },
  HexoriaPageProfile__deps: ['$stringToNewUTF8'],
  HexoriaPageProfile: function () { return stringToNewUTF8((window.hexoriaPage && window.hexoriaPage.profile) || ""); },
  HexoriaPageRoom: function (code) { if (window.hexoriaPage) window.hexoriaPage.room(UTF8ToString(code)); },
  HexoriaPageFarewell: function (url, token) { if (window.hexoriaPage) window.hexoriaPage.farewell(UTF8ToString(url), UTF8ToString(token)); }
});
