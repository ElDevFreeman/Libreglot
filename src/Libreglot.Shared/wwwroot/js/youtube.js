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
    const state = { player: null, timer: 0, ticker: 0, tickMs: 250, end: null, callbacks };
    players.set(host, state);
    const tick = () => callbacks.invokeMethodAsync("OnTime", state.player?.getCurrentTime?.() ?? 0).catch(() => {});
    state.tick = tick;
    state.player = new YT.Player(target, {
      videoId,
      width: "100%",
      height: "100%",
      playerVars: { start: Math.max(0, Math.floor(start ?? 0)), playsinline: 1, rel: 0, controls: 1, disablekb: 1, iv_load_policy: 3, origin: location.origin },
      events: {
        onReady: () => resolve(true),
        onError: e => { callbacks.invokeMethodAsync("OnPlayerError", e.data).catch(() => {}); resolve(false); },
        onStateChange: e => {
          const playing = e.data === YT.PlayerState.PLAYING;
          state.playing = playing;
          clearInterval(state.ticker);
          // While it plays, tell the page where the video is (the timer next to the line, the karaoke).
          if (playing) state.ticker = setInterval(tick, state.tickMs);
          tick();
          callbacks.invokeMethodAsync("OnPlayingChanged", playing).catch(() => {});
        }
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

/** Where the video is now, in seconds. */
export function currentTime(host) {
  return players.get(host)?.player?.getCurrentTime?.() ?? 0;
}

/** Length of the video in seconds (0 until YouTube knows it). */
export function duration(host) {
  return players.get(host)?.player?.getDuration?.() ?? 0;
}

/** How often (ms) the page hears where the video is: often for the karaoke, less while practicing. */
export function setTickInterval(host, ms) {
  const s = players.get(host);
  if (!s) return;
  s.tickMs = ms;
  if (!s.playing) return;
  clearInterval(s.ticker);
  s.ticker = setInterval(s.tick, ms);
}

/** Scrolls container (position: relative) so the child with data-line="index" sits in its middle; the page doesn't move. */
export function centerLine(container, index) {
  const line = container?.querySelector(`[data-line="${index}"]`);
  if (!line) return;
  const top = line.offsetTop - (container.clientHeight - line.clientHeight) / 2;
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  container.scrollTo({ top, behavior: reduce ? "auto" : "smooth" });
}

const HIDDEN_KEY = "libreglot.songs.hiddenVideos";

function hiddenVideos() {
  try { return new Set(JSON.parse(localStorage.getItem(HIDDEN_KEY) ?? "[]")); } catch { return new Set(); }
}

/** Whether the learner hid this video (e.g. it shows the lyrics). Remembered per video. */
export function isVideoHidden(videoId) {
  return hiddenVideos().has(videoId);
}

export function setVideoHidden(videoId, hidden) {
  const ids = hiddenVideos();
  if (hidden) ids.add(videoId); else ids.delete(videoId);
  localStorage.setItem(HIDDEN_KEY, JSON.stringify([...ids]));
}

/** Destroys and recreates the player for the same video, cued at start. Resolves true when it can play. */
export function reload(host, videoId, callbacks, start) {
  return create(host, videoId, callbacks, start);
}

export function dispose(host) {
  const s = host && players.get(host);
  if (!s) return;
  clearInterval(s.timer);
  clearInterval(s.ticker);
  try { s.player?.destroy?.(); } catch { }
  players.delete(host);
}
