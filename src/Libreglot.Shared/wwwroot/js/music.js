// Background music stations: the generated lo-fi (lofi.js, built in, 0 KB), YouTube stations streamed through a
// hidden IFrame player (built-in ones plus URLs the learner pastes), and lo-fi packs with free licenses listed in
// music/catalog.json that are only downloaded on request and then play offline from the Cache Storage.
// Every station steps back while a voice plays (lofi.js duck()).
import * as lofi from "./lofi.js";

const ENABLED_KEY = "libreglot:music";
const STATION_KEY = "libreglot:music:station";
const CUSTOM_KEY = "libreglot:music:custom";
const CACHE = "libreglot-music";
const CATALOG_URL = "./_content/Libreglot.Shared/music/catalog.json";
const VOLUME = 0.35;
const DUCKED = 0.22;
const DEFAULT_STATION = "lofi";

const BUILT_IN = [
  { id: "lofi", kind: "generated", name: "Lo-fi Libreglot", detail: "Generada en vivo · sin conexión" },
  { id: "yt-sF80I-TQiW0", kind: "youtube", name: "90's Chill Lofi · Lofi Rain", detail: "The Japanese Town · YouTube", videoId: "sF80I-TQiW0" },
  // Embeddable lo-fi channels (checked with YouTube's oEmbed); they play through YouTube's own player, never downloaded.
  { id: "yt-lTRiuFIWV54", kind: "youtube", name: "1 A.M Study Session", detail: "Lofi Girl · YouTube", videoId: "lTRiuFIWV54" },
  { id: "yt-7NOSDKb0HlU", kind: "youtube", name: "Lofi hip hop radio", detail: "Chillhop Music · YouTube", videoId: "7NOSDKb0HlU" },
  { id: "yt-DWcJFNfaw9c", kind: "youtube", name: "Beats to sleep/chill to", detail: "Lofi Girl · YouTube", videoId: "DWcJFNfaw9c" },
  { id: "yt-4xDzrJKXOOY", kind: "youtube", name: "Synthwave radio", detail: "Lofi Girl · YouTube", videoId: "4xDzrJKXOOY" }
];

// iOS (Safari and home-screen PWAs) ignores the volume of media elements (it always reads 1) and YouTube's
// setVolume, so a station there can't step back: it pauses while a voice plays instead, which also leaves the audio
// session to the voice (otherwise it isn't heard at all), and comes back a moment after the voice ends.
const VOLUME_FIXED = (() => {
  try { const probe = new Audio(); probe.volume = 0.5; return probe.volume !== 0.5; } catch { return false; }
})();
const RESUME_MS = 700;

/** Pauses a station while ducked and resumes it a moment after (several phrases in a row don't make it stutter). */
function pauser(pause, resume) {
  let held = false;
  let timer = 0;
  const duck = on => {
    clearTimeout(timer);
    if (on && !held) { held = true; pause(); }
    else if (!on && held) timer = setTimeout(() => { held = false; resume(); }, RESUME_MS);
  };
  duck.cancel = () => clearTimeout(timer);
  return duck;
}

let catalog = null;
let current = null; // { id, stop(), duck(on) }
let armed = false;
let listener = null; // .NET object notified of state changes (MusicToggle)

const read = (key, fallback) => { try { return JSON.parse(localStorage.getItem(key)) ?? fallback; } catch { return fallback; } };
const write = (key, value) => { try { localStorage.setItem(key, JSON.stringify(value)); } catch { } };

export function isEnabled() {
  try { return localStorage.getItem(ENABLED_KEY) === "on"; } catch { return false; }
}

function selectedId() {
  try { return localStorage.getItem(STATION_KEY) || DEFAULT_STATION; } catch { return DEFAULT_STATION; }
}

async function loadCatalog() {
  if (catalog) return catalog;
  try {
    const response = await fetch(CATALOG_URL, { cache: "no-cache" });
    catalog = response.ok ? await response.json() : [];
  } catch {
    catalog = [];
  }
  return catalog;
}

