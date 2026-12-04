// Word tiles that can be dragged into place, with the mouse or a finger (HTML drag and drop doesn't work on touch).
// Markup: a [data-tiles] root holding a [data-answer] zone; every tile has data-tile="its index". Dropping a tile in
// the answer calls OnTileDropped(tile, position); dropping a tile of the answer elsewhere calls it with null (back to
// the bank). A plain tap still clicks the tile.

const THRESHOLD = 6; // px the pointer moves before a press becomes a drag
let callbacks = null;
let press = null;
let drag = null;

export function init(dotnet) {
  callbacks = dotnet;
}

export function dispose() {
  callbacks = null;
  end();
}

document.addEventListener("pointerdown", e => {
  if (!callbacks || e.button > 0) return;
  const tile = e.target.closest?.("[data-tiles] [data-tile]");
  if (!tile || tile.disabled) return;
  const root = tile.closest("[data-tiles]");
  const answer = root.querySelector("[data-answer]");
  if (!answer) return;
  press = { tile, root, answer, x: e.clientX, y: e.clientY, id: e.pointerId };
});

window.addEventListener("pointermove", e => {
  if (!press || e.pointerId !== press.id) return;
  if (!drag) {
    if (Math.hypot(e.clientX - press.x, e.clientY - press.y) < THRESHOLD) return;
    start();
  }
  e.preventDefault();
  follow(e.clientX, e.clientY);
}, { passive: false });

window.addEventListener("pointerup", e => {
  if (!press || e.pointerId !== press.id) return;
  if (drag) {
    const { tile, answer } = press;
    const index = drag.index;
    const fromAnswer = answer.contains(tile);
    swallowClick();
    end();
    const id = Number(tile.dataset.tile);
    if (index !== null) callbacks?.invokeMethodAsync("OnTileDropped", id, index).catch(() => {});
    else if (fromAnswer) callbacks?.invokeMethodAsync("OnTileDropped", id, null).catch(() => {});
  }
  press = null;
});

window.addEventListener("pointercancel", () => { end(); press = null; });

function start() {
  const r = press.tile.getBoundingClientRect();
  const ghost = press.tile.cloneNode(true);
  ghost.removeAttribute("data-tile");
  ghost.classList.add("tile-ghost");
  Object.assign(ghost.style, { width: `${r.width}px`, height: `${r.height}px`, left: "0", top: "0" });
  document.body.appendChild(ghost);

  const caret = document.createElement("div");
  caret.className = "tile-caret";
  document.body.appendChild(caret);

  press.tile.classList.add("tile-dragging");
  // Center the ghost under the cursor horizontally; anchor it slightly above center vertically so it stays visible.
  drag = { ghost, caret, dx: r.width / 2, dy: r.height / 2, index: null };
}

function follow(x, y) {
  drag.ghost.style.transform = `translate(${x - drag.dx}px, ${y - drag.dy}px)`;
  const zone = press.answer.getBoundingClientRect();
  const near = 24;
  const inside = x > zone.left - near && x < zone.right + near && y > zone.top - near && y < zone.bottom + near;
  drag.index = inside ? place(x, y) : null;
  drag.caret.style.display = inside ? "block" : "none";
}

// Where the tile would go among the answer's other tiles, and the caret drawn in that gap.
function place(x, y) {
  const tiles = [...press.answer.querySelectorAll("[data-tile]")].filter(t => t !== press.tile);
  let index = tiles.length;
  for (let i = 0; i < tiles.length; i++) {
    const r = tiles[i].getBoundingClientRect();
    // A row below the pointer, or this row left of the tile's middle: it goes before this tile.
    if (y < r.top || (y <= r.bottom && x < r.left + r.width / 2)) { index = i; break; }
  }

  const caret = drag.caret.style;
  if (tiles.length === 0) {
    const zone = press.answer.getBoundingClientRect();
    const pad = parseFloat(getComputedStyle(press.answer).paddingLeft) || 0;
    const h = press.tile.getBoundingClientRect().height;
    Object.assign(caret, { left: `${zone.left + pad}px`, top: `${zone.top + (zone.height - h) / 2}px`, height: `${h}px` });
  } else if (index < tiles.length) {
    const r = tiles[index].getBoundingClientRect();
    Object.assign(caret, { left: `${r.left - 5}px`, top: `${r.top}px`, height: `${r.height}px` });
  } else {
    const r = tiles[tiles.length - 1].getBoundingClientRect();
    Object.assign(caret, { left: `${r.right + 2}px`, top: `${r.top}px`, height: `${r.height}px` });
  }
  return index;
}

function end() {
  if (!drag) return;
  drag.ghost.remove();
  drag.caret.remove();
  press?.tile.classList.remove("tile-dragging");
  drag = null;
}

// The click that follows a drag must not also add or remove the tile.
function swallowClick() {
  const stop = e => { e.stopPropagation(); e.preventDefault(); };
  window.addEventListener("click", stop, { capture: true, once: true });
  setTimeout(() => window.removeEventListener("click", stop, { capture: true }), 0);
}
