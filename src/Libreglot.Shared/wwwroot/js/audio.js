// Plays pregenerated MP3s. Resolves true when playback ends (or is stopped), false if the file can't be played.
let current = null;

export function play(url, rate, progress) {
  stop();

  return new Promise(resolve => {
    const audio = new Audio(url);
    audio.preservesPitch = true;
    audio.playbackRate = rate;
    current = audio;

    let last = -1;
    let frame = 0;
    const report = value => {
      const rounded = Math.round(value * 100) / 100;
      if (progress && rounded > last) {
        last = rounded;
        progress.invokeMethodAsync("Report", rounded).catch(() => {});
      }
    };
    const tick = () => {
      if (audio.duration > 0) report(Math.min(audio.currentTime / audio.duration, 0.99));
      frame = requestAnimationFrame(tick);
    };
    const finish = ok => {
      cancelAnimationFrame(frame);
      if (current === audio) current = null;
      if (ok) report(1);
      resolve(ok);
    };

    audio.onplaying = () => { cancelAnimationFrame(frame); frame = requestAnimationFrame(tick); };
    audio.onended = () => finish(true);
    audio.onerror = () => finish(false);
    audio.onpause = () => { if (!audio.ended) finish(true); };
    audio.play().catch(() => finish(false));
  });
}

export function stop() {
  if (!current) return;
  const audio = current;
  current = null;
  audio.pause();
}
