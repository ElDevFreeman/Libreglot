using Libreglot.Application.Games;
using Libreglot.Content;
using Libreglot.Infrastructure.Content;

namespace Libreglot.Application.Tests.Games;

public class VerbConjugationFilesTests
{
    private static readonly ContentStore Store = new(new EmbeddedContentSource());

    [Theory]
    [InlineData("en-es")]
    [InlineData("fr-es")]
    public async Task Every_verb_has_six_forms_per_tense(string courseId)
    {
        var set = await new ContentVerbConjugationRepository(Store).GetAsync(courseId);

        Assert.Equal(6, set.Persons.Count);
        Assert.NotEmpty(set.Tenses);
        Assert.True(set.Verbs.Count >= 20);
        Assert.Equal(set.Verbs.Count, set.Verbs.Select(v => v.Verb).Distinct().Count());
        Assert.All(set.Verbs, v => Assert.All(set.Tenses, t =>
        {
            Assert.True(v.Forms.TryGetValue(t.Id, out var forms), $"{v.Verb}: {t.Id}");
            Assert.Equal(6, forms!.Count);
            Assert.All(forms, f => Assert.NotEmpty(VerbBattleGame.Accepted(f)));
        }));
    }
}
