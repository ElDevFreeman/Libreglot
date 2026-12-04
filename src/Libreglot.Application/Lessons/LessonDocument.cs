namespace Libreglot.Application.Lessons;

/// <summary>A lesson's Markdown split into its "##" sections, with the parts the page shows its own way already picked out.</summary>
public sealed record LessonDocument(string Title, string IntroHtml, IReadOnlyList<LessonSection> Sections)
{
    public LessonSection? Practice => Sections.FirstOrDefault(s => s.Kind == LessonSectionKind.Practice && s.Exercises.Count > 0);
}

public enum LessonSectionKind
{
    Scene,
    Grammar,
    Vocabulary,
    Phrases,
    Pronunciation,
    Practice
}

/// <param name="Id">Anchor of the section on the page ("vocabulario").</param>
/// <param name="Examples">Example sentences with a bold part (grammar and pronunciation), the source of the fill-the-gap drills.</param>
public sealed record LessonSection(string Id, string Title, LessonSectionKind Kind, IReadOnlyList<LessonBlock> Blocks, IReadOnlyList<LessonExample> Examples)
{
    public IReadOnlyList<DialogueLine> Dialogue => Blocks.OfType<DialogueBlock>().SelectMany(b => b.Lines).ToList();
    public IReadOnlyList<LessonPhrase> Phrases => Blocks.OfType<PhraseBlock>().SelectMany(b => b.Phrases).ToList();
    public IReadOnlyList<PracticeExercise> Exercises => Blocks.OfType<PracticeBlock>().SelectMany(b => b.Exercises).ToList();
}

public abstract record LessonBlock;

public sealed record HtmlBlock(string Html) : LessonBlock;

public enum CalloutKind
{
    Tip,
    Warning,
    Note
}

/// <summary>"> 💡 **Tip:** …": a highlighted box; the emoji of the Markdown becomes the box's icon.</summary>
public sealed record CalloutBlock(CalloutKind Kind, string Html) : LessonBlock;

/// <summary>Lines of the scene ("**Nora:** Hello!").</summary>
public sealed record DialogueBlock(IReadOnlyList<DialogueLine> Lines) : LessonBlock;

/// <param name="Text">The line without formatting, to be read aloud.</param>
public sealed record DialogueLine(string Speaker, string Html, string Text);

/// <summary>A two-column table of the vocabulary or useful phrases: target language, then translation.</summary>
public sealed record PhraseBlock(IReadOnlyList<LessonPhrase> Phrases) : LessonBlock;

public sealed record LessonPhrase(string Term, string Translation);

/// <summary>"I **am not** tired." as Before "I ", Gap "am not", After " tired.".</summary>
public sealed record LessonExample(string Before, string Gap, string After)
{
    public string Text => Before + Gap + After;
}

/// <summary>The "Practica" exercises, with their answers from the "Respuestas" box.</summary>
public sealed record PracticeBlock(IReadOnlyList<PracticeExercise> Exercises) : LessonBlock;

/// <param name="Instruction">The instruction without formatting.</param>
/// <param name="NoteHtml">Answers that couldn't be matched to the items, shown as a whole after checking.</param>
public sealed record PracticeExercise(int Number, string InstructionHtml, string Instruction, IReadOnlyList<PracticeItem> Items, string? NoteHtml = null)
{
    public bool IsGraded => Items.Any(i => i.HasAnswer);
}

/// <param name="Label">"a", "b"… or empty when the exercise has a single item.</param>
/// <param name="Prompt">The item without formatting, blanks included ("I ______ Sofía.").</param>
/// <param name="Answers">Accepted answers. Empty for open questions and answers that couldn't be read: the learner compares on their own.</param>
/// <param name="AnswerHtml">The answer (or the example, for open questions) as the lesson writes it.</param>
public sealed record PracticeItem(string Label, string PromptHtml, string Prompt, IReadOnlyList<string> Answers, string? AnswerHtml)
{
    public bool HasAnswer => Answers.Count > 0;
}
