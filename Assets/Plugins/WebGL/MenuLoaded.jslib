// Tells the page (WebGLTemplates/HighwayPortrait) that the menu draws its first frame, so it can lift the loading cover.
mergeInto(LibraryManager.library, {
  HighwayMenuLoaded: function () { window.highwayMenuLoaded = true; }
});
