// Generative lo-fi background music, synthesized live with Web Audio: no files, no licenses, works offline and never
// loops the same way. Jazzy seventh chords on a soft electric piano, a swung beat, an occasional pentatonic melody and
// vinyl crackle, all through a warm low-pass. Voice playback (audio.js, speech.js) ducks it, and every other music
// station (music.js), with duck(). music.js decides which station plays and when.
const BPM = 72;
const SIXTEENTH = 60 / BPM / 4;
const VOLUME = 0.32;
const DUCKED = 0.22;

// One chord per bar: [bass, voicing] in MIDI notes. Fmaj9 - Em7 - Dm9 - Cmaj9.
const PROGRESSION = [
  [41, [57, 60, 64, 67]],
  [40, [55, 59, 62, 64]],
  [38, [53, 57, 60, 64]],
  [36, [55, 59, 62, 64]]
];
const MELODY = [72, 74, 76, 79, 81, 84];
const KICKS = new Set([0, 7, 10]);
const SNARES = new Set([4, 12]);

let ctx = null;
let master = null;
let duckGain = null;
let tone = null;
let noise = null;
let vinyl = null;
let timer = 0;
let nextTime = 0;
let step = 0;
let bar = 0;
let playing = false;
const holds = new Set();
const duckListeners = new Set();

const freq = midi => 440 * Math.pow(2, (midi - 69) / 12);
const rand = (min, max) => min + Math.random() * (max - min);

function setup() {
  const Context = window.AudioContext || window.webkitAudioContext;
  if (!Context) return false;
  if (ctx) return true;
  ctx = new Context();

  master = ctx.createGain();
  master.gain.value = 0;
  duckGain = ctx.createGain();
  duckGain.gain.value = holds.size ? DUCKED : 1;
  // A gentle "tape" roll-off and a compressor that glues everything together.
  tone = ctx.createBiquadFilter();
  tone.type = "lowpass";
  tone.frequency.value = 4200;
  const glue = ctx.createDynamicsCompressor();
  glue.threshold.value = -18;
  glue.ratio.value = 3;
  tone.connect(glue).connect(master).connect(duckGain).connect(ctx.destination);

  noise = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
  const white = noise.getChannelData(0);
  for (let i = 0; i < white.length; i++) white[i] = Math.random() * 2 - 1;
  return true;
}

// Vinyl: a faint hiss with sparse pops, looped.
function startVinyl() {
  const length = ctx.sampleRate * 3;
  const buffer = ctx.createBuffer(1, length, ctx.sampleRate);
  const data = buffer.getChannelData(0);
  for (let i = 0; i < length; i++) {
    data[i] = (Math.random() * 2 - 1) * 0.012;
    if (Math.random() < 0.00025) data[i] += rand(-0.5, 0.5);
  }
  vinyl = ctx.createBufferSource();
  vinyl.buffer = buffer;
  vinyl.loop = true;
  const band = ctx.createBiquadFilter();
  band.type = "bandpass";
  band.frequency.value = 2500;
  band.Q.value = 0.6;
  const gain = ctx.createGain();
  gain.gain.value = 0.5;
  vinyl.connect(band).connect(gain).connect(tone);
  vinyl.start();
}

// Soft electric piano: a triangle and a detuned sine with a slow decay, through its own low-pass.
function key(midi, time, length, level) {
  const out = ctx.createGain();
  const filter = ctx.createBiquadFilter();
  filter.type = "lowpass";
  filter.frequency.value = 1600;
  out.gain.setValueAtTime(0, time);
  out.gain.linearRampToValueAtTime(level, time + 0.02);
  out.gain.exponentialRampToValueAtTime(level * 0.35, time + 0.9);
  out.gain.exponentialRampToValueAtTime(0.0001, time + length);
  filter.connect(out).connect(tone);
  for (const [type, cents] of [["triangle", rand(-6, 6)], ["sine", rand(4, 9)]]) {
    const osc = ctx.createOscillator();
    osc.type = type;
    osc.frequency.value = freq(midi);
    osc.detune.value = cents;
    osc.connect(filter);
    osc.start(time);
    osc.stop(time + length + 0.05);
  }
}

function bass(midi, time, length) {
  const osc = ctx.createOscillator();
  const out = ctx.createGain();
  osc.type = "sine";
  osc.frequency.value = freq(midi);
  out.gain.setValueAtTime(0, time);
  out.gain.linearRampToValueAtTime(0.32, time + 0.03);
  out.gain.exponentialRampToValueAtTime(0.0001, time + length);
  osc.connect(out).connect(tone);
  osc.start(time);
  osc.stop(time + length + 0.05);
}

