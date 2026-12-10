import { duck } from "./lofi.js";
const synth = () => window.speechSynthesis;

// Typical TTS speed at rate 1.0; keep in sync with SpeechTiming (Libreglot.Application).
const CHARS_PER_SECOND = 14;
const MAX_ESTIMATE = 0.95;

// Voice names that tell the gender of the voice (Windows, macOS/iOS, Android, Chrome and Edge voices).
// Keep in sync with VoiceNames (Libreglot.Application).
const FEMALE = new Set(("female woman femme femenina mujer zira aria jenny michelle ana sara emma ava libby sonia maisie hazel " +
  "susan linda heera neerja catherine natasha clara denise eloise julie hortense brigitte vivienne celeste coralie " +
  "jacqueline josephine yvette amelie audrey aurelie marie samantha victoria karen moira tessa fiona serena allison kate " +
  "susie veena monica paulina helena laura sabina dalia elvira elena salome jessica nancy amber ashley cora elizabeth flo " +
  "sandy shelley grandma").split(" "));
const MALE = new Set(("male man homme masculina hombre david mark guy eric christopher roger steffan brian andrew ryan thomas " +
  "george james william liam daniel alex fred oliver arthur rishi aaron gordon henri paul claude remy jerome alain " +
  "nicolas jorge diego raul pablo juan alvaro gerardo jacob davis tony jason brandon eddy reed rocko grandpa albert ralph " +
  "maurice yves fabrice antoine").split(" "));

export function genderOf(name) {
  const words = (name ?? "").normalize("NFD").replace(/\p{Mn}/gu, "").toLowerCase().split(/[^\p{L}]+/u);
  if (words.some(w => FEMALE.has(w))) return "female";
  if (words.some(w => MALE.has(w))) return "male";
  return null;
}

// Best voice for the locale; with a gender ("female" / "male"), one whose name says it is of that gender, so two
// characters don't sound the same when there is no recorded audio.
function pickVoice(locale, gender) {
  const voices = synth().getVoices();
  const lang = locale.split("-")[0].toLowerCase();
  const exact = voices.filter(v => v.lang === locale || v.lang?.replace("_", "-") === locale);
  const sameLanguage = voices.filter(v => v.lang?.toLowerCase().startsWith(lang));
  if (gender) {
    const byGender = list => list.find(v => v.localService && genderOf(v.name) === gender) ?? list.find(v => genderOf(v.name) === gender);
    const match = byGender(exact) ?? byGender(sameLanguage);
    if (match) return match;
  }
  return exact.find(v => v.localService)
      ?? exact[0]
      ?? sameLanguage[0]
      ?? null;
}

// Reports the spoken fraction to .NET (progress.invokeMethodAsync("Report", value)).
// Uses word boundaries when the voice sends them; otherwise (e.g. some network voices) a time estimate.
function trackProgress(text, rate, progress) {
  if (!progress) return { boundary() {}, stop() {} };

  const expectedMs = Math.max(1000, (text.length / (CHARS_PER_SECOND * Math.max(rate, 0.1))) * 1000);
  const started = performance.now();
  let boundaries = false;
  let last = -1;

  const report = value => {
    const rounded = Math.round(value * 100) / 100;
    if (rounded > last) {
      last = rounded;
      progress.invokeMethodAsync("Report", rounded).catch(() => {});
    }
  };

  const timer = setInterval(() => {
    if (!boundaries) report(Math.min((performance.now() - started) / expectedMs, MAX_ESTIMATE));
  }, 150);

  return {
    boundary(e) {
      if (e.name && e.name !== "word") return;
      boundaries = true;
      report(Math.min((e.charIndex + (e.charLength || 0)) / text.length, MAX_ESTIMATE));
    },
    stop(finished) {
      clearInterval(timer);
      if (finished) report(1);
    }
  };
}

// gender: "female", "male" or null (see pickVoice). Without a voice of that gender, the pitch hints at it.
export function speak(text, locale, rate, progress, gender) {
  if (!("speechSynthesis" in window)) {
    return Promise.reject(new Error("Speech synthesis is not supported in this browser."));
  }

  synth().cancel();

  return new Promise((resolve, reject) => {
    const utterance = new SpeechSynthesisUtterance(text);
    utterance.lang = locale;
    utterance.rate = rate;
    const voice = pickVoice(locale, gender);
    if (voice) utterance.voice = voice;
    const voiceGender = voice ? genderOf(voice.name) : null;
    if (gender && voiceGender !== gender) utterance.pitch = gender === "female" ? 1.25 : 0.8;

    const tracker = trackProgress(text, rate, progress);
    // The background music (lofi.js) steps back while the voice speaks.
    const release = duck();
    utterance.onboundary = e => tracker.boundary(e);
    utterance.onend = () => { release(); tracker.stop(true); resolve(); };
    utterance.onerror = e => {
      release();
      const interrupted = e.error === "interrupted" || e.error === "canceled";
      tracker.stop(false);
      interrupted ? resolve() : reject(new Error(e.error));
    };
    synth().speak(utterance);
  });
}

export function cancel() {
  if ("speechSynthesis" in window) synth().cancel();
}
