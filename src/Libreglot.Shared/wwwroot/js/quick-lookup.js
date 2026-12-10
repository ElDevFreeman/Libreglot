// Quick lookup in the top bar (Components/QuickLookup.razor). Ctrl+K (⌘K) or "/" outside a text field opens it;
// in its field ↑/↓ move between the results and Enter opens the selected one, which the component handles (OnKey);
// Escape closes it and gives the focus back to the magnifier. Opening happens here, in the tap itself, so the field
// can take the focus right away: phones only open the on-screen keyboard for a focus inside the user's gesture.
let root = null;
let dotnet = null;

const trigger = () => root?.querySelector("[data-ql-trigger]");
const field = () => root?.querySelector("[data-ql-input]");
const isOpen = () => root?.hasAttribute("data-open") ?? false;
const typing = el => el?.closest?.("input, textarea, select, [contenteditable='true']");

function open() {
  root.setAttribute("data-open", "");
  field()?.focus({ preventScroll: true });
}

function onTriggerClick() {
  open();
}

function onFieldKey(e) {
  if (e.isComposing || e.altKey || e.ctrlKey || e.metaKey) return;
  if (e.key !== "ArrowDown" && e.key !== "ArrowUp" && e.key !== "Enter") return;
  e.preventDefault();
  dotnet?.invokeMethodAsync("OnKey", e.key);
}

function onWindowKey(e) {
  if (!root || e.isComposing) return;
  const shortcut = (e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey && e.key.toLowerCase() === "k";
  const slash = e.key === "/" && !e.ctrlKey && !e.metaKey && !e.altKey && !typing(e.target);
  if (shortcut || slash) {
    // Before the page's own keys (games type letters anywhere) and the browser's Ctrl+K search.
    e.preventDefault();
    e.stopImmediatePropagation();
    if (isOpen()) {
      field()?.focus();
      field()?.select();
    } else {
      trigger()?.click();
    }
    return;
  }
  if (e.key === "Escape" && isOpen()) {
    e.preventDefault();
    e.stopImmediatePropagation();
    close(true);
  }
}

// A click or tap outside (the sidebar too, which the dimmed backdrop doesn't cover) closes it, keeping the focus
// where the person put it.
function onPointerDown(e) {
  if (isOpen() && !root.contains(e.target)) close(false);
}

export function focusField() {
  field()?.focus({ preventScroll: true });
}

/** Closes the lookup; with the keyboard (Escape) the focus goes back to the magnifier. */
export function close(refocus) {
  if (!root) return;
  root.removeAttribute("data-open");
  if (refocus) trigger()?.focus();
  dotnet?.invokeMethodAsync("Close");
}

export function init(el, ref) {
  dispose();
  root = el;
  dotnet = ref;
  trigger()?.addEventListener("click", onTriggerClick);
  field()?.addEventListener("keydown", onFieldKey);
  window.addEventListener("keydown", onWindowKey, true);
  document.addEventListener("pointerdown", onPointerDown, true);
}

export function dispose() {
  trigger()?.removeEventListener("click", onTriggerClick);
  field()?.removeEventListener("keydown", onFieldKey);
  window.removeEventListener("keydown", onWindowKey, true);
  document.removeEventListener("pointerdown", onPointerDown, true);
  root = null;
  dotnet = null;
}
