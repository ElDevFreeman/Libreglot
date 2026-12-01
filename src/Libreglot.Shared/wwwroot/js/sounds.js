// Short UI sounds synthesized with the Web Audio API (no audio files). Soft envelopes keep them gentle.
const KEY = "libreglot.sounds";
let ctx = null;
let master = null;

function context() {
  if (!ctx) {
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    if (!AudioCtx) return null;
    ctx = new AudioCtx();
    master = ctx.createDynamicsCompressor();
    const lowpass = ctx.createBiquadFilter();
    lowpass.type = "lowpass";
    lowpass.frequency.value = 6000;
    master.connect(lowpass).connect(ctx.destination);
  }
  if (ctx.state === "suspended") ctx.resume().catch(() => {});
  return ctx;
}

// Browsers only allow audio after a user gesture: unlock on the first interaction.
["pointerdown", "keydown"].forEach(type =>
  window.addEventListener(type, () => { if (isEnabled()) context(); }, { once: true, capture: true }));

export function isEnabled() {
  return localStorage.getItem(KEY) !== "off";
}

export function setEnabled(on) {
  localStorage.setItem(KEY, on ? "on" : "off");
  if (on) play("tap");
}

// One note: frequency glide from `freq` to `to`, quick attack, exponential release.
function tone(ac, { freq, to = freq, start = 0, dur = 0.18, type = "sine", gain = 0.18, attack = 0.008 }) {
  const t = ac.currentTime + start;
  const osc = ac.createOscillator();
  const amp = ac.createGain();
  osc.type = type;
  osc.frequency.setValueAtTime(freq, t);
  if (to !== freq) osc.frequency.exponentialRampToValueAtTime(to, t + dur);
  amp.gain.setValueAtTime(0.0001, t);
  amp.gain.exponentialRampToValueAtTime(gain, t + attack);
  amp.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  osc.connect(amp).connect(master);
  osc.start(t);
  osc.stop(t + dur + 0.05);
}

// A bell-like note: fundamental plus a quiet octave overtone.
function bell(ac, freq, start, dur = 0.35, gain = 0.16) {
  tone(ac, { freq, start, dur, gain });
  tone(ac, { freq: freq * 2, start, dur: dur * 0.6, gain: gain * 0.25 });
}

const SOUNDS = {
  // Two rising notes (E5 → B5).
  success: ac => { bell(ac, 659, 0); bell(ac, 988, 0.09, 0.45); },
  // A soft, low "uh-oh": two falling triangle notes, no harsh buzz.
  error: ac => {
    tone(ac, { freq: 311, to: 294, dur: 0.16, type: "triangle", gain: 0.16 });
    tone(ac, { freq: 233, to: 208, start: 0.13, dur: 0.3, type: "triangle", gain: 0.15 });
  },
  // Partially right (dictation with small mistakes): a neutral single note.
  almost: ac => { bell(ac, 587, 0, 0.3, 0.13); },
  // Memory pair found: quick upward chirp.
  match: ac => {
    tone(ac, { freq: 784, to: 1175, dur: 0.12, gain: 0.12 });
    bell(ac, 1319, 0.08, 0.3, 0.1);
  },
  // Picking a tile or flipping a card.
  tap: ac => tone(ac, { freq: 520, to: 380, dur: 0.06, type: "triangle", gain: 0.09, attack: 0.003 }),
  // Undoing a pick.
  untap: ac => tone(ac, { freq: 380, to: 300, dur: 0.06, type: "triangle", gain: 0.07, attack: 0.003 }),
  // End of a round: C major arpeggio.
  complete: ac => [523, 659, 784, 1047].forEach((f, i) => bell(ac, f, i * 0.1, i === 3 ? 0.7 : 0.3, 0.14)),
  // Streak extended: a sparkle on top.
  streak: ac => [1568, 1976, 2349, 2637].forEach((f, i) => tone(ac, { freq: f, start: 0.45 + i * 0.05, dur: 0.25, gain: 0.05 }))
};

export function play(name) {
  if (!isEnabled() || !SOUNDS[name]) return;
  const ac = context();
  if (ac) SOUNDS[name](ac);
}
