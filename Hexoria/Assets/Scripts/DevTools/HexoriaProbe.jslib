// Only called by test builds (WebProbe.cs). Players' builds leave it out because nothing refers to it.
mergeInto(LibraryManager.library, {
  HexoriaProbeAnswer: function (json) { window.hexoriaProbe = UTF8ToString(json); }
});
