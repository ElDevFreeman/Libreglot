// Page-wide typing for games played with on-screen keys (Word Scramble): letters, Backspace and Enter typed anywhere
// on the page are sent to OnKey, unless the focus is in a text field or a modifier is held.
let callbacks = null;

export function listen(dotnet) {
  callbacks = dotnet;
}

export function dispose() {
  callbacks = null;
}

document.addEventListener("keydown", e => {
  if (!callbacks || e.ctrlKey || e.metaKey || e.altKey || e.isComposing) return;
  const target = e.target;
  if (target?.closest?.("input, textarea, select, [contenteditable='true']")) return;

  const key = e.key;
  const letter = key.length === 1;
  if (!letter && key !== "Backspace" && key !== "Enter") return;

  // Enter or Space on a focused button already clicks it (except on the letter tiles: there they're typing).
  if ((key === "Enter" || key === " ") && target?.closest?.("button:not([data-letter]), a")) return;

  e.preventDefault();
  callbacks.invokeMethodAsync("OnKey", key);
});
