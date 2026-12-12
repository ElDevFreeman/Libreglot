using Libreglot.Application.Abstractions;
using Libreglot.Application.Accounts;
using Libreglot.Application.Sync;
using Libreglot.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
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
    public void The_captions_tell_how_far_the_video_is_from_the_lyrics()
    {
        var lines = LrcParser.Parse("""
            [00:05.00] Look at the stars
            [00:11.00] look how they shine for you
            [00:17.00] and everything you do
            [00:21.00] yeah they were all yellow
            [00:40.00] look at the stars
            """);
        // Auto-generated captions of a video with a 28.5 s longer intro, with a mistake and a repeated chorus.
        var captions = new List<CaptionWord>();
        void Say(double at, string text) => captions.AddRange(text.Split(' ').Select((w, i) => new CaptionWord(at + i * 0.3, w)));
        Say(33.5, "look at the");
        Say(39.5, "stars look how they Shine for");
        Say(45.5, "everything you");
        Say(49.6, "yeah they were all yellow");
        Say(68.5, "look at the stars");

        var offset = SongSync.Offset(lines, captions);
        Assert.NotNull(offset);
        Assert.InRange(offset.Value, 28.4, 28.9);
        Assert.Null(SongSync.Offset(lines, []));
    }

    [Fact]
    public async Task Adding_a_song_lines_it_up_with_the_video_captions()
    {
        var lookup = new FakeLookup
        {
            Captions = [new(40, "when"), new(40.3, "the"), new(40.6, "night"), new(42, "I"), new(42.3, "don't"), new(42.6, "know"),
                new(44, "we"), new(44.3, "sing")]
        };
        var lrc = """
            [00:12.50] When the night is cold
            [00:14.50] I don't know why
            [00:16.50] we sing
            """;

        var song = await Songs(lookup).AddAsync(new LyricsMatch(1, "Song", "Band", "", 200, lrc), "v1111111111");

        Assert.Equal(27.5, song!.OffsetSeconds, 1);
    }

    [Fact]
    public async Task A_lyrics_search_that_cant_get_an_answer_is_not_the_same_as_no_lyrics()
    {
        var down = new MusicLookup(new HttpClient(new Answer(_ => throw new HttpRequestException("no network"))));
        Assert.True((await Assert.ThrowsAsync<MusicUnavailableException>(() => down.SearchLyricsAsync("yellow"))).Offline);

        var tries = 0;
        var busy = new MusicLookup(new HttpClient(new Answer(_ => { tries++; return new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable); })));
        Assert.False((await Assert.ThrowsAsync<MusicUnavailableException>(() => busy.SearchLyricsAsync("yellow"))).Offline);
        Assert.Equal(2, tries);

        var none = new MusicLookup(new HttpClient(new Answer(_ => new HttpResponseMessage { Content = new StringContent("[]") })));
        Assert.Empty(await none.SearchLyricsAsync("yellow"));

        var api = new ApiMusicLookup(new HttpClient(new Answer(_ => new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable)))
            { BaseAddress = new Uri("https://api.test/") });
        Assert.False((await Assert.ThrowsAsync<MusicUnavailableException>(() => api.SearchLyricsAsync("yellow"))).Offline);
    }

    private sealed class Answer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }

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

        song.SetOffset(999);
        Assert.Equal(Song.MaxOffsetSeconds, song.OffsetSeconds);
    }

    [Fact]
    public void A_pass_is_scored_over_every_line_and_keeps_the_best()
    {
        var song = new Song("en-es", "QDYfEBY9NM4", "Song", "Band", Lrc, 4, 200, DateTime.UtcNow);
        song.ScoreLine(0, 100);
        song.ScoreLine(1, 50);
        song.ScoreLine(1, 80); // Redoing a line replaces its score.
        Assert.Equal(90, song.PassScore);

        // Line 3 was skipped: it counts as 0.
        song.ScoreLine(3, 100);
        Assert.Equal(70, song.Advance(4, DateTime.UtcNow));
        Assert.Equal(70, song.BestScore);
        Assert.Null(song.PassScore);

        for (var i = 0; i < 4; i++) song.ScoreLine(i, 60);
        Assert.Equal(60, song.Advance(4, DateTime.UtcNow));
        Assert.Equal(70, song.BestScore);
    }

    [Fact]
    public void Scores_survive_the_local_storage()
    {
        var song = new Song("en-es", "QDYfEBY9NM4", "Song", "Band", Lrc, 4, 200, DateTime.UtcNow);
        song.ScoreLine(2, 75);
        var copy = Song.Restore(song.Id, song.CourseId, song.VideoId, song.Title, song.Artist, song.Lyrics, song.LineCount,
            song.DurationSeconds, song.OffsetSeconds, song.LinesDone, song.TimesCompleted, song.AddedAtUtc, null, song.LineScores, 95);
        Assert.Equal(75, copy.PassScore);
        Assert.Equal(95, copy.BestScore);
    }

    [Theory]
    [InlineData(null, SongTrophy.None)]
    [InlineData(59, SongTrophy.None)]
    [InlineData(60, SongTrophy.Bronze)]
    [InlineData(85, SongTrophy.Silver)]
    [InlineData(99, SongTrophy.Gold)]
    [InlineData(100, SongTrophy.Platinum)]
    public void Trophies_go_by_the_score(int? score, SongTrophy expected)
    {
        Assert.Equal(expected, SongTrophies.For(score));
    }

    [Fact]
    public void Order_words_shuffles_the_line_and_checks_the_order()
    {
        var song = LrcParser.Parse(Lrc);
        var exercise = SongExercises.Create(song[1], song, SongMode.OrderWords, 0, new InOrder());

        Assert.Equal(SongExerciseKind.OrderWords, exercise.Kind);
        Assert.Equal(["I", "don't", "know", "why"], exercise.Tokens.Select(t => t.Text));
        Assert.NotEqual(exercise.Tokens.Select(t => t.Text), exercise.Options);
        Assert.Equal(exercise.Tokens.Select(t => t.Text).Order(), exercise.Options.Order());
        Assert.True(SongExercises.IsInOrder(exercise, ["i", "DON'T", "know", "why"]));
        Assert.False(SongExercises.IsInOrder(exercise, exercise.Options));
    }

    [Fact]
    public void A_line_with_nothing_to_order_asks_to_choose()
    {
        var line = LrcParser.Parse("[00:01.00] na na na")[0];
        Assert.Equal(SongExerciseKind.ChooseWord, SongExercises.Create(line, [line], SongMode.OrderWords, 0, new InOrder()).Kind);
    }

    [Fact]
    public void The_translation_skips_memories_that_repeat_the_original()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""
            {"responseData":{"translatedText":"I don't know why","match":1},"quotaFinished":false,"responseStatus":200,
             "matches":[{"translation":"I don't know why","match":1},{"translation":"<x id=\"1\"/>Yo no","match":0.99},
                        {"translation":"Yo no sé por qué","match":0.98},{"translation":"No se por que","match":0.9}]}
            """);
        Assert.Equal("Yo no sé por qué", MyMemoryTranslator.Best(doc.RootElement, "I don't know why"));

        using var quota = System.Text.Json.JsonDocument.Parse("""{"responseData":{"translatedText":"MYMEMORY WARNING"},"quotaFinished":true}""");
        Assert.Null(MyMemoryTranslator.Best(quota.RootElement, "hello"));
    }

    [Fact]
    public void Lyric_and_topic_videos_count_as_fewer_ads_and_come_first()
    {
        var official = new VideoResult("a0000000000", "Coldplay - Yellow (Official Video)", "Coldplay", 273);
        var vevo = new VideoResult("b0000000000", "Yellow (Lyrics)", "ColdplayVEVO", 270);
        var topic = new VideoResult("c0000000000", "Yellow", "Coldplay - Topic", 269);
        var lyrics = new VideoResult("d0000000000", "Coldplay - Yellow (Letra en español)", "Dan Music", 268);

        Assert.False(VideoAds.FewerAds(official));
        Assert.False(VideoAds.FewerAds(vevo));
        Assert.True(VideoAds.FewerAds(topic));
        Assert.True(VideoAds.FewerAds(lyrics));
        Assert.Equal([topic, lyrics, official, vevo], VideoAds.FewerAdsFirst([official, topic, vevo, lyrics]));
    }

    [Fact]
    public void YouTube_results_are_read_from_the_search_page()
    {
        const string html = """
            <script>var ytInitialData = {"contents":{"sectionListRenderer":{"contents":[{"itemSectionRenderer":{"contents":[
              {"videoRenderer":{"videoId":"yKNxeF4KMsY","title":{"runs":[{"text":"Coldplay - Yellow "},{"text":"(Official Video)"}]},
                "ownerText":{"runs":[{"text":"Coldplay"}]},"lengthText":{"simpleText":"4:33"}}},
              {"adSlotRenderer":{}},
              {"videoRenderer":{"videoId":"q7mlB-adMBc","title":{"simpleText":"Yellow (Lyrics)"},"ownerText":{"runs":[{"text":"Dan"}]}}},
              {"videoRenderer":{"videoId":"yKNxeF4KMsY","title":{"runs":[{"text":"duplicate"}]}}}
            ]}}]}}};</script>
            """;
        var results = MusicLookup.ParseYouTubeResults(html);

        Assert.Equal(2, results.Count);
        Assert.Equal(new VideoResult("yKNxeF4KMsY", "Coldplay - Yellow (Official Video)", "Coldplay", 273), results[0]);
        Assert.Equal(0, results[1].DurationSeconds);
        Assert.Empty(MusicLookup.ParseYouTubeResults("<html>no data</html>"));
    }

    [Fact]
    public async Task YouTube_requests_say_no_to_the_cookie_consent_page_and_lrclib_ones_send_no_cookie()
    {
        var cookies = new Dictionary<string, string?>();
        var lookup = new MusicLookup(new HttpClient(new Answer(r =>
        {
            cookies[r.RequestUri!.Host + r.RequestUri.AbsolutePath] = r.Headers.TryGetValues("Cookie", out var v) ? string.Join("; ", v) : null;
            return new HttpResponseMessage { Content = new StringContent("[]") };
        })));

        await lookup.SearchYouTubeAsync("coldplay yellow");
        await lookup.SearchLyricsAsync("coldplay yellow");
        Assert.Equal("SOCS=CAI; CONSENT=PENDING+987", cookies["www.youtube.com/results"]);
        Assert.Null(cookies["lrclib.net/api/search"]);

        cookies.Clear();
        await lookup.FindYouTubeVideosAsync("coldplay yellow");
        Assert.Equal("SOCS=CAI; CONSENT=PENDING+987", cookies["www.youtube.com/results"]);
    }

    [Fact]
    public async Task OEmbed_tells_whether_a_video_can_be_embedded_and_unknown_when_it_cant_be_reached()
    {
        static MusicLookup Answering(Func<HttpResponseMessage> answer) => new(new HttpClient(new Answer(r =>
        {
            Assert.StartsWith("https://www.youtube.com/oembed?format=json&url=", r.RequestUri!.AbsoluteUri);
            return answer();
        })));

        Assert.True(await Answering(() => new HttpResponseMessage { Content = new StringContent("""{"title":"Yellow","author_name":"Dan"}""") })
            .IsEmbeddableAsync("v2222222222"));
        // Embedding disabled; 404: gone or private, can't be played either.
        Assert.False(await Answering(() => new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized)).IsEmbeddableAsync("v1111111111"));
        Assert.False(await Answering(() => new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden)).IsEmbeddableAsync("v1111111111"));
        Assert.False(await Answering(() => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)).IsEmbeddableAsync("v1111111111"));
        Assert.Null(await Answering(() => new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable)).IsEmbeddableAsync("v1111111111"));
        Assert.Null(await Answering(() => new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests)).IsEmbeddableAsync("v1111111111"));
        Assert.Null(await Answering(() => throw new HttpRequestException("no network")).IsEmbeddableAsync("v1111111111"));
    }

    [Fact]
    public async Task A_video_found_by_name_that_cant_be_embedded_is_not_chosen()
    {
        var lookup = new FakeLookup();
        lookup.Embeddable["v2222222222"] = false;
        var service = Songs(lookup);

        // The lyric video would be chosen first, but its owner blocks it outside YouTube.
        var search = await service.SearchAsync("coldplay yellow");
        Assert.Equal("v1111111111", search.VideoId);
        Assert.Equal(2, search.Videos.Count);

        lookup.Embeddable["v1111111111"] = true;
        var song = await service.AddAsync(new LyricsMatch(2, "Yellow", "Coldplay", "Live", 267, Lrc), null);
        Assert.Equal("v1111111111", song!.VideoId);
    }

    [Fact]
    public async Task When_oembed_cant_be_reached_the_videos_are_not_filtered()
    {
        var lookup = new FakeLookup { EveryOtherEmbeddable = null };
        var service = Songs(lookup);

        Assert.Equal("v2222222222", (await service.SearchAsync("coldplay yellow")).VideoId);
        Assert.Equal("v2222222222", (await service.AddAsync(new LyricsMatch(2, "Yellow", "Coldplay", "Live", 267, Lrc), null))!.VideoId);
    }

    [Fact]
    public async Task Without_a_video_that_can_be_embedded_the_best_one_is_still_used()
    {
        var lookup = new FakeLookup { EveryOtherEmbeddable = false };
        var service = Songs(lookup);

        // Better than no song: the page then tries other uploads and offers to watch it on YouTube.
        Assert.Equal("v2222222222", (await service.SearchAsync("coldplay yellow")).VideoId);
        Assert.Equal("v2222222222", (await service.AddAsync(new LyricsMatch(2, "Yellow", "Coldplay", "Live", 267, Lrc), null))!.VideoId);
    }

    [Fact]
    public async Task Other_videos_skip_those_that_cant_be_embedded_checking_at_most_five()
    {
        var lookup = new FakeLookup
        {
            EveryOtherEmbeddable = false,
            Videos = Enumerable.Range(0, 8).Select(i => new VideoResult($"v{i}000000000", $"Yellow {i}", "Fan", 273)).ToList()
        };
        var service = Songs(lookup);
        var song = await service.AddAsync(new LyricsMatch(1, "Yellow", "Coldplay", "Parachutes", 273, Lrc), "vXXXXXXXXXX");
        lookup.EmbedChecks.Clear();

        var others = await service.FindOtherVideosAsync(song!);

        Assert.Equal(5, lookup.EmbedChecks.Count);
        Assert.Equal(["v5000000000", "v6000000000", "v7000000000"], others);

        // The first one that can be embedded stops the checks.
        lookup.Embeddable["v1000000000"] = true;
        lookup.EmbedChecks.Clear();
        Assert.Equal(["v1000000000", "v2000000000", "v3000000000", "v4000000000", "v5000000000", "v6000000000", "v7000000000"],
            await service.FindOtherVideosAsync(song!));
        Assert.Equal(["v0000000000", "v1000000000"], lookup.EmbedChecks);
    }

    [Fact]
    public async Task Searching_by_name_finds_videos_and_the_chosen_one_ranks_the_lyrics()
    {
        var lookup = new FakeLookup();
        var service = Songs(lookup);

        var search = await service.SearchAsync("coldplay yellow");
        Assert.Equal(2, search.Videos.Count);
        // Both last as long as some lyrics; the lyric video (fewer ads) is chosen already.
        Assert.Equal("v2222222222", search.VideoId);

        search = await service.ChooseVideoAsync(search, search.Videos.Single(v => v.Id == "v2222222222"));
        Assert.Equal("v2222222222", search.VideoId);
        // The 4:27 lyrics match the chosen 4:28 video better than the 4:33 album one.
        Assert.Equal(2, SongService.Ranked(search)[0].Id);

        var song = await service.AddAsync(SongService.Ranked(search)[0], search.VideoId);
        Assert.Equal("v2222222222", song!.VideoId);
        Assert.Equal(0, lookup.VideoLookups);
    }

    [Fact]
    public void Lyrics_of_another_song_by_the_artist_do_not_fit_the_video()
    {
        var video = new VideoResult("uXeZNXdu-gs", "Naughty Boy, Mike Posner - Live Before I Die", "Mike Posner", 243);
        LyricsMatch same = new(1, "Live Before I Die - Naughty Boy x Mike Posner", "Naughty Boy; Mike Posner", "", 243, Lrc),
            other = new(2, "I Went Back To Ibiza", "Mike Posner", "", 241, Lrc);

        Assert.True(SongMatch.Fits(video, same));
        Assert.False(SongMatch.Fits(video, other));
        Assert.Equal([1L, 2L], SongService.Ranked(new SongSearch("mike posner", video.Id, [other, same], Videos: [video])).Select(m => m.Id));
    }

    [Fact]
    public void Videos_as_long_as_the_lyrics_come_first()
    {
        VideoResult official = new("a", "Yellow (Official Video)", "ColdplayVEVO", 300), // 27 s of intro
            lyric = new("b", "Yellow (Lyrics)", "Dan", 400),
            topic = new("c", "Yellow", "Coldplay - Topic", 274),
            live = new("d", "Yellow live", "Fan", 0);

        var ordered = SongService.TimedFirst([official, lyric, topic, live], [273]);

        Assert.Equal(["c", "b", "a", "d"], ordered.Select(v => v.Id));
    }

    [Fact]
    public async Task Without_a_chosen_video_the_one_as_long_as_the_lyrics_is_used()
    {
        var service = Songs(new FakeLookup());
        var live = new LyricsMatch(2, "Yellow", "Coldplay", "Live", 267, Lrc);

        var song = await service.AddAsync(live, null);

        // 4:28 is within 5 s of the 4:27 lyrics; the 4:33 official video isn't.
        Assert.Equal("v2222222222", song!.VideoId);
    }

    [Fact]
    public async Task Choosing_a_video_looks_the_lyrics_up_by_its_title_when_the_name_found_none()
    {
        var lookup = new FakeLookup();
        var service = Songs(lookup);
        var search = await service.SearchAsync("that yellow song");
        Assert.Empty(search.Matches);

        search = await service.ChooseVideoAsync(search, search.Videos.Single(v => v.Id == "v1111111111"));
        Assert.Equal("Coldplay Yellow", search.Query);
        Assert.NotEmpty(search.Matches);
    }

    [Fact]
    public async Task A_song_from_another_device_downloads_its_lyrics_by_id()
    {
        var lookup = new FakeLookup();
        var service = Songs(lookup);
        var added = await service.AddAsync(new LyricsMatch(2, "Yellow", "Coldplay", "Live", 267, Lrc), "v2222222222");
        Assert.Equal(2, added!.LyricsId);

        var lines = LrcParser.Parse(Lrc).Count;
        var synced = Without(added, lyricsId: 2, lines);
        synced.Advance(2, DateTime.UtcNow);
        await service.SaveAsync(synced);

        Assert.True(await service.EnsureLyricsAsync(synced));
        Assert.Equal([2L], lookup.LyricsLookups);
        Assert.Equal(lines, SongService.Lines((await service.GetAsync(synced.Id))!).Count);
        // Same lines: the progress stays.
        Assert.Equal(2, synced.LinesDone);
    }

    [Fact]
    public async Task Lyrics_gone_from_lrclib_are_found_again_by_name()
    {
        var lookup = new FakeLookup();
        lookup.Known.Clear();
        var service = Songs(lookup);
        var added = await service.AddAsync(new LyricsMatch(2, "Yellow", "Coldplay", "Live", 267, Lrc), "v2222222222");
        // An older song without the id, and with another number of lines than the ones found.
        var synced = Without(added!, lyricsId: 0, lines: 9);
        synced.Advance(3, DateTime.UtcNow);
        await service.SaveAsync(synced);

        Assert.True(await service.EnsureLyricsAsync(synced));
        // The 4:27 lyrics are as long as the song.
        Assert.Equal(2, synced.LyricsId);
        Assert.Equal(LrcParser.Parse(Lrc).Count, synced.LineCount);
        Assert.Equal(0, synced.LinesDone);
    }

    private static Song Without(Song song, long lyricsId, int lines) =>
        Song.Restore(song.Id, song.CourseId, song.VideoId, song.Title, song.Artist, "", lines, song.DurationSeconds,
            song.OffsetSeconds, 0, 0, song.AddedAtUtc, null, lyricsId: lyricsId);

    private static SongService Songs(IMusicLookup lookup)
    {
        var store = new LocalStore(new NoStorage(), new LocalChanges(), TimeProvider.System);
        var services = new ServiceCollection()
            .AddSingleton<ICourseCatalog>(new FakeCourseCatalog(TestCourses.EnglishForSpanish))
            .AddSingleton<IPreferenceStore>(new FakePreferences())
            .AddSingleton(lookup)
            .AddSingleton<ISongRepository>(store)
            .AddSingleton<IReviewRepository>(store);
        // Not reached by these tests.
        foreach (var type in new[] { typeof(IVocabularyRepository), typeof(IDictationRepository), typeof(ISentenceRepository), typeof(IIrregularVerbRepository) })
            services.AddSingleton(type, _ => null!);
        return services.AddApplication().BuildServiceProvider().GetRequiredService<SongService>();
    }

    private sealed class NoStorage : ILocalStorage
    {
        public Task<IReadOnlyDictionary<string, string>> LoadAsync() => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
        public Task SaveAsync(IReadOnlyDictionary<string, string?> changes) => Task.CompletedTask;
    }

    private sealed class FakeLookup : IMusicLookup
    {
        public int VideoLookups { get; private set; }

        public Task<IReadOnlyList<LyricsMatch>> SearchLyricsAsync(string query, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LyricsMatch>>(query.Contains("Coldplay", StringComparison.OrdinalIgnoreCase)
                ? [new(1, "Yellow", "Coldplay", "Parachutes", 273, Lrc), new(2, "Yellow", "Coldplay", "Live", 267, Lrc)]
                : []);

        public List<long> LyricsLookups { get; } = [];

        /// <summary>What LRCLIB still has by id.</summary>
        public HashSet<long> Known { get; } = [1, 2];

        public Task<LyricsMatch?> GetLyricsAsync(long id, CancellationToken ct = default)
        {
            LyricsLookups.Add(id);
            return Task.FromResult<LyricsMatch?>(Known.Contains(id) ? new(id, "Yellow", "Coldplay", "Parachutes", 273, Lrc) : null);
        }

        public Task<VideoInfo?> GetYouTubeVideoAsync(string videoId, CancellationToken ct = default) => Task.FromResult<VideoInfo?>(null);
        public Task<string?> GetSpotifyTrackAsync(string trackId, CancellationToken ct = default) => Task.FromResult<string?>(null);

        public Task<IReadOnlyList<string>> FindYouTubeVideosAsync(string query, CancellationToken ct = default)
        {
            VideoLookups++;
            return Task.FromResult<IReadOnlyList<string>>(["v1111111111"]);
        }

        public IReadOnlyList<VideoResult> Videos { get; set; } =
            [new("v1111111111", "Coldplay - Yellow (Official Video)", "Coldplay", 273), new("v2222222222", "Yellow (Lyrics)", "Dan", 268)];

        public Task<IReadOnlyList<VideoResult>> SearchYouTubeAsync(string query, CancellationToken ct = default) => Task.FromResult(Videos);

        /// <summary>What oEmbed says of each video; the rest answer <see cref="EveryOtherEmbeddable"/> (null: oEmbed can't be reached).</summary>
        public Dictionary<string, bool?> Embeddable { get; } = [];

        public bool? EveryOtherEmbeddable { get; set; } = true;

        public List<string> EmbedChecks { get; } = [];

        public Task<bool?> IsEmbeddableAsync(string videoId, CancellationToken ct = default)
        {
            EmbedChecks.Add(videoId);
            return Task.FromResult(Embeddable.TryGetValue(videoId, out var known) ? known : EveryOtherEmbeddable);
        }

        public IReadOnlyList<CaptionWord> Captions { get; set; } = [];

        public Task<IReadOnlyList<CaptionWord>> GetCaptionsAsync(string videoId, string language, CancellationToken ct = default) =>
            Task.FromResult(Captions);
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
