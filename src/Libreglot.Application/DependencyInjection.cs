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
        services.AddSingleton<DictationChecker>();
        services.AddScoped<CourseService>();
        services.AddScoped<DictationService>();
        services.AddScoped<IrregularVerbGame>();
        services.AddScoped<WordScrambleGame>();
        services.AddScoped<SentenceBuilderGame>();
        services.AddScoped<MemoryMatchGame>();
        services.AddScoped<LessonService>();
        services.AddScoped<ProgressService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<Words.WordPracticeService>();
        services.AddScoped<Songs.SongService>();
        return services;
    }
}
