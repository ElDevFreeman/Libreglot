using Libreglot.Application.Lessons;
using Libreglot.Content;
using Libreglot.Domain.Entities;
using Libreglot.Infrastructure.Content;

namespace Libreglot.Application.Tests.Content;

public class LessonParserTests
{
    private const string Sample = """
        # Unit 1 — Hello

        *Intro.*

        ## La escena

        Es lunes.

        **Nora:** Hello! I'm Nora, your English teacher.

        **Sofía:** Hi! I'm Sofía.

        > **Notas:** algo.

        ## Gramática

        - I **am not** tired. → *I'm not tired.*
        - She **is not** here.

        ## Vocabulario

        | Inglés | Español |
        |--------|---------|
        | hello / hi | hola |
        | city | ciudad |

        ## Practica

        **1. Completa con am, are o is.**
        a) I ______ Sofía. · b) ______ you from London?

        **2. Escribe la contracción.**
        a) I am not → ______ · b) you are → ______

        **3. Responde.** What does Sofía look like?

        **4. Ordena.**
        1) Sure. · 2) Hi.

        <details><summary>Respuestas</summary>

        1. a) am · b) Are
        2. a) I'm not · b) you're / you are
        3. Ejemplo: She has short hair.
        4. 2 · 1

        </details>

        > 💡 **Tip:** bye.
        """;

    [Fact]
    public void Splits_the_lesson_into_sections()
    {
        var doc = LessonParser.Parse(Sample);

        Assert.Equal("Unit 1 — Hello", doc.Title);
        Assert.Equal(["la-escena", "gramatica", "vocabulario", "practica"], doc.Sections.Select(s => s.Id));
        Assert.Equal([LessonSectionKind.Scene, LessonSectionKind.Grammar, LessonSectionKind.Vocabulary, LessonSectionKind.Practice],
            doc.Sections.Select(s => s.Kind));
    }

    [Fact]
    public void Reads_the_dialogue_and_the_vocabulary()
    {
        var doc = LessonParser.Parse(Sample);

        var lines = doc.Sections[0].Dialogue;
        Assert.Equal(["Nora", "Sofía"], lines.Select(l => l.Speaker));
        Assert.Equal("Hello! I'm Nora, your English teacher.", lines[0].Text);
        Assert.Equal([new LessonPhrase("hello / hi", "hola"), new LessonPhrase("city", "ciudad")], doc.Sections[2].Phrases);
    }

    [Fact]
    public void Picks_the_bold_part_of_grammar_examples()
    {
        var examples = LessonParser.Parse(Sample).Sections[1].Examples;

        Assert.Contains(new LessonExample("I ", "am not", " tired."), examples);
        Assert.Contains(new LessonExample("She ", "is not", " here."), examples);
    }

    [Fact]
    public void Matches_each_practice_item_with_its_answer()
    {
        var exercises = LessonParser.Parse(Sample).Practice!.Exercises;

        Assert.Equal(4, exercises.Count);
        Assert.Equal(["a", "b"], exercises[0].Items.Select(i => i.Label));
        Assert.Equal("I ______ Sofía.", exercises[0].Items[0].Prompt);
        Assert.Equal(["am"], exercises[0].Items[0].Answers);
        Assert.Equal(["you're", "you are"], exercises[1].Items[1].Answers);

        // Open question: shown with its example, not graded.
        var open = Assert.Single(exercises[2].Items);
        Assert.False(open.HasAnswer);
        Assert.Contains("short hair", open.AnswerHtml);
        Assert.Equal("What does Sofía look like?", open.Prompt);

        // Answers that can't be matched to items are shown as a whole.
        Assert.False(exercises[3].IsGraded);
        Assert.NotNull(exercises[3].NoteHtml);
    }

    [Fact]
    public void Tips_and_warnings_become_callouts_without_the_emoji()
    {
        var doc = LessonParser.Parse("""
            ## Gramática

            ⚠️ ~~I amn't~~ no existe.

            - ⚠️ Ojo con **is**.

            ## Practica

            **1. Escribe.** a) hi

            > 💡 **Tip:** bye.
            """);

        var grammar = doc.Sections[0].Blocks;
        var warning = Assert.IsType<CalloutBlock>(grammar[0]);
        Assert.Equal(CalloutKind.Warning, warning.Kind);
        Assert.DoesNotContain("⚠", warning.Html);
        Assert.DoesNotContain("⚠", Assert.IsType<HtmlBlock>(grammar[1]).Html);

        var tip = Assert.IsType<CalloutBlock>(doc.Sections[1].Blocks[^1]);
        Assert.Equal(CalloutKind.Tip, tip.Kind);
        Assert.DoesNotContain("💡", tip.Html);
        Assert.Contains("Tip:", tip.Html);
    }

    [Theory]
    [InlineData("I'm not", "i'm not")]
    [InlineData("Are", "are")]
    [InlineData("where the gym is", "Can you tell me where the gym is?")]
    [InlineData("Nice to meet you.", "nice to meet you")]
    public void Answers_are_compared_loosely(string expected, string given) =>
        Assert.True(LessonPracticeService.Matches([expected], given));

