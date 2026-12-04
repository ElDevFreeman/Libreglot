// Keyboard flow of the exercises: an element marked [data-autofocus] takes the focus when it appears (the answer
// field, then "Siguiente" once answered, so Enter checks and Enter moves on). When the focused element goes away
// (the next exercise), the focus returns to the first [data-autofocus] that can be typed in.
// A textarea marked [data-enter-check] checks with Enter (Shift+Enter is a new line) by clicking button[data-check].
let observer = null;
// The Enter that checked an answer must not also press "Siguiente", which takes the focus while that key is down.
let enterDown = false;
let guarded = null;

const usable = el =>
  el.isConnected && !el.disabled && !el.readOnly && el.offsetParent !== null && !el.closest("[inert], .drawer-side");

function focus(el) {
  if (document.activeElement === el) return;
  if (enterDown && el.matches("button")) guarded = el;
  el.focus({ preventScroll: true });
}

function settle(added) {
  const fresh = added.filter(usable);
  if (fresh.length > 0) return focus(fresh[fresh.length - 1]);
  // Only when the focused element went away (the next exercise), not when the person left the field on purpose.
  if (!last || last.isConnected) return;
  last = null;
  const first = [...document.querySelectorAll("[data-autofocus]")].find(usable);
  if (first) focus(first);
}

let last = null;
document.addEventListener("focusin", e => { last = e.target; });

export function init() {
  if (observer) return;
  observer = new MutationObserver(records => {
    const added = [];
    for (const r of records)
      for (const node of r.addedNodes) {
        if (node.nodeType !== 1) continue;
        if (node.matches("[data-autofocus]")) added.push(node);
        added.push(...node.querySelectorAll("[data-autofocus]"));
      }
    settle(added);
  });
  observer.observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["readonly", "disabled"] });
  settle([...document.querySelectorAll("[data-autofocus]")]);
}

document.addEventListener("keydown", e => {
  if (e.key !== "Enter") return;
  if (e.repeat || (guarded && e.target === guarded)) {
    if (e.target?.matches?.("button")) e.preventDefault();
    return;
  }
  enterDown = true;
  if (!e.shiftKey && !e.isComposing && e.target?.matches?.("textarea[data-enter-check]")) {
    e.preventDefault();
    document.querySelector("button[data-check]:not(:disabled)")?.click();
  }
}, true);

for (const type of ["keypress", "keyup"])
  document.addEventListener(type, e => {
    if (e.key !== "Enter") return;
    if (guarded && e.target === guarded) e.preventDefault();
    if (type === "keyup") {
      enterDown = false;
      guarded = null;
    }
  }, true);
