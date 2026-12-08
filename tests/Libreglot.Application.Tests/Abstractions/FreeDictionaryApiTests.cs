using System.Net;
using System.Text.Json;
using Libreglot.Application.Abstractions;

// Not "Tests.Abstractions": that namespace would shadow "Abstractions.X" references in sibling test namespaces.
namespace Libreglot.Application.Tests.OnlineDictionaries;

public class FreeDictionaryApiTests
{
    private const string Sample = """
        [{
          "word": "hello",
          "phonetic": "/həˈləʊ/",
          "phonetics": [
            { "text": "/həˈləʊ/", "audio": "" },
            { "text": "/həˈloʊ/", "audio": "https://api.dictionaryapi.dev/media/pronunciations/en/hello-us.mp3" }
          ],
          "meanings": [
            {
              "partOfSpeech": "noun",
              "definitions": [
                { "definition": "\"Hello!\" or an equivalent greeting.", "synonyms": [], "antonyms": [] }
              ],
              "synonyms": ["greeting"],
              "antonyms": []
            },
            {
              "partOfSpeech": "interjection",
              "definitions": [
                { "definition": "A greeting (salutation) said when meeting someone.", "example": "Hello, everyone.", "synonyms": [], "antonyms": [] },
                { "definition": "A greeting used when answering the telephone.", "example": "Hello? How may I help you?" },
                { "definition": "A call for response if it is not clear if anyone is present.", "example": "Hello! Is anyone there?" },
                { "definition": "Used sarcastically to imply that the person addressed has done something stupid." }
              ],
              "synonyms": [],
              "antonyms": ["bye", "goodbye"]
            }
          ],
          "license": { "name": "CC BY-SA 3.0", "url": "https://creativecommons.org/licenses/by-sa/3.0" },
          "sourceUrls": ["https://en.wiktionary.org/wiki/hello"]
        }]
        """;

    private const string NotFoundBody = """
        {"title":"No Definitions Found","message":"Sorry pal, we couldn't find definitions for the word you were looking for.","resolution":"You can try the search again at later time or head to the web instead."}
        """;

    [Fact]
    public void Parse_reads_a_real_api_answer()
    {
        using var doc = JsonDocument.Parse(Sample);
        var entries = FreeDictionaryApi.Parse(doc.RootElement);

        var entry = Assert.Single(entries);
        Assert.Equal("hello", entry.Word);
        Assert.Equal("/həˈləʊ/", entry.Phonetic);
        Assert.Equal("https://api.dictionaryapi.dev/media/pronunciations/en/hello-us.mp3", entry.AudioUrl);
        Assert.Equal(["noun", "interjection"], entry.Meanings.Select(m => m.PartOfSpeech));
        Assert.Equal(["greeting"], entry.Meanings[0].Synonyms);
        Assert.Null(entry.Meanings[0].Definitions[0].Example);
        Assert.Equal("A greeting (salutation) said when meeting someone.", entry.Meanings[1].Definitions[0].Definition);
        Assert.Equal("Hello, everyone.", entry.Meanings[1].Definitions[0].Example);
    }

    [Fact]
    public void Parse_keeps_at_most_three_definitions_per_meaning()
    {
        using var doc = JsonDocument.Parse(Sample);
        var interjection = FreeDictionaryApi.Parse(doc.RootElement)[0].Meanings[1];

        Assert.Equal(3, interjection.Definitions.Count);
        Assert.Equal("Hello! Is anyone there?", interjection.Definitions[2].Example);
    }

    [Fact]
    public void Parse_tolerates_missing_fields()
    {
        using var doc = JsonDocument.Parse("""
            [
              { "word": "bare" },
              { "word": "odd", "phonetics": [{ "text": "/ɒd/" }], "meanings": [{ "definitions": [{ "example": "no definition" }, { "definition": "Strange." }] }] },
              { "meanings": "not an array" },
              42
            ]
            """);
        var entries = FreeDictionaryApi.Parse(doc.RootElement);

        Assert.Equal(["bare", "odd"], entries.Select(e => e.Word));
        Assert.Null(entries[0].Phonetic);
        Assert.Null(entries[0].AudioUrl);
        Assert.Empty(entries[0].Meanings);
        Assert.Equal("/ɒd/", entries[1].Phonetic);
        var meaning = Assert.Single(entries[1].Meanings);
        Assert.Equal("", meaning.PartOfSpeech);
        Assert.Empty(meaning.Synonyms);
        Assert.Equal(["Strange."], meaning.Definitions.Select(d => d.Definition));
    }

