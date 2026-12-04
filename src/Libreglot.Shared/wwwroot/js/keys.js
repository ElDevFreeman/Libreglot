// Page-wide typing for games played with on-screen keys (Word Scramble, the vocabulary practice): letters, Backspace
// and Enter typed anywhere on the page are sent to OnKey, unless the focus is in a text field or a modifier is held.
// The arrow keys move the focus between the on-screen keys ([data-letter]) and Space presses the focused one.
let callbacks = null;

export function listen(dotnet) {
  callbacks = dotnet;
}

export function dispose() {
  callbacks = null;
}

const enabledKeys = () => [...document.querySelectorAll("button[data-letter]")].filter(b => !b.disabled && b.offsetParent);

/** The nearest enabled key from `from` in the arrow's direction (rows wrap like reading order for left/right). */
function nextKey(from, key) {
  const keys = enabledKeys();
  if (keys.length === 0) return null;
  if (!from || !keys.includes(from)) return keys[0];
  const i = keys.indexOf(from);
  if (key === "ArrowRight") return keys[(i + 1) % keys.length];
  if (key === "ArrowLeft") return keys[(i - 1 + keys.length) % keys.length];
  const a = from.getBoundingClientRect();
  const down = key === "ArrowDown";
  let best = null, bestScore = Infinity;
  for (const k of keys) {
    const b = k.getBoundingClientRect();
    const dy = down ? b.top - a.top : a.top - b.top;
    if (dy < a.height / 2) continue;
    const score = dy * 10 + Math.abs(b.left - a.left);
    if (score < bestScore) { best = k; bestScore = score; }
  }
  return best ?? from;
}

/** After a key is used it's disabled: keep the focus on the key that took its place in the row. */
function refocus(index) {
  setTimeout(() => {
    const active = document.activeElement;
    if (active && active !== document.body && active.isConnected && !active.disabled) return;
    const keys = enabledKeys();
    if (keys.length > 0) keys[Math.min(index, keys.length - 1)].focus();
  }, 60);
}

document.addEventListener("keydown", e => {
  if (!callbacks || e.ctrlKey || e.metaKey || e.altKey || e.isComposing) return;
  const target = e.target;
  if (target?.closest?.("input, textarea, select, [contenteditable='true']")) return;

  const key = e.key;
  const onKey = target?.closest?.("button[data-letter]");

  if (key.startsWith("Arrow")) {
    const next = nextKey(onKey, key);
    if (!next) return;
    e.preventDefault();
    next.focus();
    return;
  }

  if ((key === " " || (key === "Enter" && onKey?.dataset.letter === "choice")) && onKey) {
    e.preventDefault();
    const index = enabledKeys().indexOf(onKey);
    onKey.click();
    refocus(index);
    return;
  }

  const letter = key.length === 1 && key !== " ";
  if (!letter && key !== "Backspace" && key !== "Enter") return;

  // Enter or Space on a focused button already clicks it (except on the letter tiles: there they're typing).
  if ((key === "Enter" || key === " ") && target?.closest?.("button:not([data-letter]), a")) return;

  e.preventDefault();
  if (onKey && letter) refocus(enabledKeys().indexOf(onKey));
  callbacks.invokeMethodAsync("OnKey", key);
});
