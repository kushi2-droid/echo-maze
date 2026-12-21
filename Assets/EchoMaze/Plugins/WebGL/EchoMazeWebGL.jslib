mergeInto(LibraryManager.library, {
  EchoMaze_IsPointerLockBlocked: function () {
    if (typeof window === "undefined") return 0;
    if (window.__echoMazePointerLockBlocked) return 1;
    if (typeof document === "undefined" || typeof document.documentElement.requestPointerLock !== "function") return 1;
    return 0;
  },
  EchoMaze_IsTouchDevice: function () {
    if (typeof window === "undefined") return 0;
    var hasTouch = ("ontouchstart" in window) || (navigator.maxTouchPoints && navigator.maxTouchPoints > 0);
    var mobileUA = /Mobi|Android|iPhone|iPad|iPod/i.test(navigator.userAgent || "");
    return (hasTouch || mobileUA) ? 1 : 0;
  }
});
