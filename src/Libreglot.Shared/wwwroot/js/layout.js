// Sidebar visibility on large screens. Keep in sync with the inline script in App.razor (web) and
// index.html (MAUI), which applies the saved state before Blazor starts so the layout doesn't jump.
const KEY = "libreglot.sidebar.hidden";

export function setHidden(hidden) {
  localStorage.setItem(KEY, String(hidden));
  if (hidden) document.documentElement.dataset.sidebar = "hidden";
  else delete document.documentElement.dataset.sidebar;
}

export function isHidden() {
  return document.documentElement.dataset.sidebar === "hidden";
}
