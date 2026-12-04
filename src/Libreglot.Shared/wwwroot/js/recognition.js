// Speech recognition with the Web Speech API (Chrome, Edge, Safari; not Firefox).
const Recognition = () => window.SpeechRecognition ?? window.webkitSpeechRecognition;

let active = null;

export function isSupported() {
  return !!Recognition();
}

// Error names for SpeechRecognitionError (Libreglot.Application.Abstractions).
function errorName(error) {
  switch (error) {
    case "not-allowed":
    case "service-not-allowed": return "PermissionDenied";
    case "audio-capture": return "NoMicrophone";
    case "network": return "Network";
    case "language-not-supported": return "LanguageNotInstalled";
    default: return "Other";
  }
}

// Listens once and resolves to { alternatives: [...], error: null } or { alternatives: [], error: "PermissionDenied" }.
// partial.invokeMethodAsync("Report", text) receives the interim transcription.
export function listen(locale, partial) {
  const Ctor = Recognition();
  if (!Ctor) return Promise.resolve({ alternatives: [], error: "NotSupported" });

  stop();

  return new Promise(resolve => {
    const recognition = new Ctor();
    recognition.lang = locale;
    recognition.continuous = false;
    recognition.interimResults = !!partial;
    recognition.maxAlternatives = 5;

    let alternatives = [];
    let error = null;
    let detail = null;

    recognition.onresult = e => {
      const finals = [];
      let interim = "";
      for (let i = 0; i < e.results.length; i++) {
        const result = e.results[i];
        if (result.isFinal) finals.push(result);
        else interim += result[0].transcript;
      }

      if (finals.length > 0) {
        // One result per phrase; alternatives of the last one combined with the best of the earlier ones.
        const head = finals.slice(0, -1).map(r => r[0].transcript).join(" ");
        const last = finals[finals.length - 1];
        alternatives = Array.from(last, a => (head + " " + a.transcript).trim());
      }

      if (partial) {
        const sofar = (finals.map(r => r[0].transcript).join(" ") + " " + interim).trim();
        partial.invokeMethodAsync("Report", sofar).catch(() => {});
      }
    };

    recognition.onerror = e => {
      // "no-speech" and "aborted" just mean nothing was heard.
      if (e.error !== "no-speech" && e.error !== "aborted") {
        error = errorName(e.error);
        detail = [e.error, e.message].filter(Boolean).join(": ");
        console.warn("Speech recognition error", e.error, e.message);
      }
    };

    recognition.onend = () => {
      if (active === recognition) active = null;
      resolve({ alternatives, error, detail });
    };

    active = recognition;
    try {
      recognition.start();
    } catch (e) {
      active = null;
      resolve({ alternatives: [], error: "Other", detail: `${e?.name}: ${e?.message}` });
    }
  });
}

export function stop() {
  active?.stop();
}

export function abort() {
  active?.abort();
  active = null;
}
