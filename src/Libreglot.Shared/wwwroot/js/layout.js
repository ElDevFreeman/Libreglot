// Sidebar minimized to an icon rail on large screens. Keep in sync with the inline script in App.razor (web)
// and index.html (MAUI), which applies the saved state before Blazor starts so the layout doesn't jump.
const KEY = "libreglot.sidebar.collapsed";

export function setCollapsed(collapsed) {
  localStorage.setItem(KEY, String(collapsed));
  if (collapsed) document.documentElement.dataset.sidebar = "collapsed";
  else delete document.documentElement.dataset.sidebar;
}

export function isCollapsed() {
  return document.documentElement.dataset.sidebar === "collapsed";
}
