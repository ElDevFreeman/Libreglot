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
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<Abstractions.IRandomizer, Abstractions.DefaultRandomizer>();
        services.TryAddSingleton<Abstractions.ITranslator>(_ =>
            new Abstractions.MyMemoryTranslator(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }));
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
