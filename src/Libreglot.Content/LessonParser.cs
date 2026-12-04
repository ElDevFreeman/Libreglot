using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Libreglot.Application.Lessons;
using Markdig;

namespace Libreglot.Content;

/// <summary>
/// Reads a lesson's Markdown into a <see cref="LessonDocument"/>: the scene's dialogue, the vocabulary tables and the
/// "Practica" exercises with their answers become data; everything else stays Markdown rendered to HTML.
/// </summary>
internal static partial class LessonParser
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    public static string ToHtml(string markdown) => Markdown.ToHtml(markdown, Pipeline);

    public static LessonDocument Parse(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var title = "";
        var intro = new List<string>();
        var sections = new List<LessonSection>();
        var ids = new HashSet<string>();

        string? sectionTitle = null;
        var body = new List<string>();

        void Flush()
        {
            if (sectionTitle is null) return;
            var id = Slugify(sectionTitle);
            for (var n = 2; !ids.Add(id); n++) id = $"{Slugify(sectionTitle)}-{n}";
            sections.Add(ParseSection(id, sectionTitle, body));
            body.Clear();
        }

        foreach (var line in lines)
        {
            if (line.StartsWith("# ") && title == "" && sectionTitle is null)
            {
                title = Plain(line[2..]);
            }
            else if (line.StartsWith("## "))
            {
                Flush();
                sectionTitle = line[3..].Trim();
            }
            else if (sectionTitle is null)
            {
                intro.Add(line);
            }
            else
            {
                body.Add(line);
            }
        }
        Flush();

        return new LessonDocument(title, ToHtml(string.Join('\n', intro)).Trim(), sections);
    }

    public static LessonSectionKind KindOf(string title)
    {
        var t = Fold(title);
        if (t.Contains("escena") || t.Contains("episod") || t.Contains("fin de la temporada")) return LessonSectionKind.Scene;
        if (t.StartsWith("practica")) return LessonSectionKind.Practice;
        if (t.StartsWith("vocabulario") || t.StartsWith("palabras clave")) return LessonSectionKind.Vocabulary;
        if (t.StartsWith("frases")) return LessonSectionKind.Phrases;
        if (t.StartsWith("pronunciacion")) return LessonSectionKind.Pronunciation;
        return LessonSectionKind.Grammar;
    }

    private static LessonSection ParseSection(string id, string title, List<string> lines)
    {
        var kind = KindOf(title);
        var blocks = kind == LessonSectionKind.Practice ? ParsePractice(lines) : ParseBlocks(kind, lines);
        var examples = kind is LessonSectionKind.Grammar or LessonSectionKind.Pronunciation ? FindExamples(lines) : [];
        return new LessonSection(id, Plain(title), kind, blocks, examples);
    }

    private static List<LessonBlock> ParseBlocks(LessonSectionKind kind, List<string> lines)
    {
        var blocks = new List<LessonBlock>();
        var pending = new List<string>();

        void FlushPending()
        {
            blocks.AddRange(MarkdownBlocks(pending));
            pending.Clear();
        }

        for (var i = 0; i < lines.Count; i++)
        {
            if (kind == LessonSectionKind.Scene && DialogueRegex().Match(lines[i]) is { Success: true })
            {
                FlushPending();
                var dialogue = new List<DialogueLine>();
                for (; i < lines.Count; i++)
                {
                    if (lines[i].Trim() == "") continue;
                    var m = DialogueRegex().Match(lines[i]);
                    if (!m.Success) break;
                    dialogue.Add(new DialogueLine(m.Groups["who"].Value.Trim(), Inline(m.Groups["text"].Value), Plain(m.Groups["text"].Value)));
                }
                blocks.Add(new DialogueBlock(dialogue));
                i--;
                continue;
            }

            if (kind is LessonSectionKind.Vocabulary or LessonSectionKind.Phrases && lines[i].TrimStart().StartsWith('|'))
            {
                var table = new List<string>();
                for (; i < lines.Count && lines[i].TrimStart().StartsWith('|'); i++) table.Add(lines[i]);
                i--;
                var rows = table.Select(Cells).ToList();
                if (rows.Count >= 3 && rows.All(r => r.Count == 2) && IsSeparator(table[1]))
                {
                    FlushPending();
                    blocks.Add(new PhraseBlock(rows.Skip(2)
                        .Select(r => new LessonPhrase(Plain(r[0]), Plain(r[1])))
                        .Where(p => p.Term != "")
                        .ToList()));
                }
                else
                {
                    pending.AddRange(table);
                }
                continue;
            }

            pending.Add(lines[i]);
        }

        FlushPending();
        return blocks;
    }

    // ---- Practice ----

    private sealed class RawExercise(int number, string instruction)
    {
        public int Number { get; } = number;
        public string Instruction { get; set; } = instruction;
        public List<string> Body { get; } = [];
    }

    private static List<LessonBlock> ParsePractice(List<string> lines)
    {
        var before = new List<string>();
        var after = new List<string>();
        var exercises = new List<RawExercise>();
        var answers = new Dictionary<int, string>();
        var inAnswers = false;
        var answersDone = false;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.Contains("<details", StringComparison.OrdinalIgnoreCase)) { inAnswers = true; continue; }
            if (line.Contains("</details", StringComparison.OrdinalIgnoreCase)) { inAnswers = false; answersDone = true; continue; }

            if (inAnswers)
            {
                var m = AnswerLineRegex().Match(line);
                if (m.Success) answers[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)] = m.Groups[2].Value.Trim();
                else if (line.Trim() != "" && answers.Count > 0) answers[answers.Keys.Max()] += " " + line.Trim();
                continue;
            }

            if (answersDone || line.StartsWith('>'))
            {
                if (exercises.Count > 0 || answersDone) after.Add(line);
                else before.Add(line);
                continue;
            }

            if (TryHeader(line, out var number, out var instruction, out var rest))
            {
                var exercise = new RawExercise(number, instruction);
                if (rest != "") exercise.Body.Add(rest);
                exercises.Add(exercise);
                continue;
            }

            if (exercises.Count == 0) before.Add(line);
            else if (line.Trim() != "") exercises[^1].Body.Add(line.Trim());
        }

        var blocks = MarkdownBlocks(before);
        if (exercises.Count > 0)
            blocks.Add(new PracticeBlock(exercises.Select(e => BuildExercise(e, answers.GetValueOrDefault(e.Number))).ToList()));
        blocks.AddRange(MarkdownBlocks(after));
        return blocks;
    }

    /// <summary>
    /// Plain Markdown as HTML, with the tips, warnings and notes ("> 💡 **Tip:** …", "⚠️ …") taken out as callouts so
    /// the page shows an icon instead of the emoji.
    /// </summary>
    private static List<LessonBlock> MarkdownBlocks(List<string> lines)
    {
        var blocks = new List<LessonBlock>();
        var pending = new List<string>();

        void Flush()
        {
            if (pending.Any(l => l.Trim() != "")) blocks.Add(new HtmlBlock(ToHtml(string.Join('\n', pending))));
            pending.Clear();
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var quote = line.StartsWith('>');
            if (quote || WarningRegex().IsMatch(line))
            {
                var body = new List<string>();
                for (; i < lines.Count && lines[i].Trim() != "" && (!quote || lines[i].StartsWith('>')); i++)
                {
                    // Consecutive "⚠️" lines are separate warnings.
                    if (!quote && body.Count > 0 && WarningRegex().IsMatch(lines[i])) break;
                    body.Add(quote ? QuoteRegex().Replace(lines[i], "") : lines[i]);
                }
                i--;

                var text = string.Join('\n', body).Trim();
                var kind = text.StartsWith("💡") ? CalloutKind.Tip
                    : WarningRegex().IsMatch(text) ? CalloutKind.Warning
                    : CalloutKind.Note;
                Flush();
                // "⚠️ A. ⚠️ B.": the second one is just a new sentence.
                text = InnerWarningRegex().Replace(LeadingEmojiRegex().Replace(text, ""), "");
                blocks.Add(new CalloutBlock(kind, ToHtml(text)));
                continue;
            }

            // "- ⚠️ ~~I amn't~~ …": the list item stays, without the emoji.
            pending.Add(ListWarningRegex().Replace(line, "$1"));
        }

        Flush();
        return blocks;
    }

    // "**1. Completa con *am*.** rest" — the bold ends at the first "**" not followed by another "*".
    private static bool TryHeader(string line, out int number, out string instruction, out string rest)
    {
        number = 0;
        instruction = rest = "";
        var m = HeaderStartRegex().Match(line);
        if (!m.Success) return false;

        var start = m.Length;
        var end = -1;
        for (var i = start; i + 1 < line.Length; i++)
        {
            if (line[i] == '*' && line[i + 1] == '*' && (i + 2 == line.Length || line[i + 2] != '*'))
            {
                end = i;
                break;
            }
        }
        if (end < 0) return false;

        number = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        instruction = line[start..end].Trim();
        rest = line[(end + 2)..].Trim();
        return true;
    }

    private static PracticeExercise BuildExercise(RawExercise raw, string? answer)
    {
        var instruction = raw.Instruction;
        var items = new List<(string Label, string Text)>();

        if (raw.Body.Any(l => SplitLabels(l).Labeled.Count > 0))
        {
            // Text before the first "a)" belongs to the instruction; text on a line of its own, to the item above.
            foreach (var line in raw.Body)
            {
                var (head, parts) = SplitLabels(line);
                if (head != "")
                {
                    if (items.Count == 0) instruction += " " + head;
                    else items[^1] = (items[^1].Label, items[^1].Text + " " + head);
                }
                items.AddRange(parts);
            }
        }
        else
        {
            items.AddRange(raw.Body.Select(l => ("", l)));
        }

        // Instruction alone ("Deletrea tu nombre en voz alta."): one item to answer it.
        if (items.Count == 0) items.Add(("", ""));

        var open = answer is not null && OpenAnswerRegex().IsMatch(answer);
        // "2 · 1" or "b - a - d - c": an order, not something to type.
        var itemAnswers = answer is not null && OrderAnswerRegex().IsMatch(answer) ? null : MatchAnswers(items, answer);
        string? note = null;
        if (answer is not null && itemAnswers is null) note = Inline(answer);

        var practiceItems = items.Select((item, i) =>
        {
            var a = itemAnswers?[i];
            var accepted = a is null || open ? [] : Alternatives(a);
            return new PracticeItem(item.Label, Inline(item.Text), Plain(item.Text), accepted, a is null ? null : Inline(a));
        }).ToList();

        return new PracticeExercise(raw.Number, Inline(instruction), Plain(instruction), practiceItems, note);
    }

    private static string?[]? MatchAnswers(List<(string Label, string Text)> items, string? answer)
    {
        if (answer is null) return null;
        var result = new string?[items.Count];

        var (head, parts) = SplitLabels(answer);
        if (parts.Count > 0 && items.All(i => i.Label != ""))
        {
            foreach (var (label, text) in parts)
            {
                var index = items.FindIndex(i => i.Label == label);
                if (index >= 0) result[index] = CleanAnswer(text);
            }
            return result.All(r => r is null) ? null : result;
        }

        if (items.Count == 1) return [CleanAnswer(answer)];
        if (parts.Count > 0) return null;

        var pieces = answer.Split(" · ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (pieces.Length != items.Count) return null;
        for (var i = 0; i < pieces.Length; i++)
        {
            var piece = pieces[i];
            // "a-2 · b-4": the matching exercises give the letter of the item first.
            var m = Regex.Match(piece, @"^([a-h])\s*[-–]\s*(.+)$");
            if (m.Success && (items[i].Label == "" || items[i].Label == m.Groups[1].Value)) piece = m.Groups[2].Value;
            result[i] = CleanAnswer(piece);
        }
        return result;
    }

    private static string CleanAnswer(string text) => text.Trim().TrimEnd('·').Trim();

    /// <summary>Accepted answers: "I'm not / I am not" are two; "No, it isn't. (No, it's not.)" too.</summary>
    internal static IReadOnlyList<string> Alternatives(string answerMarkdown)
    {
        var text = Plain(answerMarkdown);
        var result = new List<string>();

        var paren = TrailingParenRegex().Match(text);
        if (paren.Success)
        {
            text = text[..paren.Index].Trim();
            var inner = paren.Groups[1].Value.Trim();
            if (EndsSentence(text) && EndsSentence(inner)) result.AddRange(inner.Split(" / ").Select(s => s.Trim()));
        }

        result.InsertRange(0, text.Split(" / ").Select(s => s.Trim()));
        return result.Where(s => s != "" && !s.Contains('→')).Distinct().ToList();
    }

    private static bool EndsSentence(string s) => s.Length > 0 && ".?!".Contains(s[^1]);

    /// <summary>Text before the first "a)" and the labeled parts, only if the labels run a, b, c… in order.</summary>
    private static (string Head, List<(string Label, string Text)> Labeled) SplitLabels(string line)
    {
        var accepted = new List<Match>();
        var expected = 'a';
        foreach (Match m in LabelRegex().Matches(line))
        {
            if (m.Groups[1].Value[0] != expected) continue;
            accepted.Add(m);
            expected++;
        }
        if (accepted.Count == 0) return (line.Trim(), []);

        var head = line[..accepted[0].Index].Trim();
        var parts = new List<(string, string)>();
        for (var i = 0; i < accepted.Count; i++)
        {
            var start = accepted[i].Index + accepted[i].Length;
            var end = i + 1 < accepted.Count ? accepted[i + 1].Index : line.Length;
            parts.Add((accepted[i].Groups[1].Value, line[start..end].Trim().TrimEnd('·').Trim()));
        }
        return (head, parts);
    }

    // ---- Examples for the fill-the-gap drills ----

    private static List<LessonExample> FindExamples(List<string> lines)
    {
        var segments = new List<string>();
        foreach (var line in lines)
        {
            var t = line.Trim();
            if (t.StartsWith('|'))
            {
                if (!IsSeparator(t)) segments.AddRange(Cells(t));
            }
            else if (ListItemRegex().Match(t) is { Success: true } m)
            {
                segments.Add(m.Groups[1].Value);
            }
        }

        var examples = new List<LessonExample>();
        foreach (var segment in segments.SelectMany(s => s.Split(["→", "—", " / "], StringSplitOptions.TrimEntries)))
        {
            if (ToExample(segment) is { } example && examples.All(e => e.Text != example.Text)) examples.Add(example);
        }
        return examples;
    }

    private static LessonExample? ToExample(string markdown)
    {
        var s = ItalicNoteRegex().Replace(markdown, "").Trim();
        if (s.Contains("~~") || s.Contains("__")) return null;
        var bold = BoldRegex().Match(s);
        if (!bold.Success) return null;

        var before = StripMarks(s[..bold.Index]);
        var gap = StripMarks(bold.Groups[1].Value).Trim();
        var after = StripMarks(s[(bold.Index + bold.Length)..]);
        var text = (before + gap + after).Trim();

        if (gap.Length is 0 or > 25 || !(before + after).Any(char.IsLetter)) return null;
        // Only whole sentences: rules ("+ adj."), pronunciations ("[mer]") and notes in parentheses are left out.
        if (text.IndexOfAny(['+', '[', ']', '(', ')', '/', ':', ';', '=', '"', '“']) >= 0 || !EndsSentence(text)) return null;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (words is < 3 or > 14 || LooksSpanish(text)) return null;

        return new LessonExample(before.TrimStart(), gap, after.TrimEnd());
    }

    private static readonly HashSet<string> SpanishWords =
    [
        "el", "los", "las", "del", "con", "para", "por", "una", "pero", "muy", "también", "verbo", "verbos", "después",
        "antes", "cuando", "usa", "usamos", "significa", "ejemplo", "aquí", "sin", "hay", "sujeto", "palabra", "forma",
        "pregunta", "respuesta", "negativo", "afirmativo", "siempre", "nunca", "otra", "mismo", "dice", "puedes", "eres",
        "estás", "está", "soy", "estoy", "tú", "yo", "mi", "qué", "cómo", "dónde"
    ];

    private static bool LooksSpanish(string text)
    {
        if (text.Contains('¿') || text.Contains('¡') || text.Contains('ñ')) return true;
        return WordRegex().Matches(text.ToLowerInvariant()).Any(w => SpanishWords.Contains(w.Value));
    }

    // ---- Helpers ----

    private static List<string> Cells(string row) =>
        row.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToList();

    private static bool IsSeparator(string row) => SeparatorRegex().IsMatch(row.Trim());

    private static string StripMarks(string s) => s.Replace("*", "").Replace("`", "");

    /// <summary>One line of Markdown as inline HTML (no surrounding paragraph).</summary>
    internal static string Inline(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "";
        var html = Markdown.ToHtml(markdown.Trim(), Pipeline).Trim();
        if (html.StartsWith("<p>") && html.EndsWith("</p>") && html.IndexOf("<p>", 3, StringComparison.Ordinal) < 0)
            html = html[3..^4];
        return html;
    }

    internal static string Plain(string markdown) =>
        string.IsNullOrWhiteSpace(markdown) ? "" : Markdown.ToPlainText(markdown.Trim(), Pipeline).Trim().ReplaceLineEndings(" ");

    private static string Fold(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString().Trim();
    }

    private static string Slugify(string title)
    {
        var slug = Regex.Replace(Fold(Plain(title)), "[^a-z0-9]+", "-").Trim('-');
        return slug == "" ? "seccion" : slug;
    }

    [GeneratedRegex(@"^\*\*(?<who>[^*:\n]{1,40}?)\s?:\*\*\s*(?<text>\S.*)$")]
    private static partial Regex DialogueRegex();

    [GeneratedRegex(@"^\s*⚠\uFE0F?")]
    private static partial Regex WarningRegex();

    [GeneratedRegex(@"^(\s*[-*]\s+)⚠\uFE0F?\s*")]
    private static partial Regex ListWarningRegex();

    [GeneratedRegex(@"(?<=\S\s)⚠\uFE0F?\s*")]
    private static partial Regex InnerWarningRegex();

    [GeneratedRegex(@"^>\s?")]
    private static partial Regex QuoteRegex();

    [GeneratedRegex(@"^\s*(?:\p{So}|\p{Cs}{2})\uFE0F?\s*")]
    private static partial Regex LeadingEmojiRegex();

    [GeneratedRegex(@"^\*\*(\d+)\.\s*")]
    private static partial Regex HeaderStartRegex();

    [GeneratedRegex(@"^(\d+)\.\s+(.*)$")]
    private static partial Regex AnswerLineRegex();

    [GeneratedRegex(@"(?:^|(?<=[\s·]))([a-h])\)\s")]
    private static partial Regex LabelRegex();

    [GeneratedRegex(@"^\s*(\*\*)?\s*(respuestas? libres?|ejemplos?\b|ej\.|p\. ej\.)|respuestas posibles", RegexOptions.IgnoreCase)]
    private static partial Regex OpenAnswerRegex();

    [GeneratedRegex(@"^\s*[\da-h]\)?(\s*[-–,·→]?\s*[\da-h]\)?)+\s*\.?\s*$")]
    private static partial Regex OrderAnswerRegex();

    [GeneratedRegex(@"\(([^()]*)\)\s*$")]
    private static partial Regex TrailingParenRegex();

    [GeneratedRegex(@"^\s*[-*]\s+(.*)$")]
    private static partial Regex ListItemRegex();

    [GeneratedRegex(@"\*\([^)]*\)\*|\*\*\([^)]*\)\*\*")]
    private static partial Regex ItalicNoteRegex();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"^\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?$")]
    private static partial Regex SeparatorRegex();
}
