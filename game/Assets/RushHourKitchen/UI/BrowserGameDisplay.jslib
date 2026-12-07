mergeInto(LibraryManager.library, {
  $RHKDisplay: { failed: false },
  RHK_DisplayPixelRatio: function () {
    var width = Module.canvas.getBoundingClientRect().width;
    return width > 0 ? Module.canvas.width / width : 1;
  },
  RHK_DisplayIsFullscreen: function () {
    return (document.fullscreenElement || document.webkitFullscreenElement) ? 1 : 0;
  },
  RHK_DisplayToggleFullscreen__deps: ['$RHKDisplay'],
  RHK_DisplayToggleFullscreen: function () {
    var active = document.fullscreenElement || document.webkitFullscreenElement;
    var target = active ? document : document.documentElement;
    var action = active ? (document.exitFullscreen || document.webkitExitFullscreen)
      : (target.requestFullscreen || target.webkitRequestFullscreen);
    var enabled = document.fullscreenEnabled !== undefined ? document.fullscreenEnabled : document.webkitFullscreenEnabled;
    if (!action || (!active && enabled === false)) return 0;
    try {
      var pending = action.call(target);
      if (pending && pending.catch) pending.catch(function () { RHKDisplay.failed = true; });
      return 1;
    } catch (error) { return 0; }
  },
  RHK_DisplayTakeFailure__deps: ['$RHKDisplay'],
  RHK_DisplayTakeFailure: function () {
    var failed = RHKDisplay.failed; RHKDisplay.failed = false; return failed ? 1 : 0;
  }
});
