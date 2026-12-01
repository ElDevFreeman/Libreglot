// Keep in sync with the inline script in App.razor (web) and index.html (MAUI), which applies the
// saved theme before Blazor starts so the page doesn't flash.
const LIGHT_KEY = "libreglot.theme.light";
const DARK_KEY = "libreglot.theme.dark";
const DEFAULT_LIGHT = "corporate";
const DARK_THEME = "dracula";

export function get() {
  const saved = localStorage.getItem(DARK_KEY);
  return {
    light: localStorage.getItem(LIGHT_KEY) ?? DEFAULT_LIGHT,
    dark: saved === null ? matchMedia("(prefers-color-scheme: dark)").matches : saved === "true"
  };
}

export function set(light, dark) {
  localStorage.setItem(LIGHT_KEY, light);
  localStorage.setItem(DARK_KEY, String(dark));
  document.documentElement.dataset.theme = dark ? DARK_THEME : light;
}
