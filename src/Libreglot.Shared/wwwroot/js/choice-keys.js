// Page-wide answer keys for multiple-choice games (Picture Match, Listen & Pick, True or False): the keys passed to
// listen (e.g. "1".."4", "v", "ArrowLeft", "Enter") typed anywhere on the page are sent to OnKey, unless the focus is
// in a text field or a modifier is held. Letters are sent in lower case.
let callbacks = null;
let wanted = new Set();

export function listen(dotnet, keys) {
  callbacks = dotnet;
  wanted = new Set(keys.map(k => k.length === 1 ? k.toLowerCase() : k));
}

export function dispose() {
  callbacks = null;
  wanted = new Set();
}

document.addEventListener("keydown", e => {
  if (!callbacks || e.ctrlKey || e.metaKey || e.altKey || e.isComposing || e.repeat) return;
  const target = e.target;
  if (target?.closest?.("input, textarea, select, [contenteditable='true']")) return;

  const key = e.key.length === 1 ? e.key.toLowerCase() : e.key;
  if (!wanted.has(key)) return;

  // Enter on a focused button already clicks it.
  if (key === "Enter" && target?.closest?.("button, a")) return;

  e.preventDefault();
  callbacks.invokeMethodAsync("OnKey", key);
});
