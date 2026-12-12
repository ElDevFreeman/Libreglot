// daisyUI tooltip for the sidebar icons ([data-tip] inside .sidebar) while it's minimized to an icon rail.
// The sidebar clips whatever overflows it, so a single tooltip lives on <body> and moves next to the hovered or
// keyboard-focused item. Items with data-tip-always (the author links) show it in the full sidebar too, above them.
let tip = null;

function element() {
  if (!tip) {
    tip = document.createElement("div");
    tip.className = "sidebar-tip tooltip tooltip-right";
    tip.setAttribute("aria-hidden", "true");
    document.body.appendChild(tip);
  }
  return tip;
}

const railShown = () =>
  document.documentElement.dataset.sidebar === "collapsed" && matchMedia("(min-width: 64rem)").matches;

function show(target) {
  const text = target.dataset.tip;
  const rail = railShown();
  if (!text || (!rail && !target.hasAttribute("data-tip-always"))) return hide();
  const r = target.getBoundingClientRect();
  const t = element();
  t.dataset.tip = text;
  t.classList.toggle("tooltip-right", rail);
  t.classList.toggle("tooltip-top", !rail);
  Object.assign(t.style, { left: `${r.left}px`, top: `${r.top}px`, width: `${r.width}px`, height: `${r.height}px` });
  t.classList.add("tooltip-open");
}

function hide() {
  tip?.classList.remove("tooltip-open");
}

const itemOf = node => node?.closest?.(".sidebar [data-tip]");

document.addEventListener("pointerover", e => {
  if (e.pointerType === "touch") return;
  const item = itemOf(e.target);
  item ? show(item) : hide();
});
document.addEventListener("focusin", e => {
  const item = itemOf(e.target);
  item && item.matches(":focus-visible") ? show(item) : hide();
});
document.addEventListener("focusout", hide);
document.addEventListener("click", hide);
addEventListener("scroll", hide, true);
addEventListener("resize", hide);

export function init() {
  element();
}