    [Fact]
    public void Parse_of_something_that_is_not_an_array_is_empty()
    {
        using var doc = JsonDocument.Parse(NotFoundBody);
        Assert.Empty(FreeDictionaryApi.Parse(doc.RootElement));
    }

    [Fact]
    public async Task A_known_word_is_found()
    {
        var urls = new List<string>();
        var api = new FreeDictionaryApi(new HttpClient(new Answer(r =>
        {
            urls.Add(r.RequestUri!.AbsoluteUri);
            return new HttpResponseMessage { Content = new StringContent(Sample) };
        })));

        var lookup = await api.LookupAsync("  hello ", "en");

        Assert.Equal(OnlineLookupStatus.Found, lookup.Status);
        Assert.Equal("hello", Assert.Single(lookup.Entries).Word);
        Assert.Equal(["https://api.dictionaryapi.dev/api/v2/entries/en/hello"], urls);
    }

    [Fact]
    public async Task The_word_is_escaped_in_the_url()
    {
        var urls = new List<string>();
        var api = new FreeDictionaryApi(new HttpClient(new Answer(r =>
        {
            urls.Add(r.RequestUri!.AbsoluteUri);
            return new HttpResponseMessage { Content = new StringContent(Sample) };
        })));

        await api.LookupAsync("ice cream", "en");

        Assert.Equal(["https://api.dictionaryapi.dev/api/v2/entries/en/ice%20cream"], urls);
    }

    [Fact]
    public async Task An_unknown_word_is_not_found_and_remembered()
    {
        var calls = 0;
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(NotFoundBody) };
        })));

        var first = await api.LookupAsync("qwertyuiop", "en");
        var second = await api.LookupAsync("qwertyuiop", "en");

        Assert.Equal(OnlineLookupStatus.NotFound, first.Status);
        Assert.Empty(first.Entries);
        Assert.Equal(OnlineLookupStatus.NotFound, second.Status);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task A_found_word_is_cached()
    {
        var calls = 0;
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ =>
        {
            calls++;
            return new HttpResponseMessage { Content = new StringContent(Sample) };
        })));

        await api.LookupAsync("hello", "en");
        var again = await api.LookupAsync("Hello", "en");

        Assert.Equal(OnlineLookupStatus.Found, again.Status);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task No_network_is_unavailable_and_not_cached()
    {
        var calls = 0;
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ =>
        {
            calls++;
            throw new HttpRequestException("no network");
        })));

        var first = await api.LookupAsync("hello", "en");
        var second = await api.LookupAsync("hello", "en");

        Assert.Equal(OnlineLookupStatus.Unavailable, first.Status);
        Assert.Empty(first.Entries);
        Assert.Equal(OnlineLookupStatus.Unavailable, second.Status);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Broken_json_or_a_server_error_is_unavailable()
    {
        var broken = new FreeDictionaryApi(new HttpClient(new Answer(_ => new HttpResponseMessage { Content = new StringContent("{not json") })));
        Assert.Equal(OnlineLookupStatus.Unavailable, (await broken.LookupAsync("hello", "en")).Status);

        var down = new FreeDictionaryApi(new HttpClient(new Answer(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        Assert.Equal(OnlineLookupStatus.Unavailable, (await down.LookupAsync("hello", "en")).Status);
    }

    [Fact]
    public async Task A_timeout_is_unavailable()
    {
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ => throw new TaskCanceledException("timeout"))));

        Assert.Equal(OnlineLookupStatus.Unavailable, (await api.LookupAsync("hello", "en")).Status);
    }

    [Fact]
    public async Task Other_languages_are_not_supported_without_asking()
    {
        var calls = 0;
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ => { calls++; return new HttpResponseMessage { Content = new StringContent(Sample) }; })));

        var lookup = await api.LookupAsync("hola", "es");

        Assert.Equal(OnlineLookupStatus.NotSupported, lookup.Status);
        Assert.Empty(lookup.Entries);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Empty_or_too_long_words_are_not_found_without_asking(string word)
    {
        var calls = 0;
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ => { calls++; return new HttpResponseMessage { Content = new StringContent(Sample) }; })));

        var lookup = await api.LookupAsync(word, "en");

        Assert.Equal(OnlineLookupStatus.NotFound, lookup.Status);
        Assert.Empty(lookup.Entries);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task The_callers_cancellation_is_not_swallowed()
    {
        using var cts = new CancellationTokenSource();
        var api = new FreeDictionaryApi(new HttpClient(new Answer(_ =>
        {
            cts.Cancel();
            throw new TaskCanceledException("cancelled");
        })));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.LookupAsync("hello", "en", cts.Token));
    }

    private sealed class Answer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
