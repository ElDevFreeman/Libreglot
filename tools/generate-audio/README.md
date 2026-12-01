# generate-audio

Pre-generates the dictation audio of a course (`src/Libreglot.Shared/wwwroot/audio/{course}/*.mp3`) with free voices,
so the app sounds the same everywhere and works offline. If a file is missing, the app falls back to the system TTS.

- Voices: [Kokoro-82M](https://github.com/hexgrad/kokoro) v0.19 (Apache-2.0), int8 build from
  [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache-2.0).
- Each character in `dictation.json` (`speaker`) has its own voice in `voices.{language}.json`.
- File names are a hash of speaker + text: edit a phrase and rerun; unused files are removed.

## Requirements

1. `sherpa-onnx-offline-tts` **v1.12.x** (v2.x needs an external lexicon for Kokoro):
   <https://github.com/k2-fsa/sherpa-onnx/releases/tag/v1.12.40>
2. The model `kokoro-int8-en-v0_19`: <https://github.com/k2-fsa/sherpa-onnx/releases/tag/tts-models>
3. [ffmpeg](https://ffmpeg.org/) with libmp3lame.

## Usage

```powershell
dotnet run --project tools/generate-audio -- `
  --tts path\to\sherpa-onnx-offline-tts.exe `
  --model path\to\kokoro-int8-en-v0_19 `
  --ffmpeg path\to\ffmpeg.exe `
  [--course en-es] [--jobs 4] [--force]
```

`--tts` and `--model` can also come from the `SHERPA_TTS` and `KOKORO_DIR` environment variables.
Only new or changed phrases are generated unless `--force` is passed.
