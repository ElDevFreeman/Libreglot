using Libreglot.Application.Courses;
using Libreglot.Application.Dictation;
using Libreglot.Application.Games;
using Libreglot.Application.Lessons;
using Libreglot.Application.Progress;
using Libreglot.Application.Review;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libreglot.Application;

public static class DependencyInjection
{
    /// <param name="libreTranslate">Optional LibreTranslate instance; the public one needs <paramref name="libreTranslateKey"/>.</param>
    public static IServiceCollection AddApplication(this IServiceCollection services, Uri? libreTranslate = null, string? libreTranslateKey = null)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<Abstractions.IRandomizer, Abstractions.DefaultRandomizer>();
        services.TryAddSingleton<Abstractions.ITranslator>(sp =>
        {
            // Every free translator, in order: when one is down or out of quota the next one answers.
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var translators = new List<Abstractions.ITranslator>
            {
                new Abstractions.MyMemoryTranslator(http, sp.GetRequiredService<TimeProvider>()),
                new Abstractions.GoogleFreeTranslator(http),
                new Abstractions.ApertiumTranslator(http),
            };
            if (libreTranslate is not null) translators.Add(new Abstractions.LibreTranslateTranslator(http, libreTranslate, libreTranslateKey));
            return new Abstractions.TranslatorChain(translators);
        });
        services.TryAddSingleton<Abstractions.IOnlineDictionary>(_ =>
            new Abstractions.FreeDictionaryApi(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }));
        services.AddSingleton<DictationChecker>();
        services.AddScoped<CourseService>();
        services.AddScoped<DictationService>();
        // Every minigame: a "...Game" class in Libreglot.Application.Games.
        foreach (var game in typeof(DependencyInjection).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: "Libreglot.Application.Games" } && t.Name.EndsWith("Game", StringComparison.Ordinal)))
            services.TryAddScoped(game);
        services.AddScoped<LessonService>();
        services.AddScoped<LessonPracticeService>();
        services.AddScoped<ProgressService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<Words.WordPracticeService>();
        services.AddScoped<Words.DictionaryService>();
        services.AddScoped<Songs.SongService>();
        services.AddSingleton<Speaking.SpeakingChecker>();
        services.AddScoped<Speaking.SpeakingService>();
        return services;
    }
}
