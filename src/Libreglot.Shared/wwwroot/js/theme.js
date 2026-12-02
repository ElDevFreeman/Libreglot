// Keep in sync with the inline script in App.razor (web) and index.html (MAUI), which applies the
// saved theme before Blazor starts so the page doesn't flash.
const DARK_KEY = "libreglot.theme.dark";
const LIGHT_THEME = "winter";
const DARK_THEME = "dracula";

export function isDark() {
  const saved = localStorage.getItem(DARK_KEY);
  return saved === null ? matchMedia("(prefers-color-scheme: dark)").matches : saved === "true";
}

// Resolves once the new theme is applied, so colors() reads the new values.
export function setDark(dark) {
  localStorage.setItem(DARK_KEY, String(dark));
  return applyAnimated(dark ? DARK_THEME : LIGHT_THEME, dark);
}

function apply(theme) {
  document.documentElement.dataset.theme = theme;
}

// Theme change animation, as in VisualFlowControlSystem: the new theme grows from the sun/moon as a
// circle with a wavy edge (View Transitions API). The switch is painted live on top (app.css), and
// the wave starts a bit later so both read as one gesture. Without support, or with "reduce motion",
// the theme changes directly.
const WAVE_MS = 1000, WAVE_DELAY_MS = 260, WAVE_FRAMES = 40, WAVE_SEGMENT = 24, WAVE_CRESTS = 9, WAVE_AMP = 34;

function applyAnimated(theme, toDark) {
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (!document.startViewTransition || reduce || theme === document.documentElement.dataset.theme) {
    apply(theme);
    return Promise.resolve();
  }

  const { x, y } = waveOrigin(toDark);
  const transition = document.startViewTransition(() => apply(theme));
  transition.ready.then(() => {
    document.documentElement.animate(waveFrames(x, y), {
      duration: WAVE_MS,
      delay: WAVE_DELAY_MS,
      fill: "both",
      easing: "linear",
      pseudoElement: "::view-transition-new(root)"
    });
    keepFramesUntil(transition, WAVE_DELAY_MS + WAVE_MS);
  }).catch(() => {});
  return transition.updateCallbackDone.catch(() => apply(theme));
}

// Center of the sun/moon in its final position: right when dark (moon), left when light (sun).
function waveOrigin(toDark) {
  const el = document.querySelector(".sky-switch__container");
  if (!el) return { x: innerWidth, y: 0 };
  const b = el.getBoundingClientRect();
  const half = b.height / 2;
  return { x: toDark ? b.right - half : b.left + half, y: b.top + half };
}

// Starts gently and reaches the farthest corner still moving, without dead time at the end.
const waveEase = p => p * p * (2 - p);

function waveFrames(cx, cy) {
  const w = innerWidth, h = innerHeight;
  // The farthest corner is covered on the last frame, when the crests have calmed down to zero.
  const reach = Math.hypot(Math.max(cx, w - cx), Math.max(cy, h - cy)) + 2;
  const points = Math.max(120, Math.ceil((2 * Math.PI * reach) / WAVE_SEGMENT));
  const frames = [];
  for (let f = 0; f <= WAVE_FRAMES; f++) {
    const p = f / WAVE_FRAMES;
    const base = waveEase(p) * reach;
    const amp = WAVE_AMP * Math.sin(Math.PI * p);
    const phase = p * Math.PI * 4;
    const pts = [];
    for (let i = 0; i < points; i++) {
      const a = (i / points) * Math.PI * 2;
      const r = Math.max(0, base + amp * Math.sin(a * WAVE_CRESTS + phase));
      pts.push(`${(cx + r * Math.cos(a)).toFixed(1)}px ${(cy + r * Math.sin(a)).toFixed(1)}px`);
    }
    frames.push({ clipPath: `polygon(${pts.join(",")})` });
  }
  return frames;
}

// The wave runs on the compositor. If the page requests no frames meanwhile, the browser can take
// hundreds of ms to notice it ended and the screen freezes on the last frame. Requesting a frame on
// every tick avoids that; if it still lags, the transition is skipped.
function keepFramesUntil(transition, ms) {
  let done = false;
  const start = performance.now();
  transition.finished.finally(() => { done = true; }).catch(() => {});
  (function tick(now) {
    if (done) return;
    if (now - start > ms + 150) {
      transition.skipTransition();
      return;
    }
    requestAnimationFrame(tick);
  })(start);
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
