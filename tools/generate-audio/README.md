# generate-audio

Pre-generates the dictation audio of a course (`src/Libreglot.Shared/wwwroot/audio/{course}/*.mp3`) with free voices,
so the app sounds the same everywhere and works offline. If a file is missing, the app falls back to the system TTS.

- Engine: [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache-2.0) and [ffmpeg](https://ffmpeg.org/).
- English: [Kokoro-82M](https://github.com/hexgrad/kokoro) v0.19 (Apache-2.0), int8 build.
- French: [Piper](https://github.com/rhasspy/piper) VITS voices trained on free data: `siwis-medium` (CC BY 4.0),
  `upmc-medium` jessica/pierre (CC BY-SA 4.0), `tom-medium` and `tjiho-model1` (AGPL-3.0).
  Not used: `miro-high` (CC BY-NC-SA, non-commercial is not free).
- Each character in `dictation.json` (`speaker`) has its own voice in `voices.{language}.json`. A voice is either a
  Kokoro speaker id (`3`) or a Piper model: `{ "model": "vits-piper-fr_FR-siwis-medium", "sid": 0, "speed": 1.0, "pitch": 1.0 }`.
  `pitch` (via ffmpeg's rubberband filter) and `speed` let one model voice several characters.
- File names are a hash of speaker + text: edit a phrase and rerun; unused files are removed.

## Requirements

1. `sherpa-onnx-offline-tts` **v1.12.x** (v2.x needs an external lexicon for Kokoro):
   <https://github.com/k2-fsa/sherpa-onnx/releases/tag/v1.12.40>
2. Models from <https://github.com/k2-fsa/sherpa-onnx/releases/tag/tts-models>:
   - English: `kokoro-int8-en-v0_19`.
   - French: `vits-piper-fr_FR-siwis-medium`, `vits-piper-fr_FR-upmc-medium`, `vits-piper-fr_FR-tom-medium`,
     `vits-piper-fr_FR-tjiho-model1`, extracted side by side in one folder.
3. ffmpeg with libmp3lame and rubberband.

## Usage

```powershell
# English (Kokoro): --model is the kokoro folder
dotnet run --project tools/generate-audio -- `
  --tts path\to\sherpa-onnx-offline-tts.exe `
  --model path\to\kokoro-int8-en-v0_19 `
  --ffmpeg path\to\ffmpeg.exe `
  [--course en-es] [--jobs 4] [--force]

# French (Piper): --model is the folder holding the vits-piper-* folders
dotnet run --project tools/generate-audio -- --course fr-es `
  --tts path\to\sherpa-onnx-offline-tts.exe --model path\to\piper-fr --ffmpeg path\to\ffmpeg.exe
```

`--tts` and `--model` can also come from the `SHERPA_TTS` and `KOKORO_DIR` environment variables.
Only new or changed phrases are generated unless `--force` is passed.
