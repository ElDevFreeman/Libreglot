# generate-audio

Pre-generates the audio of a course (`src/Libreglot.Shared/wwwroot/audio/{course}/*.mp3`) with free voices, so the app
sounds the same everywhere and works offline:

- **Dictation phrases** (`dictation.json`): each one with the voice of its `speaker`; without one, the narrator's.
- **Course sentences** (`sentences.json`, also used by the dictation): no character of their own, so each sentence gets
  one of the course's characters (or the narrator), always the same for the same text (`CourseAudio.SentenceSpeaker`).
- **Lesson dialogue** (`lessons/*.md`, the `**Who:** Text` lines of the scene sections): each line with the voice of its
  character, without the stage directions in parentheses (`(sonríe)`).

If a file is missing, the app falls back to the system TTS with a voice of the speaker's gender when the device has one.

- Engine: [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache-2.0) and [ffmpeg](https://ffmpeg.org/).
- English: [Kokoro-82M](https://github.com/hexgrad/kokoro) v0.19 (Apache-2.0), int8 build.
- French: [Piper](https://github.com/rhasspy/piper) VITS voices trained on free data: `siwis-medium` (CC BY 4.0),
  `upmc-medium` jessica/pierre (CC BY-SA 4.0), `tom-medium` and `tjiho-model1` (AGPL-3.0).
  Not used: `miro-high` (CC BY-NC-SA, non-commercial is not free).

## Voices and genders

- Every speaker id has its voice in `voices.{language}.json`. A voice is either a Kokoro speaker id (`3`), a Kokoro
  voice with tweaks (`{ "sid": 10, "speed": 1.08, "pitch": 1.0 }`) or a Piper model:
  `{ "model": "vits-piper-fr_FR-siwis-medium", "sid": 0, "speed": 1.0, "pitch": 1.0 }`.
  `pitch` (via ffmpeg's rubberband filter) and `speed` let one model voice several characters.
- Every speaker id has its gender in the course's `course.json` → `"genders"` (`"female"` / `"male"`). The app uses it to
  pick the system voice when there is no file; the tests check that each voice of `voices.*.json` has that gender:
  - Kokoro v0.19 female: 0 af, 1 af_bella, 2 af_nicole, 3 af_sarah, 4 af_sky, 7 bf_emma, 8 bf_isabella.
    Male: 5 am_adam, 6 am_michael, 9 bm_george, 10 bm_lewis.
  - Piper female: siwis, upmc sid 0 (jessica). Male: upmc sid 1 (pierre), tom, tjiho.
- Speaker ids of the lessons come from the dialogue label (`CourseCast.SpeakerId`): the display name of `course.json`
  `"speakers"` (`Mr. Whitfield` → `whitfield`), a trailing note is dropped (`Carmen (on screen)` → `carmen`), a narrated role
  is the role (`Narrador (vendedora)` → `vendedora`), `Narrator`/`Narrador`/`All`/`Todos` are the narrator, and other
  labels become a slug (`Call handler` → `call-handler`). A new minor role needs an entry in `voices.*.json` and in
  `"genders"`; the generator and `CourseVoicesTests` list the missing ones.
- Characters who talk in the same scene should have different voices (or at least different pitch/speed).

File names are `CourseAudio.FileName` (Libreglot.Application): a hash of speaker + text, shared by the generator and the
app. Edit a line and rerun; unused files are removed.

## Requirements

1. `sherpa-onnx-offline-tts` **v1.12.x** (v2.x needs an external lexicon for Kokoro):
   <https://github.com/k2-fsa/sherpa-onnx/releases/tag/v1.12.40> (Windows: `sherpa-onnx-v1.12.40-win-x64-shared-MD-Release.tar.bz2`).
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
  [--course en-es] [--jobs 4] [--threads 2] [--force] [--dry-run]

# French (Piper): --model is the folder holding the vits-piper-* folders
dotnet run --project tools/generate-audio -- --course fr-es `
  --tts path\to\sherpa-onnx-offline-tts.exe --model path\to\piper-fr --ffmpeg path\to\ffmpeg.exe
```

`--tts` and `--model` can also come from the `SHERPA_TTS` and `KOKORO_DIR` environment variables.
Only new or changed lines are generated unless `--force` is passed. `--dry-run` lists the lines of each source and, per
speaker, its gender, voice and how many files are missing, without generating anything. `--jobs` × `--threads` should
not exceed the CPU cores (Kokoro runs at about real time on 2 threads: the whole English course takes a few hours).
