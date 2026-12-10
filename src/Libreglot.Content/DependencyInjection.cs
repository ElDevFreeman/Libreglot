using Libreglot.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Libreglot.Content;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the course repositories. They read from the <see cref="IContentSource"/> the host registers (the files
    /// embedded in the apps, or downloaded by the web).
    /// </summary>
    public static IServiceCollection AddCourseContent(this IServiceCollection services)
    {
        services.AddSingleton<ContentStore>();
        services.AddSingleton<ICourseCatalog, ContentCourseCatalog>();
        services.AddSingleton<ICourseCastRepository, ContentCourseCastRepository>();
        services.AddSingleton<ILessonRepository, ContentLessonRepository>();
        services.AddSingleton<IIrregularVerbRepository, ContentIrregularVerbRepository>();
        services.AddSingleton<IVocabularyRepository, ContentVocabularyRepository>();
        services.AddSingleton<ILessonPictureRepository, ContentLessonPictureRepository>();
        services.AddSingleton<IDictationRepository, ContentDictationRepository>();
        services.AddSingleton<ISentenceRepository, ContentSentenceRepository>();
        services.AddSingleton<IVerbConjugationRepository, ContentVerbConjugationRepository>();
        services.AddSingleton<IGrammarRepository, Grammar.ContentGrammarRepository>();
        return services;
    }
}
