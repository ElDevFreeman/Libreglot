// Keyboard of the Dictation page. The answer is typed one word per slot (input[data-slot]):
//   Space        next slot (on the last one it checks)      Backspace on an empty slot: back to the previous one
//   Enter        check                                      Ctrl alone: replay the audio (Ctrl + Shift: slower)
//   Ctrl+Space   hint: next letter of the current word      Ctrl+Enter: show the answer
// On-screen keyboards (Android sends keyCode 229 / key "Unidentified" instead of Space and Backspace) drive the slots
// through "input" and "beforeinput" instead: a typed space moves on, deleting in an empty slot goes back.
// Once checked (no slot focused): Enter or Space go to the next phrase (also on the focused "Siguiente",
// button[data-next]) and R tries the same one again. On other focused buttons Enter and Space keep their native click. Every action is sent to the page's OnKey; it ignores what doesn't
// apply to its state. js/autofocus.js keeps guarding the Enter that checked so it doesn't also press "Siguiente".
// A complete word is read-only (the page locks it, like the crossword): moving between slots skips it, and the first
// Space right after the page jumped past it is swallowed, so finishing a word with a habitual Space doesn't skip one.
let callbacks = null;
let ctrlAlone = false;
let ctrlShift = false;
// A Space that checked the answer must not also click "Siguiente", which takes the focus while it is down
// (buttons click on the keyup of Space).
let spaceChecked = false;
// The slot the page moved to by itself after locking a complete word, until something is typed.
let advancedTo = null;

const send = action => callbacks?.invokeMethodAsync("OnKey", action);

function slot(i) {
  return document.querySelector(`input[data-slot="${i}"]`);
}

/** The nearest slot after (step 1) or before (step -1) slot i that is still open (not a locked word). */
function openSlot(i, step) {
  for (let j = i + step, s = slot(j); s; j += step, s = slot(j)) {
    if (!s.readOnly && !s.disabled) return s;
  }
  return null;
}

/** Whether this Space only confirms the automatic move to the slot (once). */
function justAdvanced(input) {
  const swallow = advancedTo === input && input.value.trim() === "";
  advancedTo = null;
  return swallow;
}

function moveTo(input) {
  if (!input || input.disabled) return;
  input.focus();
  const end = input.value.length;
  input.setSelectionRange(end, end);
}

function onKeyDown(e) {
  if (!callbacks || e.isComposing) return;

  if (e.key === "Control") {
    if (!e.repeat) { ctrlAlone = true; ctrlShift = e.shiftKey; }
    return;
  }
  if (e.key === "Shift" && e.ctrlKey) { ctrlShift = true; return; }
  ctrlAlone = false;
  if (e.altKey || e.metaKey) return;

  if (e.ctrlKey) {
    if (e.code === "Space" || e.key === " ") { e.preventDefault(); if (!e.repeat) send("hint"); }
    else if (e.key === "Enter") { e.preventDefault(); if (!e.repeat) send("answer"); }
    return;
  }

  const target = e.target;
  const input = target?.closest?.("input[data-slot]");
  if (input) {
    const i = Number(input.dataset.slot);
    if (e.key === " ") {
      e.preventDefault();
      if (justAdvanced(input)) return;
      const next = openSlot(i, 1);
      if (next) moveTo(next);
      else if (!e.repeat) { spaceChecked = true; send("check"); }
    } else if (e.key === "Enter") {
      e.preventDefault();
      if (!e.repeat) send("check");
    } else if (e.key === "Backspace" && (input.value === "" || input.readOnly)) {
      e.preventDefault();
      moveTo(openSlot(i, -1));
    }
    return;
  }

  if (target?.closest?.("input, textarea, select, [contenteditable='true']") || e.repeat) return;
  if (e.key === " " && spaceChecked) { e.preventDefault(); return; }
  if (e.key === "r" || e.key === "R") { e.preventDefault(); send("retry"); return; }
  if ((e.key === "Enter" || e.key === " ") && (target?.closest?.("button[data-next]") || !target?.closest?.("button, a"))) {
    e.preventDefault();
    send("next");
  }
}

/** Soft keyboards: a space typed (or a word autocompleted with its space) moves to the next slot or checks. */
function onInput(e) {
  const input = e.target?.closest?.("input[data-slot]");
  if (!callbacks || !input) return;
  if (!/\s/.test(input.value)) { if (advancedTo === input) advancedTo = null; return; }
  const [first, ...rest] = input.value.split(/\s+/);
  const skipped = !first && !rest.join("") && justAdvanced(input);
  // Runs in the capture phase, before Blazor reads the value: the slot keeps only the word before the space.
  input.value = first;
  if (skipped) return;
  const i = Number(input.dataset.slot);
  const next = openSlot(i, 1);
  const carried = rest.join("");
  if (next) {
    moveTo(next);
    if (carried) {
      next.value = carried;
      next.dispatchEvent(new Event("input", { bubbles: true }));
    }
  } else if (first) {
    send("check");
  }
}

/** Soft keyboards: Backspace in an empty slot (no usable keydown) goes back to the previous one. */
function onBeforeInput(e) {
  const input = e.target?.closest?.("input[data-slot]");
  if (!callbacks || !input || e.inputType !== "deleteContentBackward" || (input.value !== "" && !input.readOnly)) return;
  const i = Number(input.dataset.slot);
  e.preventDefault();
  moveTo(openSlot(i, -1));
}

function onKeyUp(e) {
  if (e.key === " " && spaceChecked) {
    spaceChecked = false;
    if (e.target?.closest?.("button")) e.preventDefault();
    return;
  }
  if (e.key !== "Control") return;
  if (ctrlAlone) send(ctrlShift ? "slow" : "play");
  ctrlAlone = false;
  ctrlShift = false;
}

function onPointer() {
  ctrlAlone = false;
}

export function listen(dotnet) {
  if (!callbacks) {
    document.addEventListener("keydown", onKeyDown, true);
    document.addEventListener("keyup", onKeyUp, true);
    document.addEventListener("pointerdown", onPointer, true);
    document.addEventListener("input", onInput, true);
    document.addEventListener("beforeinput", onBeforeInput, true);
  }
  callbacks = dotnet;
}

/** Puts the caret at the end of a slot (after a hint filled it in, or after the word before it was completed). */
export function focusSlot(i, advanced = false) {
  const input = slot(i);
  moveTo(input);
  advancedTo = advanced ? input : null;
}

export function dispose() {
  document.removeEventListener("keydown", onKeyDown, true);
  document.removeEventListener("keyup", onKeyUp, true);
  document.removeEventListener("pointerdown", onPointer, true);
  document.removeEventListener("input", onInput, true);
  document.removeEventListener("beforeinput", onBeforeInput, true);
  callbacks = null;
}
