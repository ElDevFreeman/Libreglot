const synth = () => window.speechSynthesis;

function pickVoice() {
  const voices = synth().getVoices();
  return voices.find(v => v.lang === "en-US" && v.localService)
      ?? voices.find(v => v.lang?.startsWith("en"))
      ?? null;
}

export function speak(text, rate) {
  if (!("speechSynthesis" in window)) {
    return Promise.reject(new Error("Speech synthesis is not supported in this browser."));
  }

  synth().cancel();

  return new Promise((resolve, reject) => {
    const utterance = new SpeechSynthesisUtterance(text);
    utterance.lang = "en-US";
    utterance.rate = rate;
    const voice = pickVoice();
    if (voice) utterance.voice = voice;
    utterance.onend = () => resolve();
    utterance.onerror = e => (e.error === "interrupted" || e.error === "canceled") ? resolve() : reject(new Error(e.error));
    synth().speak(utterance);
  });
}

export function cancel() {
  if ("speechSynthesis" in window) synth().cancel();
}
