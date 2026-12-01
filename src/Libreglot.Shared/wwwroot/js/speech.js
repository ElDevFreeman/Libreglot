const synth = () => window.speechSynthesis;

function pickVoice(locale) {
  const voices = synth().getVoices();
  const lang = locale.split("-")[0].toLowerCase();
  return voices.find(v => v.lang === locale && v.localService)
      ?? voices.find(v => v.lang === locale)
      ?? voices.find(v => v.lang?.toLowerCase().startsWith(lang))
      ?? null;
}

export function speak(text, locale, rate) {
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
    utterance.onend = () => resolve();
    utterance.onerror = e => (e.error === "interrupted" || e.error === "canceled") ? resolve() : reject(new Error(e.error));
    synth().speak(utterance);
  });
}

export function cancel() {
  if ("speechSynthesis" in window) synth().cancel();
}