function kick(time) {
  const osc = ctx.createOscillator();
  const out = ctx.createGain();
  osc.frequency.setValueAtTime(110, time);
  osc.frequency.exponentialRampToValueAtTime(42, time + 0.14);
  out.gain.setValueAtTime(0.7, time);
  out.gain.exponentialRampToValueAtTime(0.0001, time + 0.4);
  osc.connect(out).connect(tone);
  osc.start(time);
  osc.stop(time + 0.45);
}

function hiss(time, type, frequency, level, length) {
  const source = ctx.createBufferSource();
  source.buffer = noise;
  const filter = ctx.createBiquadFilter();
  filter.type = type;
  filter.frequency.value = frequency;
  const out = ctx.createGain();
  out.gain.setValueAtTime(level, time);
  out.gain.exponentialRampToValueAtTime(0.0001, time + length);
  source.connect(filter).connect(out).connect(tone);
  source.start(time, Math.random() * 0.5);
  source.stop(time + length + 0.05);
}

function scheduleStep(s, time) {
  const [root, chord] = PROGRESSION[bar % PROGRESSION.length];
  const barLength = SIXTEENTH * 16;

  if (s === 0) {
    bass(root, time, barLength * 0.9);
    chord.forEach((note, i) => key(note, time + i * 0.012, barLength * 0.95, 0.07));
  }
  // A lighter re-hit of the chord on the "and" of 3, now and then.
  if (s === 10 && Math.random() < 0.35) chord.forEach(note => key(note, time, SIXTEENTH * 5, 0.04));
  if (s % 2 === 0 && Math.random() < 0.18) key(MELODY[Math.floor(Math.random() * MELODY.length)], time, SIXTEENTH * 6, 0.05);

  // The beat drops out every eighth bar, so it breathes.
  if (bar % 8 === 7) return;
  if (KICKS.has(s)) kick(time);
  if (SNARES.has(s)) hiss(time, "bandpass", 1800, 0.22, 0.22);
  if (s % 2 === 0) hiss(time, "highpass", 7000, s % 4 === 0 ? 0.07 : 0.04, 0.05);
}

function schedule() {
  // Background tabs only run timers once a second: schedule further ahead there.
  const ahead = document.hidden ? 1.5 : 0.2;
  while (nextTime < ctx.currentTime + ahead) {
    // Swing: the off-beat eighths land a little late.
    const swing = step % 4 === 2 ? SIXTEENTH * 0.33 : 0;
    scheduleStep(step, nextTime + swing);
    nextTime += SIXTEENTH;
    step = (step + 1) % 16;
    if (step === 0) bar++;
  }
}

export function start() {
  if (playing || !setup()) return;
  playing = true;
  ctx.resume().catch(() => { });
  if (!vinyl) startVinyl();
  nextTime = ctx.currentTime + 0.1;
  step = 0;
  master.gain.cancelScheduledValues(ctx.currentTime);
  master.gain.setValueAtTime(master.gain.value, ctx.currentTime);
  master.gain.linearRampToValueAtTime(VOLUME, ctx.currentTime + 2);
  timer = setInterval(schedule, 50);
  schedule();
}

export function halt() {
  if (!playing) return;
  playing = false;
  clearInterval(timer);
  const now = ctx.currentTime;
  master.gain.cancelScheduledValues(now);
  master.gain.setValueAtTime(master.gain.value, now);
  master.gain.linearRampToValueAtTime(0, now + 0.6);
  setTimeout(() => { if (!playing) ctx.suspend().catch(() => { }); }, 700);
}

/** Whether a voice is playing right now (the music should stay low). */
export const isDucked = () => holds.size > 0;

/** Calls fn(ducked) whenever the ducking changes; returns the unsubscribe. */
export function onDuck(fn) {
  duckListeners.add(fn);
  return () => duckListeners.delete(fn);
}

// Lowers the music while a voice plays; returns the release, which is safe to call more than once. A hold left
// behind (an utterance that never ends) lets go by itself after 30 s.
export function duck() {
  const hold = {};
  holds.add(hold);
  apply();
  const timeout = setTimeout(() => release(), 30000);
  function release() {
    clearTimeout(timeout);
    if (holds.delete(hold)) apply();
  }
  return release;
}

function apply() {
  duckListeners.forEach(fn => { try { fn(holds.size > 0); } catch { } });
  if (!duckGain) return;
  const now = ctx.currentTime;
  const target = holds.size ? DUCKED : 1;
  duckGain.gain.cancelScheduledValues(now);
  duckGain.gain.setValueAtTime(duckGain.gain.value, now);
  duckGain.gain.linearRampToValueAtTime(target, now + (holds.size ? 0.15 : 0.9));
}
