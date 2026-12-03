using Libreglot.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libreglot.Content;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the course repositories. They read from the registered <see cref="IContentSource"/>,
    /// or from the files embedded in this assembly when the host didn't register one.
    /// </summary>
    public static IServiceCollection AddCourseContent(this IServiceCollection services)
    {
        services.TryAddSingleton<IContentSource, EmbeddedContentSource>();
        services.AddSingleton<ContentStore>();
        services.AddSingleton<ICourseCatalog, ContentCourseCatalog>();
        services.AddSingleton<ILessonRepository, ContentLessonRepository>();
        services.AddSingleton<IIrregularVerbRepository, ContentIrregularVerbRepository>();
        services.AddSingleton<IVocabularyRepository, ContentVocabularyRepository>();
        services.AddSingleton<IDictationRepository, ContentDictationRepository>();
        services.AddSingleton<ISentenceRepository, ContentSentenceRepository>();
        return services;
    }
}
