// Crossword cells hold one letter: whatever is typed replaces it (also on phones, where keydown says little).
export function focusCell(el) {
  el?.focus();
  el?.select();
}

const isCell = el => el?.matches?.("[data-crossword-cell]");

document.addEventListener("focusin", e => {
  if (isCell(e.target)) e.target.select();
});

// Capture runs before Blazor's handler, so it reads the trimmed value.
document.addEventListener("input", e => {
  if (!isCell(e.target)) return;
  const letters = [...e.target.value].filter(c => /\p{L}/u.test(c));
  e.target.value = letters.length ? letters[letters.length - 1].toUpperCase() : "";
}, true);
