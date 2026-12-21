mergeInto(LibraryManager.library, {
  EchoMaze_IsPointerLockBlocked: function () {
    if (typeof window === "undefined") return 0;
    if (window.__echoMazePointerLockBlocked) return 1;
    if (typeof document === "undefined" || typeof document.documentElement.requestPointerLock !== "function") return 1;
    return 0;
  }
});
