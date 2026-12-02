using Libreglot.Application.Abstractions;
using Libreglot.Application.Songs;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Tests.Songs;

public class SongTests
{
    private const string Lrc = """
        [ar:The Band]
        [00:12.50] When the night is cold,
        [00:16.00]
        [00:18.20][01:05.00] I don't know why
        [00:21.75] we sing
        """;

    [Fact]
    public void Lrc_lines_are_sorted_and_breaks_end_the_previous_line()
    {
        var lines = LrcParser.Parse(Lrc);

        Assert.Equal(["When the night is cold,", "I don't know why", "we sing", "I don't know why"], lines.Select(l => l.Text));
        Assert.Equal(12.5, lines[0].Start);
        Assert.Equal(16.0, lines[0].End);
        Assert.Equal(21.75, lines[1].End);
        Assert.Null(lines[^1].End);
        Assert.Equal([0, 1, 2, 3], lines.Select(l => l.Index));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=QDYfEBY9NM4&t=10", SongLinkKind.YouTube, "QDYfEBY9NM4")]
    [InlineData("https://youtu.be/QDYfEBY9NM4?si=abc", SongLinkKind.YouTube, "QDYfEBY9NM4")]
    [InlineData("https://m.youtube.com/shorts/QDYfEBY9NM4", SongLinkKind.YouTube, "QDYfEBY9NM4")]
    [InlineData("https://open.spotify.com/intl-es/track/7iN1s7xHE4ifF5povM6A48?si=x", SongLinkKind.Spotify, "7iN1s7xHE4ifF5povM6A48")]
    [InlineData("  let it be beatles ", SongLinkKind.Search, "let it be beatles")]
    public void Links_are_recognized(string input, SongLinkKind kind, string value)
    {
        Assert.Equal(new SongLink(kind, value), SongLinks.Parse(input));
    }

    [Fact]
    public void Video_titles_are_cleaned_for_the_search()
    {
        Assert.Equal("The Beatles Let It Be", SongLinks.CleanTitle("The Beatles - Let It Be (Remastered 2009) [Official Video]"));
        Assert.Equal("Queen Bohemian Rhapsody", SongLinks.CleanTitle("Queen – Bohemian Rhapsody | Official Video HD"));
    }

    [Fact]
    public void Tokens_keep_punctuation_for_display_but_not_in_the_answer()
    {
        var tokens = SongExercises.Tokenize("Hey, don’t stop!");
        Assert.Equal(["Hey,", "don’t", "stop!"], tokens.Select(t => t.Text));
        Assert.Equal(["Hey", "don't", "stop"], tokens.Select(t => t.Word));
    }

    [Fact]
    public void Choose_word_hides_one_long_word_and_offers_four_options()
    {
        var song = LrcParser.Parse(Lrc);
        var exercise = SongExercises.Create(song[0], song, SongMode.ChooseWord, 0, new InOrder());

        var gap = Assert.Single(exercise.Gaps);
        Assert.True(gap.Word.Length >= 3);
        Assert.Equal(4, exercise.Options.Count);
        Assert.Contains(gap.Word, exercise.Options);
        Assert.Equal(exercise.Options.Count, exercise.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Gaps_grow_with_the_difficulty()
    {
        var line = LrcParser.Parse("[00:01.00] one two three four five six seven eight nine ten")[0];
        int Gaps(int difficulty) => SongExercises.Create(line, [line], SongMode.FillGaps, difficulty, new InOrder()).Gaps.Count();

        Assert.Equal(2, Gaps(0));
        Assert.Equal(4, Gaps(1));
        Assert.Equal(6, Gaps(2));
    }

    [Fact]
    public void Write_line_asks_for_every_word()
    {
        var song = LrcParser.Parse(Lrc);
        var exercise = SongExercises.Create(song[1], song, SongMode.WriteLine, 0, new InOrder());
        Assert.Equal(SongExerciseKind.WriteLine, exercise.Kind);
        Assert.All(exercise.Tokens, t => Assert.True(t.IsGap));
    }

    [Theory]
    [InlineData(0, SongExerciseKind.ChooseWord)]
    [InlineData(99, SongExerciseKind.WriteLine)]
    [InlineData(70, SongExerciseKind.FillGaps)]
    public void Varied_mode_picks_by_chance(int roll, SongExerciseKind expected)
    {
        var song = LrcParser.Parse(Lrc);
        var exercise = SongExercises.Create(song[0], song, SongMode.Varied, 0, new Fixed(roll));
        Assert.Equal(expected, exercise.Kind);
    }

    [Fact]
    public void The_last_pass_never_asks_to_choose()
    {
        var song = LrcParser.Parse(Lrc);
        var exercise = SongExercises.Create(song[0], song, SongMode.Varied, 2, new Fixed(0));
        Assert.NotEqual(SongExerciseKind.ChooseWord, exercise.Kind);
    }

    [Fact]
    public void Answers_ignore_case_accents_and_punctuation()
    {
        var gap = new LyricToken("Corazón,", "Corazón", true);
        Assert.True(SongExercises.IsRight(gap, " corazon! "));
        Assert.False(SongExercises.IsRight(gap, "razón"));
    }

    [Fact]
    public void Finishing_the_song_counts_a_pass_and_starts_over()
    {
        var song = new Song("en-es", "QDYfEBY9NM4", "Song", "Band", Lrc, 4, 200, DateTime.UtcNow);
        song.Advance(2, DateTime.UtcNow);
        Assert.Equal(0.5, song.Completion);

        song.Advance(4, DateTime.UtcNow);
        Assert.Equal(1, song.TimesCompleted);
        Assert.Equal(0, song.LinesDone);

        song.SetOffset(99);
        Assert.Equal(Song.MaxOffsetSeconds, song.OffsetSeconds);
    }

    private sealed class InOrder : IRandomizer
    {
        public int Next(int maxExclusive) => 0;
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }

    private sealed class Fixed(int roll) : IRandomizer
    {
        public int Next(int maxExclusive) => Math.Min(roll, maxExclusive - 1);
        public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> source) => source.ToList();
    }
}
