// Keyboard and touch shortcuts of the song practice (Pages/Songs/SongPage.razor). Actions go to OnKey; the page
// ignores the ones that don't apply right now (karaoke, a checked line, another kind of exercise).
//   Ctrl alone            listen to the line (pause while it plays)     Ctrl + Shift   slower
//   Ctrl + Space          hint                                          Alt + ← / →    previous / next line
//   1-4                   pick an option (Choose the word)              Enter          check (Order the words)
//   Esc                   pause                                         V              show or hide the video
//   after checking:       Enter / Space next line, R listen again
// Ctrl alone counts on its keyup, only when no other key or click came in between, so Ctrl+C and friends still work.
// Phones: swiping the exercise card left or right moves to the next or previous line.
let callbacks = null;
let ctrlAlone = false;
let ctrlShift = false;
let swipe = null;

const SWIPE_MIN = 70;

const send = action => callbacks?.invokeMethodAsync("OnKey", action).catch(() => { });
const typing = target => !!target?.closest?.("input, textarea, select, [contenteditable='true']");

function onKeyDown(e) {
  if (!callbacks || e.isComposing) return;

  if (e.key === "Control") {
    ctrlAlone = !e.repeat || ctrlAlone;
    ctrlShift = e.shiftKey;
    return;
  }
  if (e.key === "Shift" && e.ctrlKey) { ctrlShift = true; return; }
  ctrlAlone = false;

  if (e.ctrlKey && !e.altKey && !e.metaKey && (e.code === "Space" || e.key === " ")) {
    e.preventDefault();
    if (!e.repeat) send("hint");
    return;
  }
  if (e.altKey && !e.ctrlKey && !e.metaKey && (e.key === "ArrowLeft" || e.key === "ArrowRight")) {
    e.preventDefault();
    if (!e.repeat) send(e.key === "ArrowLeft" ? "prev" : "skip");
    return;
  }
  if (e.ctrlKey || e.altKey || e.metaKey) return;

  if (e.key === "Escape") { send("pause"); return; }
  if (typing(e.target)) return; // Enter in the fields is handled by the page itself.

  const onButton = !!e.target?.closest?.("button, a, [role='button'], summary");
  if (/^[1-4]$/.test(e.key)) { e.preventDefault(); send(`option${e.key}`); return; }
  if (e.key === "v" || e.key === "V") { e.preventDefault(); send("video"); return; }
  if (e.key === "r" || e.key === "R") { e.preventDefault(); send("again"); return; }
  // Enter or Space on a focused button clicks it already ("Siguiente" takes the focus after checking).
  if ((e.key === "Enter" || e.key === " ") && !onButton) {
    e.preventDefault();
    if (!e.repeat) send(e.key === "Enter" ? "enter" : "space");
  }
}

function onKeyUp(e) {
  if (e.key !== "Control") return;
  if (ctrlAlone) send(ctrlShift ? "slow" : "play");
  ctrlAlone = false;
  ctrlShift = false;
}

function cancelCtrl() { ctrlAlone = false; }

function onTouchStart(e) {
  const card = e.target?.closest?.("[data-swipe-lines]");
  // Text fields and the draggable word tiles keep their own gestures.
  if (!card || e.touches.length !== 1 || typing(e.target) || e.target.closest("[data-tile]")) { swipe = null; return; }
  const t = e.touches[0];
  swipe = { x: t.clientX, y: t.clientY, at: Date.now() };
}

function onTouchEnd(e) {
  if (!swipe) return;
  const t = e.changedTouches[0];
  const dx = t.clientX - swipe.x;
  const dy = t.clientY - swipe.y;
  const quick = Date.now() - swipe.at < 700;
  swipe = null;
  if (quick && Math.abs(dx) >= SWIPE_MIN && Math.abs(dx) > Math.abs(dy) * 2) send(dx < 0 ? "skip" : "prev");
}

export function listen(dotnet) {
  dispose();
  callbacks = dotnet;
  document.addEventListener("keydown", onKeyDown);
  document.addEventListener("keyup", onKeyUp);
  document.addEventListener("pointerdown", cancelCtrl, true);
  window.addEventListener("blur", cancelCtrl);
  document.addEventListener("wheel", cancelCtrl, { passive: true });
  document.addEventListener("touchstart", onTouchStart, { passive: true });
  document.addEventListener("touchend", onTouchEnd, { passive: true });
}

export function dispose() {
  callbacks = null;
  document.removeEventListener("keydown", onKeyDown);
  document.removeEventListener("keyup", onKeyUp);
  document.removeEventListener("pointerdown", cancelCtrl, true);
  window.removeEventListener("blur", cancelCtrl);
  document.removeEventListener("wheel", cancelCtrl);
  document.removeEventListener("touchstart", onTouchStart);
  document.removeEventListener("touchend", onTouchEnd);
}
