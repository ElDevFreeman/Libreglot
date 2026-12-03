// YouTube player for the songs (IFrame Player API). Plays one lyric line at a time: seek, play, pause at its end.
let apiReady = null;
const players = new WeakMap();

function loadApi() {
  if (window.YT?.Player) return Promise.resolve();
  apiReady ??= new Promise((resolve, reject) => {
    const previous = window.onYouTubeIframeAPIReady;
    window.onYouTubeIframeAPIReady = () => { previous?.(); resolve(); };
    const script = document.createElement("script");
    script.src = "https://www.youtube.com/iframe_api";
    script.onerror = () => { apiReady = null; reject(new Error("No se pudo cargar YouTube.")); };
    document.head.appendChild(script);
  });
  return apiReady;
}

/** Puts a player inside host (an element Blazor leaves empty), cued at start (seconds). Resolves true when it can play. */
export async function create(host, videoId, callbacks, start) {
  dispose(host);
  await loadApi();
  const target = document.createElement("div");
  host.replaceChildren(target);
  return new Promise(resolve => {
    const state = { player: null, timer: 0, end: null, callbacks };
    players.set(host, state);
    state.player = new YT.Player(target, {
      videoId,
      width: "100%",
      height: "100%",
      playerVars: { start: Math.max(0, Math.floor(start ?? 0)), playsinline: 1, rel: 0, controls: 1, disablekb: 1, iv_load_policy: 3, origin: location.origin },
      events: {
        onReady: () => resolve(true),
        onError: e => { callbacks.invokeMethodAsync("OnPlayerError", e.data).catch(() => {}); resolve(false); },
        onStateChange: e => callbacks.invokeMethodAsync("OnPlayingChanged", e.data === YT.PlayerState.PLAYING).catch(() => {})
      }
    });
  });
}

/** Plays from start to end (seconds) and pauses there; end null plays on. */
export function playSegment(host, start, end, rate) {
  const s = players.get(host);
  if (!s?.player?.seekTo) return;
  clearInterval(s.timer);
  s.end = end;
  s.player.setPlaybackRate?.(rate);
  s.player.seekTo(Math.max(0, start), true);
  s.player.playVideo();
  if (end == null) return;
  s.timer = setInterval(() => {
    const t = s.player.getCurrentTime?.() ?? 0;
    if (t >= s.end) {
      clearInterval(s.timer);
      s.player.pauseVideo();
      s.callbacks.invokeMethodAsync("OnSegmentEnded").catch(() => {});
    }
  }, 50);
}

export function pause(host) {
  const s = players.get(host);
  if (!s) return;
  clearInterval(s.timer);
  s.player?.pauseVideo?.();
}

export function dispose(host) {
  const s = host && players.get(host);
  if (!s) return;
  clearInterval(s.timer);
  try { s.player?.destroy?.(); } catch { }
  players.delete(host);
}
