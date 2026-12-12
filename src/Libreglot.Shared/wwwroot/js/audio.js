// Plays pregenerated MP3s. Resolves true when playback ends (or is stopped), false if the file can't be played.
//
// iOS (Safari and home-screen PWAs) only lets a page start sound inside a tap, and Blazor reaches play() a few awaits
// after the tap. So one <audio> element is reused for every file and unlocked on the first tap (init), which keeps it
// allowed to play later; the same tap unlocks the system voice (speechSynthesis) for speech.js.
import { duck } from "./lofi.js";

const player = typeof Audio === "undefined" ? null : new Audio();
let current = null;
let unlocked = false;
const START_TIMEOUT_MS = 4000;
const BUFFER_WAIT_MS = 1200;
let keepAwake = null;

// Windows (and Bluetooth headsets) put the audio output to sleep after a few silent seconds, and waking it swallows
// the first part of the next sound: the phrase starts cut until a second or third play. A silent Web Audio stream
// keeps the output awake while the page is visible.
function startKeepAwake() {
  const Context = window.AudioContext || window.webkitAudioContext;
  if (!Context || keepAwake) return;
  try {
    keepAwake = new Context();
    const gain = keepAwake.createGain();
    gain.gain.value = 0;
    const source = keepAwake.createConstantSource ? keepAwake.createConstantSource() : keepAwake.createOscillator();
    source.connect(gain).connect(keepAwake.destination);
    source.start();
    document.addEventListener("visibilitychange", () => {
      if (document.hidden) keepAwake.suspend().catch(() => { });
      else keepAwake.resume().catch(() => { });
    });
  } catch {
    keepAwake = null;
  }
}

// A 0.05 s silent WAV, played once inside the first tap to unlock the element.
function silence() {
  const rate = 8000, samples = 400, bytes = new DataView(new ArrayBuffer(44 + samples));
  const text = (at, s) => [...s].forEach((c, i) => bytes.setUint8(at + i, c.charCodeAt(0)));
  text(0, "RIFF"); bytes.setUint32(4, 36 + samples, true); text(8, "WAVEfmt ");
  bytes.setUint32(16, 16, true); bytes.setUint16(20, 1, true); bytes.setUint16(22, 1, true);
  bytes.setUint32(24, rate, true); bytes.setUint32(28, rate, true); bytes.setUint16(32, 1, true); bytes.setUint16(34, 8, true);
  text(36, "data"); bytes.setUint32(40, samples, true);
  for (let i = 0; i < samples; i++) bytes.setUint8(44 + i, 128);
  return URL.createObjectURL(new Blob([bytes], { type: "audio/wav" }));
}

function unlock() {
  if (unlocked || !player) return;
  unlocked = true;
  startKeepAwake();
  // iOS 17+: plays like a media app, even with the silent switch on (the course audio is the point of the app).
  if (navigator.audioSession) { try { navigator.audioSession.type = "playback"; } catch { } }
  if (!current) {
    player.src = silence();
    player.play().catch(() => { });
  }
  if ("speechSynthesis" in window && !window.speechSynthesis.speaking) {
    const warmUp = new SpeechSynthesisUtterance(" ");
    warmUp.volume = 0;
    window.speechSynthesis.speak(warmUp);
  }
}

// Called once at startup (MainLayout): unlocks sound on the first tap or key press.
export function init() {
  ["touchend", "pointerdown", "keydown"].forEach(type =>
    window.addEventListener(type, unlock, { capture: true, passive: true }));
}