async function downloaded(pack) {
  if (!("caches" in window) || !pack.tracks?.length) return false;
  try {
    const cache = await caches.open(CACHE);
    for (const track of pack.tracks) if (!(await cache.match(track.url))) return false;
    return true;
  } catch {
    return false;
  }
}

/** Every station with what the selector shows: the built-in ones, the learner's YouTube URLs and the packs. */
export async function stations() {
  const custom = read(CUSTOM_KEY, []).map(s => ({ ...s, kind: "youtube", custom: true, detail: "Tu estación · YouTube" }));
  const packs = await Promise.all((await loadCatalog()).map(async pack => ({
    id: `pack-${pack.id}`,
    kind: "pack",
    name: pack.name,
    detail: `${pack.author} · ${pack.license} · ${pack.tracks.length} temas · ${pack.sizeMb ?? "?"} MB`,
    downloaded: await downloaded(pack)
  })));
  return [...BUILT_IN, ...custom, ...packs].map(s => ({
    id: s.id, kind: s.kind, name: s.name, detail: s.detail ?? "", custom: !!s.custom, downloaded: s.downloaded ?? true
  }));
}

export function state() {
  return {
    enabled: isEnabled(),
    station: selectedId(),
    playing: current?.id ?? null,
    title: current?.title?.() ?? null,
    canSkip: !!current?.next
  };
}

/** Next track of a playlist or pack (the player's skip button). */
export async function skip() {
  await current?.next?.();
  notify();
}

/** The YouTube video and playlist of a pasted link (watch, youtu.be, shorts, embed, music) or a bare video id. */
function parseYouTube(text) {
  const value = (text ?? "").trim();
  if (/^[\w-]{11}$/.test(value)) return { videoId: value };
  let url;
  try { url = new URL(value); } catch { return null; }
  if (!/(^|\.)youtube\.com$|(^|\.)youtu\.be$|(^|\.)youtube-nocookie\.com$/.test(url.hostname)) return null;
  let videoId = url.searchParams.get("v");
  if (!videoId && url.hostname.endsWith("youtu.be")) videoId = url.pathname.slice(1);
  if (!videoId) videoId = url.pathname.match(/\/(?:embed|shorts|live)\/([\w-]{11})/)?.[1];
  const list = url.searchParams.get("list");
  // Mixes ("RD…") are made for each viewer and can't be embedded: the video then loops by itself.
  const playlist = list && !list.startsWith("RD") ? list : null;
  if (!(videoId && /^[\w-]{11}$/.test(videoId)) && !playlist) return null;
  return { videoId: videoId && /^[\w-]{11}$/.test(videoId) ? videoId : null, playlist };
}

/** Adds a YouTube station; returns null, or the error to show. */
export async function addYouTube(name, link) {
  const parsed = parseYouTube(link);
  if (!parsed) return "Pega un enlace de YouTube válido (video o lista).";
  const id = `yt-${parsed.playlist ?? parsed.videoId}`;
  const custom = read(CUSTOM_KEY, []);
  if (BUILT_IN.some(s => s.id === id) || custom.some(s => s.id === id)) return "Esa estación ya está en la lista.";
  let title = (name ?? "").trim();
  if (!title) {
    try {
      const watch = parsed.videoId ? `https://www.youtube.com/watch?v=${parsed.videoId}` : `https://www.youtube.com/playlist?list=${parsed.playlist}`;
      const response = await fetch(`https://www.youtube.com/oembed?format=json&url=${encodeURIComponent(watch)}`);
      if (response.ok) title = (await response.json()).title ?? "";
    } catch { }
  }
  custom.push({ id, name: (title || "Estación de YouTube").slice(0, 80), videoId: parsed.videoId, playlist: parsed.playlist });
  write(CUSTOM_KEY, custom);
  return null;
}

export async function removeStation(id) {
  write(CUSTOM_KEY, read(CUSTOM_KEY, []).filter(s => s.id !== id));
  if (selectedId() === id) await select(DEFAULT_STATION);
  notify();
}

