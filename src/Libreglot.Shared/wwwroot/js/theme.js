// Keep in sync with the inline script in App.razor (web) and index.html (MAUI), which applies the
// saved theme before Blazor starts so the page doesn't flash.
const DARK_KEY = "libreglot.theme.dark";
const LIGHT_THEME = "winter";
const DARK_THEME = "dracula";

export function isDark() {
  const saved = localStorage.getItem(DARK_KEY);
  return saved === null ? matchMedia("(prefers-color-scheme: dark)").matches : saved === "true";
}

export function setDark(dark) {
  localStorage.setItem(DARK_KEY, String(dark));
  document.documentElement.dataset.theme = dark ? DARK_THEME : LIGHT_THEME;
}

// daisyUI colors are oklch(); native title bars need hex. A canvas does the conversion.
function toHex(color) {
  const ctx = Object.assign(document.createElement("canvas"), { width: 1, height: 1 }).getContext("2d");
  ctx.fillStyle = color;
  ctx.fillRect(0, 0, 1, 1);
  const [r, g, b] = ctx.getImageData(0, 0, 1, 1).data;
  return "#" + [r, g, b].map(v => v.toString(16).padStart(2, "0")).join("");
}

export function colors() {
  const style = getComputedStyle(document.documentElement);
  return {
    background: toHex(style.getPropertyValue("--color-base-100").trim()),
    primary: toHex(style.getPropertyValue("--color-primary").trim()),
    foreground: toHex(style.getPropertyValue("--color-base-content").trim())
  };
}
