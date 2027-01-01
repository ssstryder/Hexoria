mergeInto(LibraryManager.library, {
  HexoriaLocation__deps: ['$stringToNewUTF8'],
  HexoriaPaste__deps: ['$stringToNewUTF8'],
  HexoriaLocation: function () { return stringToNewUTF8(window.location.href); },
  HexoriaPageLanguage: function () {
    try {
      var lang = window.localStorage.getItem("hexoria.page.language");
      return lang === "en" ? 0 : (lang === "pt" || lang === "pt-PT") ? 1 : -1;
    } catch (e) { return -1; }
  },
  HexoriaCopy: function (ptr, label) {
    var text = UTF8ToString(ptr), title = UTF8ToString(label);
    var manual = function () { window.prompt(title, text); };
    if (navigator.clipboard && navigator.clipboard.writeText)
      navigator.clipboard.writeText(text).catch(manual);
    else manual();
  },
  HexoriaPaste: function (label) {
    return stringToNewUTF8(window.prompt(UTF8ToString(label), "") || "");
  }
});
