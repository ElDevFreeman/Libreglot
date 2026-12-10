// Generates the MP3s of a course (dictation phrases, course sentences and lesson dialogue) with Kokoro or Piper
// (via sherpa-onnx) and ffmpeg. See README.md.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;
using Libreglot.Content;
using Libreglot.Domain.Entities;

var opts = ParseArgs(args);
var repo = FindRepoRoot();
var course = opts.GetValueOrDefault("course", "en-es");
var tts = opts.GetValueOrDefault("tts") ?? Environment.GetEnvironmentVariable("SHERPA_TTS")
          ?? throw new ArgumentException("--tts <path to sherpa-onnx-offline-tts.exe> (or SHERPA_TTS) is required");
// Kokoro: --model is the kokoro folder. Piper (VITS): --model is a folder holding the vits-piper-* model folders.
var model = opts.GetValueOrDefault("model") ?? Environment.GetEnvironmentVariable("KOKORO_DIR")
            ?? throw new ArgumentException("--model <model folder> (or KOKORO_DIR) is required");
var ffmpeg = opts.GetValueOrDefault("ffmpeg", "ffmpeg");
var jobs = int.Parse(opts.GetValueOrDefault("jobs", Math.Max(1, Environment.ProcessorCount / 3).ToString()));
var threads = int.Parse(opts.GetValueOrDefault("threads", "2"));
var force = opts.ContainsKey("force");
var dryRun = opts.ContainsKey("dry-run");

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
// The course is read with the app's own repositories and lesson parser, so the lines and file names are the app's.
var store = new ContentStore(new FolderContentSource(Path.Combine(repo, "src", "Libreglot.Content", "Courses")));
var cast = await new ContentCourseCastRepository(store).GetAsync(course);
var lines = new List<(string Source, LineAudio Line)>();
foreach (var phrase in await new ContentDictationRepository(store).GetByLevelAsync(course, null))
    lines.Add(("dictation", CourseAudio.ForDictation(phrase, fromSentences: false, cast)));
foreach (var sentence in await new ContentSentenceRepository(store).GetByLevelAsync(course, null))
    lines.Add(("sentences", CourseAudio.ForDictation(new DictationPhrase(sentence.Sentence, "", "", sentence.Level), fromSentences: true, cast)));
var lessons = new ContentLessonRepository(store);
foreach (var lesson in await lessons.GetAllAsync(course))
foreach (var line in (await lessons.GetDocumentAsync(course, lesson.Slug))?.Sections.SelectMany(s => s.Dialogue) ?? [])
    if (CourseAudio.ForDialogue(line, cast) is { } audio) lines.Add(("lessons", audio));
// A voice is a Kokoro speaker id (number) or { "model": "vits-piper-…", "sid": 0, "speed": 1.0, "pitch": 1.0 }.
var voices = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, $"voices.{course.Split('-')[0]}.json")), json)!
    .Where(kv => kv.Value.ValueKind is JsonValueKind.Number or JsonValueKind.Object)
    .ToDictionary(kv => kv.Key, kv => kv.Value.ValueKind == JsonValueKind.Number
        ? new Voice(null, kv.Value.GetInt32(), 1, 1)
        : kv.Value.Deserialize<Voice>(json)!);

var outDir = Path.Combine(repo, "src", "Libreglot.Shared", "wwwroot", "audio", course);
Directory.CreateDirectory(outDir);

var work = lines
    .Select(l => (l.Line.Text, l.Line.Speaker, File: l.Line.FileName, l.Line.Gender))
    .DistinctBy(p => p.File)
    .ToList();

var unknown = work.Select(w => w.Speaker).Distinct().Where(s => !voices.ContainsKey(s)).ToList();
if (unknown.Count > 0) throw new InvalidDataException($"No voice for: {string.Join(", ", unknown)} (add them to voices.*.json and course.json \"genders\")");
var genderless = work.Where(w => w.Gender == VoiceGender.Unknown).Select(w => w.Speaker).Distinct().ToList();
if (genderless.Count > 0) throw new InvalidDataException($"No gender for: {string.Join(", ", genderless)} (add them to course.json \"genders\")");

var todo = work.Where(w => force || !File.Exists(Path.Combine(outDir, w.File))).ToList();
foreach (var source in lines.GroupBy(l => l.Source))
    Console.WriteLine($"{course} {source.First().Source}: {source.Select(l => l.Line.FileName).Distinct().Count()} lines");
Console.WriteLine($"{course}: {work.Count} files, {todo.Count} to generate, {jobs} jobs");
if (dryRun)
{
    var missing = todo.Select(w => w.File).ToHashSet();
    foreach (var speaker in work.GroupBy(w => w.Speaker).OrderBy(s => s.First().Speaker))
        Console.WriteLine($"  {speaker.First().Speaker,-16} {speaker.First().Gender,-6} {voices[speaker.First().Speaker]} {speaker.Count()} files, {speaker.Count(w => missing.Contains(w.File))} missing");
    return 0;
}
var tmp = Directory.CreateTempSubdirectory("libreglot-audio-").FullName;

