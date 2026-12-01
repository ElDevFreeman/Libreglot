const synth = () => window.speechSynthesis;

// Typical TTS speed at rate 1.0; keep in sync with SpeechTiming (Libreglot.Application).
const CHARS_PER_SECOND = 14;
const MAX_ESTIMATE = 0.95;

function pickVoice(locale) {
  const voices = synth().getVoices();
  const lang = locale.split("-")[0].toLowerCase();
  return voices.find(v => v.lang === locale && v.localService)
      ?? voices.find(v => v.lang === locale)
      ?? voices.find(v => v.lang?.toLowerCase().startsWith(lang))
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

export function speak(text, locale, rate, progress) {
  if (!("speechSynthesis" in window)) {
    return Promise.reject(new Error("Speech synthesis is not supported in this browser."));
  }

  synth().cancel();

  return new Promise((resolve, reject) => {
    const utterance = new SpeechSynthesisUtterance(text);
    utterance.lang = locale;
    utterance.rate = rate;
    const voice = pickVoice(locale);
    if (voice) utterance.voice = voice;

    const tracker = trackProgress(text, rate, progress);
    utterance.onboundary = e => tracker.boundary(e);
    utterance.onend = () => { tracker.stop(true); resolve(); };
    utterance.onerror = e => {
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
