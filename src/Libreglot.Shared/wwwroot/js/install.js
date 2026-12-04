// Installing the web as an app (PWA). index.html keeps the browser's install prompt in window.libreglotInstallPrompt.
let callbacks = null;

export function state() {
  const standalone = matchMedia("(display-mode: standalone)").matches || navigator.standalone === true;
  const ua = navigator.userAgent;
  return {
    installed: standalone,
    canPrompt: !!window.libreglotInstallPrompt,
    ios: /iPad|iPhone|iPod/.test(ua) || (ua.includes("Mac") && navigator.maxTouchPoints > 1),
    android: /Android/.test(ua),
    windows: /Windows/.test(ua),
  };
}

export function listen(dotnet) {
  callbacks = dotnet;
}

export function dispose() {
  callbacks = null;
}

/** Shows the browser's install dialog. Returns true when the person accepted. */
export async function prompt() {
  const event = window.libreglotInstallPrompt;
  if (!event) return false;
  window.libreglotInstallPrompt = null;
  event.prompt();
  const choice = await event.userChoice;
  return choice.outcome === "accepted";
}

const changed = () => callbacks?.invokeMethodAsync("OnInstallChanged");
window.addEventListener("libreglot-installable", changed);
window.addEventListener("appinstalled", () => { window.libreglotInstallPrompt = null; changed(); });