var errors = new ConcurrentBag<string>();
var done = 0;
var watch = Stopwatch.StartNew();
await Parallel.ForEachAsync(todo, new ParallelOptions { MaxDegreeOfParallelism = jobs }, async (w, ct) =>
{
    var wav = Path.Combine(tmp, Path.ChangeExtension(w.File, ".wav"));
    try
    {
        var voice = voices[w.Speaker];
        string[] engine = voice.Model is null
            ? [$"--kokoro-model={model}/model.int8.onnx", $"--kokoro-voices={model}/voices.bin",
               $"--kokoro-tokens={model}/tokens.txt", $"--kokoro-data-dir={model}/espeak-ng-data",
               FormattableString.Invariant($"--kokoro-length-scale={1 / (voice.Speed > 0 ? voice.Speed : 1)}")]
            : PiperArgs(Path.Combine(model, voice.Model), voice.Speed > 0 ? voice.Speed : 1);
        await RunAsync(tts, [.. engine, $"--num-threads={threads}", $"--sid={voice.Sid}", $"--output-filename={wav}", w.Text], ct);
        // Mono MP3 ~48 kbps; a short fade avoids clicks; trailing silence is trimmed. Pitch shifts one model into
        // several characters (rubberband keeps the tempo).
        var pitch = voice.Pitch is > 0 and not 1 ? FormattableString.Invariant($"rubberband=pitch={voice.Pitch},") : "";
        await RunAsync(ffmpeg, [
            "-y", "-loglevel", "error", "-i", wav,
            "-af", $"{pitch}areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse,afade=t=in:d=0.01",
            "-ac", "1", "-ar", "24000", "-c:a", "libmp3lame", "-b:a", "48k", Path.Combine(outDir, w.File)], ct);
        Console.WriteLine($"[{Interlocked.Increment(ref done)}/{todo.Count}] {w.Speaker,-9} {w.Text}");
    }
    catch (Exception ex)
    {
        errors.Add($"{w.File} \"{w.Text}\": {ex.Message}");
    }
    finally
    {
        File.Delete(wav);
    }
});

var keep = work.Select(w => w.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
var removed = 0;
foreach (var file in Directory.EnumerateFiles(outDir, "*.mp3"))
    if (!keep.Contains(Path.GetFileName(file))) { File.Delete(file); removed++; }

Directory.Delete(tmp, true);
Console.WriteLine($"Done in {watch.Elapsed:mm\\:ss}. Removed {removed} unused files.");
foreach (var e in errors) Console.Error.WriteLine("ERROR " + e);
return errors.IsEmpty ? 0 : 1;

static async Task RunAsync(string exe, IEnumerable<string> arguments, CancellationToken ct)
{
    var psi = new ProcessStartInfo(exe) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
    foreach (var a in arguments) psi.ArgumentList.Add(a);
    using var process = Process.Start(psi)!;
    var stderr = process.StandardError.ReadToEndAsync(ct);
    _ = process.StandardOutput.ReadToEndAsync(ct);
    await process.WaitForExitAsync(ct);
    if (process.ExitCode != 0)
        throw new InvalidOperationException($"{Path.GetFileName(exe)} exited with {process.ExitCode}: {(await stderr).Trim().Split('\n').LastOrDefault()}");
}

static Dictionary<string, string> ParseArgs(string[] args)
{
    var result = new Dictionary<string, string>();
    for (var i = 0; i < args.Length; i++)
    {
        if (!args[i].StartsWith("--")) continue;
        var key = args[i][2..];
        result[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
    }
    return result;
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "Libreglot.slnx"))) return dir.FullName;
    throw new DirectoryNotFoundException("Run inside the Libreglot repository.");
}

static string[] PiperArgs(string dir, double speed)
{
    var onnx = Directory.EnumerateFiles(dir, "*.onnx").Single();
    return [$"--vits-model={onnx}", $"--vits-tokens={dir}/tokens.txt", $"--vits-data-dir={dir}/espeak-ng-data",
            FormattableString.Invariant($"--vits-length-scale={1 / speed}")];
}

internal sealed record Voice(string? Model, int Sid, double Speed, double Pitch);

/// <summary>Reads the course files from src/Libreglot.Content/Courses.</summary>
internal sealed class FolderContentSource(string root) : IContentSource
{
    public Task<IReadOnlyList<string>> GetCourseIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(Directory.EnumerateDirectories(root)
            .Where(d => File.Exists(Path.Combine(d, "course.json"))).Select(Path.GetFileName).OfType<string>().Order().ToList());

    public async Task<string?> ReadTextAsync(string courseId, string file, CancellationToken ct = default)
    {
        var path = Path.Combine(root, courseId, file);
        return File.Exists(path) ? await File.ReadAllTextAsync(path, ct) : null;
    }
}
