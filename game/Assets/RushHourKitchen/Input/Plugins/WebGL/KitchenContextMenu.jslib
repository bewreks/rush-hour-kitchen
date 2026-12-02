mergeInto(LibraryManager.library, {
  $RHKContextMenu: { target: null, listener: null, decision: false },
  RHK_InstallContextMenuGuard__deps: ['$RHKContextMenu'],
  RHK_InstallContextMenuGuard: function (targetPointer) {
    if (RHKContextMenu.listener) Module.canvas.removeEventListener('contextmenu', RHKContextMenu.listener, true);
    RHKContextMenu.target = UTF8ToString(targetPointer);
    RHKContextMenu.listener = function (event) {
      var rect = Module.canvas.getBoundingClientRect();
      var x = (event.clientX - rect.left) * Module.canvas.width / rect.width;
      var y = (rect.bottom - event.clientY) * Module.canvas.height / rect.height;
      RHKContextMenu.decision = false;
      // SendMessage is synchronous: C# tests the actual pointer against the live UI Toolkit panel.
      Module.SendMessage(RHKContextMenu.target, 'QueryContextMenu', JSON.stringify({x:x,y:y}));
      if (RHKContextMenu.decision) event.preventDefault();
      else event.stopImmediatePropagation(); // Keep Unity's broad canvas handlers from cancelling UI's native menu.
    };
    Module.canvas.addEventListener('contextmenu', RHKContextMenu.listener, true);
  },
  RHK_SetContextMenuDecision__deps: ['$RHKContextMenu'],
  RHK_SetContextMenuDecision: function (decision) { RHKContextMenu.decision = decision !== 0; },
  RHK_RemoveContextMenuGuard__deps: ['$RHKContextMenu'],
  RHK_RemoveContextMenuGuard: function (targetPointer) {
    if (RHKContextMenu.target !== UTF8ToString(targetPointer)) return;
    if (RHKContextMenu.listener) Module.canvas.removeEventListener('contextmenu', RHKContextMenu.listener, true);
    RHKContextMenu.listener = null; RHKContextMenu.target = null; RHKContextMenu.decision = false;
  }
});
