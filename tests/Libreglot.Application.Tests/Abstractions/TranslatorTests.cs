using System.Net;
using System.Text;
using Libreglot.Application.Abstractions;

// Not "Tests.Abstractions": that namespace would shadow "Abstractions.X" references in sibling test namespaces.
namespace Libreglot.Application.Tests.Translators;

public class TranslatorTests
{
    private const string MyMemoryOk = """{"responseData":{"translatedText":"noventa","match":1},"quotaFinished":false,"responseStatus":200}""";

    [Fact]
    public async Task MyMemory_stops_at_its_daily_character_limit_and_starts_again_the_next_day()
    {
        var clock = new Clock(new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero));
        var calls = 0;
        var translator = new MyMemoryTranslator(Client(_ => { calls++; return Json(MyMemoryOk); }), clock);
        var word = new string('a', 499);

        for (var i = 0; i < MyMemoryTranslator.DailyCharacters / (word.Length + 1); i++)
            Assert.Equal("noventa", await translator.TranslateAsync(word + i, "en", "es"));
        var callsAtLimit = calls;

        Assert.Null(await translator.TranslateAsync("one more", "en", "es"));
        Assert.Equal(callsAtLimit, calls);

        clock.Now = clock.Now.AddDays(1);
        Assert.Equal("noventa", await translator.TranslateAsync("one more", "en", "es"));
        Assert.Equal(callsAtLimit + 1, calls);
    }

    [Fact]
    public async Task MyMemory_stops_for_the_day_when_the_service_says_the_quota_ran_out()
    {
        var clock = new Clock(new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero));
        var calls = 0;
        var translator = new MyMemoryTranslator(Client(_ =>
        {
            calls++;
            return Json("""{"responseData":{"translatedText":"MYMEMORY WARNING"},"quotaFinished":true}""");
        }), clock);

        Assert.Null(await translator.TranslateAsync("hello", "en", "es"));
        Assert.Null(await translator.TranslateAsync("world", "en", "es"));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task The_chain_falls_back_to_the_next_translator_and_remembers_the_answer()
    {
        var first = new Fixed(null);
        var second = new Fixed("noventa");
        var third = new Fixed("never");
        var chain = new TranslatorChain([first, second, third]);

        Assert.Equal("noventa", await chain.TranslateAsync("Ninety ", "en", "es"));
        Assert.Equal("noventa", await chain.TranslateAsync("ninety", "en", "es"));
        Assert.Equal((1, 1, 0), (first.Calls, second.Calls, third.Calls));
    }

    [Fact]
    public async Task The_chain_answers_null_when_every_translator_fails()
    {
        var chain = new TranslatorChain([new Fixed(null), new Fixed(null)]);
        Assert.Null(await chain.TranslateAsync("ninety", "en", "es"));
        Assert.Null(await chain.TranslateAsync("", "en", "es"));
    }

    [Fact]
    public async Task Google_joins_every_translated_sentence()
    {
        Uri? asked = null;
        var google = new GoogleFreeTranslator(Client(r =>
        {
            asked = r.RequestUri;
            return Json("""[[["No sé. ","I don't know. ",null,null,10],["¿Por qué?","Why?",null,null,10]],null,"en"]""");
        }));

        Assert.Equal("No sé. ¿Por qué?", await google.TranslateAsync("I don't know. Why?", "en", "es"));
        Assert.Contains("sl=en&tl=es", asked!.Query);
        Assert.Null(await new GoogleFreeTranslator(Client(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)))
            .TranslateAsync("hello", "en", "es"));
    }

    [Fact]
    public async Task Apertium_uses_its_language_codes_and_rejects_unknown_words()
    {
        Uri? asked = null;
        var apertium = new ApertiumTranslator(Client(r =>
        {
            asked = r.RequestUri;
            return Json(r.RequestUri!.Query.Contains("nineti")
                ? """{"responseData":{"translatedText":"*nineti"},"responseStatus":200}"""
                : """{"responseData":{"translatedText":"Noventa"},"responseStatus":200}""");
        }));

        Assert.Equal("Noventa", await apertium.TranslateAsync("ninety", "en", "es"));
        Assert.Contains("langpair=eng%7Cspa", asked!.Query);
        Assert.Null(await apertium.TranslateAsync("nineti", "en", "es"));
    }

    [Fact]
    public async Task Apertium_does_not_call_for_a_language_it_does_not_know()
    {
        var calls = 0;
        var apertium = new ApertiumTranslator(Client(_ => { calls++; return Json("{}"); }));
        Assert.Null(await apertium.TranslateAsync("hello", "xx", "es"));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task LibreTranslate_sends_the_key_and_reads_the_translation()
    {
        string? body = null;
        var libre = new LibreTranslateTranslator(Client(r =>
        {
            body = r.Content!.ReadAsStringAsync().Result;
            return Json("""{"translatedText":"noventa"}""");
        }), new Uri("https://libre.example/"), "secret");

        Assert.Equal("noventa", await libre.TranslateAsync("ninety", "en", "es"));
        Assert.Contains("\"api_key\":\"secret\"", body);
        Assert.Contains("\"q\":\"ninety\"", body);
        Assert.Null(await new LibreTranslateTranslator(Client(_ => Json("""{"error":"Visit the portal to get an API key"}""", HttpStatusCode.BadRequest)),
            new Uri("https://libre.example/")).TranslateAsync("ninety", "en", "es"));
    }

    private static HttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> answer) => new(new Answer(answer));

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class Fixed(string? answer) : ITranslator
    {
        public int Calls { get; private set; }

        public Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(answer);
        }
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Answer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