/** Downloads a pack's tracks into the Cache Storage; progress gets Report(0..1). Returns null, or the error to show. */
export async function download(id, progress) {
  const pack = (await loadCatalog()).find(p => `pack-${p.id}` === id);
  if (!pack) return "Ese paquete ya no existe.";
  if (!("caches" in window)) return "Este dispositivo no permite guardar música.";
  try {
    const cache = await caches.open(CACHE);
    let done = 0;
    for (const track of pack.tracks) {
      if (!(await cache.match(track.url))) {
        const response = await fetch(track.url, { mode: "cors" });
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        await cache.put(track.url, response);
      }
      done++;
      progress?.invokeMethodAsync("Report", done / pack.tracks.length).catch(() => { });
    }
    return null;
  } catch (e) {
    return `No se pudo descargar: ${e.message}`;
  }
}

/** Frees the space of a downloaded pack. */
export async function deleteDownload(id) {
  const pack = (await loadCatalog()).find(p => `pack-${p.id}` === id);
  if (!pack || !("caches" in window)) return;
  const cache = await caches.open(CACHE);
  await Promise.all(pack.tracks.map(track => cache.delete(track.url)));
  if (selectedId() === id) await select(DEFAULT_STATION);
  notify();
}

export async function select(id) {
  try { localStorage.setItem(STATION_KEY, id); } catch { }
  if (isEnabled()) await play();
  notify();
}

export async function setEnabled(enabled) {
  try { localStorage.setItem(ENABLED_KEY, enabled ? "on" : "off"); } catch { }
  if (enabled) await play();
  else stop();
  notify();
}

/** The toggle in the top bar, told when the state changes (e.g. a station failed and fell back). */
export function listen(dotnet) { listener = dotnet; }
export function unlisten() { listener = null; }
function notify() { listener?.invokeMethodAsync("Changed").catch(() => { }); }

function stop() {
  attempt++;
  current?.stop();
  current = null;
}

// Each play()/stop() gets a number; a station that finishes loading after a newer one was asked for (or the music
// was paused meanwhile) is stopped instead of kept, so two stations can never play at once.
let attempt = 0;

async function play() {
  const id = selectedId();
  if (current?.id === id) return;
  stop();
  const mine = attempt;
  const stale = () => mine !== attempt || !isEnabled();
  const all = [...BUILT_IN, ...read(CUSTOM_KEY, [])];
  const station = all.find(s => s.id === id);
  let started = null;
  try {
    if (station?.kind === "generated" || id === "lofi") started = generated();
    else if (station) started = await youtube(station);
    else started = await pack(id);
  } catch {
    started = null;
  }
  if (stale()) {
    started?.stop();
    return;
  }
  current = started;
  // A station that can't play (offline, deleted, blocked) falls back to the generated one, which always works.
  if (!current && id !== DEFAULT_STATION) {
    try { localStorage.setItem(STATION_KEY, DEFAULT_STATION); } catch { }
    current = generated();
  }
  if (current) current.duck(lofi.isDucked());
  notify();
}

function generated() {
  lofi.start();
  return { id: "lofi", stop: () => lofi.halt(), duck: () => { }, title: () => null }; // lofi.js ducks itself.
}

// ---- YouTube ------------------------------------------------------------------------------------------------------

let apiReady = null;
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