    [Theory]
    [InlineData("am", "I am")]
    [InlineData("is", "are")]
    public void Short_answers_must_be_exact(string expected, string given) =>
        Assert.False(LessonPracticeService.Matches([expected], given));
}

public class LessonContentTests
{
    private static readonly ContentStore Store = new(new EmbeddedContentSource());

    public static TheoryData<string> CourseIds => new(Store.GetCourseIdsAsync().Result);

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Most_practice_items_can_be_checked(string courseId)
    {
        var repository = new ContentLessonRepository(Store);
        var items = new List<PracticeItem>();
        foreach (var lesson in await repository.GetAllAsync(courseId))
        {
            var doc = await repository.GetDocumentAsync(courseId, lesson.Slug);
            if (doc?.Practice is { } practice) items.AddRange(practice.Exercises.SelectMany(e => e.Items));
        }

        Assert.NotEmpty(items);
        Assert.True(items.Count(i => i.HasAnswer) * 10 >= items.Count * 8, $"{items.Count(i => i.HasAnswer)} / {items.Count}");
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task No_tip_or_warning_keeps_its_emoji(string courseId)
    {
        var repository = new ContentLessonRepository(Store);
        foreach (var lesson in await repository.GetAllAsync(courseId))
        {
            var doc = (await repository.GetDocumentAsync(courseId, lesson.Slug))!;
            var html = doc.Sections.SelectMany(s => s.Blocks).Select(b => b switch
            {
                HtmlBlock h => h.Html,
                CalloutBlock c => c.Html,
                _ => ""
            });
            Assert.All(html, h => Assert.False(h.Contains("💡") || h.Contains("⚠") || h.Contains("<blockquote"), lesson.Slug));
        }
    }

    [Fact]
    public void Lesson_pictures_prefer_the_hand_picked_one_and_skip_vague_words()
    {
        var apple = new VocabularyWord("apple", "manzana", "Food", Domain.Enums.CefrLevel.A1, image: "1f34e", exactPicture: true);
        var right = new VocabularyWord("right", "derecha", "Directions", Domain.Enums.CefrLevel.A1, image: "27a1", exactPicture: true);
        var cafe = new VocabularyWord("café", "café", "Food", Domain.Enums.CefrLevel.A1, image: "2615", exactPicture: true);
        var pictures = new LessonPictures(new Dictionary<string, string> { ["black"] = "26ab" }, [apple, right], [cafe]);

        Assert.Equal(new LessonPicture("1f34e", apple), pictures.Find(new LessonPhrase("**the** apple", "la manzana")));
        Assert.Equal(new LessonPicture("26ab"), pictures.Find(new LessonPhrase("black", "negro")));
        Assert.Equal(new LessonPicture("2615"), pictures.Find(new LessonPhrase("coffee", "café")));
        Assert.Equal(new LessonPicture("1f34e"), pictures.Find(new LessonPhrase("a green apple", "una manzana verde")));
        Assert.Null(pictures.Find(new LessonPhrase("right now", "ahora mismo")));
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_vocabulary_row_has_a_picture_that_exists(string courseId)
    {
        var vocabulary = new ContentVocabularyRepository(Store);
        var others = new List<VocabularyWord>();
        foreach (var other in (await Store.GetCourseIdsAsync()).Where(id => id != courseId))
            others.AddRange(await vocabulary.GetAllAsync(other));
        var pictures = new LessonPictures(await new ContentLessonPictureRepository(Store).GetAllAsync(courseId),
            await vocabulary.GetAllAsync(courseId), others);

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, "src", "Libreglot.Shared"))) root = root.Parent!;
        var folder = Path.Combine(root.FullName, "src", "Libreglot.Shared", "wwwroot", "img", "words");

        var repository = new ContentLessonRepository(Store);
        foreach (var lesson in await repository.GetAllAsync(courseId))
        {
            var doc = (await repository.GetDocumentAsync(courseId, lesson.Slug))!;
            foreach (var phrase in doc.Sections.Where(s => s.Kind == LessonSectionKind.Vocabulary).SelectMany(s => s.Phrases))
            {
                var picture = pictures.Find(phrase);
                Assert.True(picture is not null, $"{lesson.Slug}: {phrase.Term}");
                Assert.True(File.Exists(Path.Combine(folder, picture.Image + ".svg")), $"{lesson.Slug}: {phrase.Term} → {picture.Image}");
            }
            foreach (var phrase in doc.Sections.Where(s => s.Kind == LessonSectionKind.Phrases).SelectMany(s => s.Phrases))
                if (pictures.Find(phrase) is { } picture)
                    Assert.True(File.Exists(Path.Combine(folder, picture.Image + ".svg")), $"{lesson.Slug}: {phrase.Term} → {picture.Image}");
        }
    }

    [Theory]
    [MemberData(nameof(CourseIds))]
    public async Task Every_lesson_has_something_to_practice(string courseId)
    {
        var repository = new ContentLessonRepository(Store);
        foreach (var lesson in await repository.GetAllAsync(courseId))
        {
            var doc = (await repository.GetDocumentAsync(courseId, lesson.Slug))!;
            Assert.True(doc.Practice is not null && doc.Sections.Any(LessonPracticeService.CanPractice), lesson.Slug);
        }
    }
}