export function play(url, rate, progress) {
  stop();
  if (!player) return Promise.resolve(false);
  unlock();
  if (keepAwake && keepAwake.state === "suspended" && !document.hidden) keepAwake.resume().catch(() => { });

  return new Promise(resolve => {
    const audio = player;
    const token = {};
    current = token;
    const release = duck();

    let last = -1;
    let frame = 0;
    let done = false;
    let started = false;
    let webSource = null;
    const report = value => {
      const rounded = Math.round(value * 100) / 100;
      if (progress && rounded > last) {
        last = rounded;
        progress.invokeMethodAsync("Report", rounded).catch(() => { });
      }
    };
    const tick = () => {
      if (audio.duration > 0) report(Math.min(audio.currentTime / audio.duration, 0.99));
      frame = requestAnimationFrame(tick);
    };
    const finish = ok => {
      if (done) return;
      done = true;
      clearTimeout(timeout);
      cancelAnimationFrame(frame);
      audio.onplaying = audio.onended = audio.onerror = audio.onpause = audio.onloadedmetadata = audio.oncanplaythrough = null;
      if (webSource) {
        webSource.onended = null;
        try { webSource.stop(); } catch { }
        webSource = null;
      }
      if (current === token) current = null;
      release();
      if (ok) report(1);
      resolve(ok);
    };

    // Safari resets the speed when a new file loads: set it again once it's known.
    const setRate = () => { audio.defaultPlaybackRate = rate; audio.playbackRate = rate; };
    audio.preservesPitch = true;
    audio.onloadedmetadata = setRate;
    audio.onplaying = () => { started = true; setRate(); cancelAnimationFrame(frame); frame = requestAnimationFrame(tick); };
    audio.onended = () => finish(true);
    audio.onerror = () => finish(false);
    // Swapping the file can fire a late "pause" for the previous one: only a pause after this file started ends it.
    audio.onpause = () => { if (started && !audio.ended) finish(true); };
    audio.src = url;
    setRate();
    // A file that doesn't start in time (slow or lost connection, not downloaded yet) counts as unplayable, so the
    // caller falls back to the system voice instead of waiting forever.
    const timeout = setTimeout(() => { if (!started) { audio.pause(); finish(false); } }, START_TIMEOUT_MS);
    // iOS still refuses play() without a tap now and then (a phrase that starts by itself, often while the music
    // plays), even on the unlocked element. The Web Audio context unlocked by the first tap keeps playing without
    // one, so the file is decoded and played there instead. Its speed changes the pitch (no preservesPitch), which
    // only matters for the slow replay.
    const viaWebAudio = async () => {
      try {
        const ctx = keepAwake;
        if (!ctx) return finish(false);
        if (ctx.state !== "running") await ctx.resume();
        if (ctx.state !== "running") return finish(false);
        const response = await fetch(url);
        if (!response.ok) return finish(false);
        const buffer = await ctx.decodeAudioData(await response.arrayBuffer());
        if (done || current !== token) return;
        audio.onpause = null;
        const source = ctx.createBufferSource();
        source.buffer = buffer;
        source.playbackRate.value = rate;
        source.connect(ctx.destination);
        source.onended = () => finish(true);
        webSource = source;
        started = true;
        const startedAt = ctx.currentTime;
        const length = buffer.duration / rate;
        source.start();
        const webTick = () => {
          report(Math.min((ctx.currentTime - startedAt) / length, 0.99));
          frame = requestAnimationFrame(webTick);
        };
        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(webTick);
      } catch {
        finish(false);
      }
    };
    // Starts once enough of the file is buffered, so a slow first load doesn't clip or stutter the beginning.
    let starting = false;
    const start = () => {
      if (starting || done || current !== token) return;
      starting = true;
      audio.oncanplaythrough = null;
      audio.currentTime = 0;
      audio.play().catch(error => error?.name === "NotAllowedError" ? viaWebAudio() : finish(false));
    };
    if (audio.readyState >= 4) start();
    else {
      audio.oncanplaythrough = start;
      // iOS doesn't buffer before play(): don't wait for it there (or on a slow link) longer than a moment.
      setTimeout(start, BUFFER_WAIT_MS);
    }
    stop.finish = finish;
  });
}

export function stop() {
  if (!current || !player) return;
  current = null;
  player.pause();
  if (stop.finish) { stop.finish(true); stop.finish = null; }
}