async function youtube(station) {
  await loadApi();
  const host = document.createElement("div");
  const box = document.createElement("div");
  // Hidden but laid out: a display:none player never starts.
  box.style.cssText = "position:fixed;width:1px;height:1px;left:-10px;bottom:0;opacity:0;pointer-events:none;overflow:hidden";
  box.setAttribute("aria-hidden", "true");
  box.appendChild(host);
  document.body.appendChild(box);

  let player = null;
  let ducked = false;
  let unsubscribe = () => { };
  const level = () => Math.round((ducked ? VOLUME * DUCKED : VOLUME) * 100);

  const ok = await new Promise(resolve => {
    const timeout = setTimeout(() => resolve(false), 15000);
    const playerVars = { autoplay: 1, controls: 0, disablekb: 1, playsinline: 1, rel: 0, loop: 1 };
    if (station.playlist) Object.assign(playerVars, { listType: "playlist", list: station.playlist });
    else playerVars.playlist = station.videoId; // loop needs the playlist of the same video
    player = new YT.Player(host, {
      width: 1, height: 1,
      videoId: station.videoId ?? undefined,
      playerVars,
      events: {
        onReady: e => { e.target.setVolume(level()); e.target.playVideo(); },
        onStateChange: e => {
          if (e.data === YT.PlayerState.PLAYING) { clearTimeout(timeout); resolve(true); notify(); }
          // Some videos ignore loop: start the video (or the playlist) over.
          if (e.data === YT.PlayerState.ENDED) station.playlist ? e.target.playVideoAt(0) : e.target.seekTo(0);
        },
        onError: () => { clearTimeout(timeout); resolve(false); }
      }
    });
  });

  let hold = null;
  const dispose = () => {
    unsubscribe();
    hold?.cancel();
    try { player?.destroy(); } catch { }
    box.remove();
  };
  if (!ok) { dispose(); return null; }

  hold = VOLUME_FIXED
    ? pauser(() => { try { player.pauseVideo(); } catch { } }, () => { try { player.playVideo(); } catch { } })
    : null;
  const duck = hold ?? (on => {
    ducked = on;
    try { player.setVolume(level()); } catch { }
  });
  unsubscribe = lofi.onDuck(duck);
  return {
    id: station.id,
    stop: dispose,
    duck,
    title: () => { try { return player.getVideoData()?.title || null; } catch { return null; } },
    next: station.playlist ? () => { try { player.nextVideo(); } catch { } } : null
  };
}

// ---- Downloaded packs ---------------------------------------------------------------------------------------------

async function pack(id) {
  const entry = (await loadCatalog()).find(p => `pack-${p.id}` === id);
  if (!entry || !(await downloaded(entry))) return null;
  const cache = await caches.open(CACHE);
  const audio = new Audio();
  let ducked = false;
  let index = Math.floor(Math.random() * entry.tracks.length);
  let playingTitle = null;
  let url = null;
  let stopped = false;
  const level = () => (ducked ? VOLUME * DUCKED : VOLUME);

  // Checks `stopped` after every await: a stop() during one must not let this element start again unreferenced.
  const next = async () => {
    if (stopped) return;
    const track = entry.tracks[index];
    const response = await cache.match(track.url);
    if (stopped) return;
    index = (index + 1) % entry.tracks.length;
    playingTitle = track.title ?? null;
    if (!response) return;
    const blob = await response.blob();
    if (stopped) return;
    if (url) URL.revokeObjectURL(url);
    url = URL.createObjectURL(blob);
    audio.src = url;
    audio.volume = level();
    await audio.play().catch(() => { });
    if (stopped) { audio.pause(); return; }
    notify();
  };
  audio.onended = () => next();
  await next();

  const hold = VOLUME_FIXED
    ? pauser(() => audio.pause(), () => { if (!stopped && audio.src) audio.play().catch(() => { }); })
    : null;
  const duck = hold ?? (on => { ducked = on; audio.volume = level(); });
  const unsubscribe = lofi.onDuck(duck);
  return {
    id,
    stop: () => {
      stopped = true;
      hold?.cancel();
      unsubscribe();
      audio.pause();
      audio.removeAttribute("src");
      if (url) URL.revokeObjectURL(url);
    },
    duck,
    title: () => playingTitle,
    next: entry.tracks.length > 1 ? next : null
  };
}

// Called once at startup (MainLayout): music left on starts on the first tap or key press (browsers block sound
// before one).
export function init() {
  if (armed) return;
  armed = true;
  const resume = () => {
    ["pointerdown", "keydown", "touchend"].forEach(type => window.removeEventListener(type, resume, true));
    if (isEnabled()) play().then(notify);
  };
  ["pointerdown", "keydown", "touchend"].forEach(type => window.addEventListener(type, resume, { capture: true, passive: true }));
}
