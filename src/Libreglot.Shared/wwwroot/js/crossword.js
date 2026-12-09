// Crossword cells hold one letter: whatever is typed replaces it (also on phones, where keydown says little).
export function focusCell(el) {
  if (!el) return;
  el.focus({ preventScroll: true });
  el.select();
  reveal(el);
}

const isCell = el => el?.matches?.("[data-crossword-cell]");

// Keeps the active cell in sight, above the on-screen keyboard (the visual viewport shrinks when it opens).
function reveal(el) {
  const view = window.visualViewport;
  const box = el.getBoundingClientRect();
  const top = view ? view.offsetTop : 0;
  const bottom = top + (view ? view.height : window.innerHeight);
  const left = view ? view.offsetLeft : 0;
  const right = left + (view ? view.width : window.innerWidth);
  const scroller = el.closest("[data-crossword-scroll]");
  const inScroller = !scroller || (() => {
    const s = scroller.getBoundingClientRect();
    return box.left >= s.left && box.right <= s.right;
  })();
  if (box.top >= top && box.bottom <= bottom && box.left >= left && box.right <= right && inScroller) return;
  el.scrollIntoView({ block: "center", inline: "nearest" });
}

document.addEventListener("focusin", e => {
  if (isCell(e.target)) e.target.select();
});

// When the keyboard opens (or closes) the focused cell may end up under it.
window.visualViewport?.addEventListener("resize", () => {
  const el = document.activeElement;
  if (isCell(el)) reveal(el);
});

// Capture runs before Blazor's handler, so it reads the trimmed value.
document.addEventListener("input", e => {
  if (!isCell(e.target)) return;
  const letters = [...e.target.value].filter(c => /\p{L}/u.test(c));
  e.target.value = letters.length ? letters[letters.length - 1].toUpperCase() : "";
}, true);

// On-screen keyboards often send keydown "Unidentified" (keyCode 229) instead of Backspace. Backspace in an empty
// cell is then only seen as beforeinput; it is passed on to the page's keydown handler (CrosswordPage.KeyAsync) as
// a Backspace so it goes back a cell, unless a real Backspace keydown already did that.
let backspaceKey = false;
document.addEventListener("keydown", e => { backspaceKey = e.key === "Backspace"; }, true);
document.addEventListener("keyup", () => { backspaceKey = false; }, true);

document.addEventListener("beforeinput", e => {
  const cell = e.target;
  if (!isCell(cell) || e.inputType !== "deleteContentBackward") return;
  const handled = backspaceKey;
  backspaceKey = false;
  if (cell.value !== "" || cell.readOnly) return;
  e.preventDefault();
  if (!handled) cell.dispatchEvent(new KeyboardEvent("keydown", { key: "Backspace", code: "Backspace", bubbles: true }));
}, true);
