using System.Globalization;
using System.Text;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Courses;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Games;

public sealed class TimeAttackGame(IVocabularyRepository repository, CourseService courses, IPreferenceStore preferences, IRandomizer randomizer)
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);

    /// <summary>Every matching word once, shuffled: more than anyone can answer in a minute.</summary>
    public async Task<IReadOnlyList<VocabularyWord>> CreateRoundAsync(PracticeFilter filter, CancellationToken ct = default)
    {
        var course = await courses.GetCurrentAsync(ct);
        var words = await repository.GetAllAsync(course.Id, ct);
        return randomizer.Shuffle(words.Where(w => filter.Matches(w.Level, w.Unit)).DistinctBy(w => Normalize(w.Term)));
    }

    /// <summary>Case, accents, punctuation and extra spaces don't matter: "Aujourd'hui" = "aujourd hui" = "aujourdhui".</summary>
    public static bool Check(VocabularyWord word, string? answer) =>
        answer is not null && Normalize(answer).Length > 0 && Normalize(word.Term) == Normalize(answer);

    public async Task<int> GetBestAsync(CancellationToken ct = default)
    {
        var saved = await preferences.GetAsync(await BestKeyAsync(ct), ct);
        return int.TryParse(saved, NumberStyles.None, CultureInfo.InvariantCulture, out var best) ? best : 0;
    }

    /// <summary>Keeps the score if it beats the personal best of the course; returns whether it did.</summary>
    public async Task<bool> SaveScoreAsync(int score, CancellationToken ct = default)
    {
        if (score <= await GetBestAsync(ct)) return false;
        await preferences.SetAsync(await BestKeyAsync(ct), score.ToString(CultureInfo.InvariantCulture), ct);
        return true;
    }

    private async Task<string> BestKeyAsync(CancellationToken ct) => $"time-attack-best:{(await courses.GetCurrentAsync(ct)).Id}";

    internal static string Normalize(string text)
    {
        var decomposed = text.Replace("œ", "oe").Replace("Œ", "OE").Replace("æ", "ae").Replace("Æ", "AE")
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}
