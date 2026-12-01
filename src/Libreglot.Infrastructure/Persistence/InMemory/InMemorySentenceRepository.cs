using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using static Libreglot.Domain.Enums.CefrLevel;

namespace Libreglot.Infrastructure.Persistence.InMemory;

internal sealed class InMemorySentenceRepository : ISentenceRepository
{
    private static readonly IReadOnlyList<SentenceExercise> Sentences =
    [
        new("I am from Mexico.", "Soy de México.", A1),
        new("She doesn't like coffee.", "A ella no le gusta el café.", A1),
        new("Where do you live?", "¿Dónde vives?", A1),
        new("We have two cats at home.", "Tenemos dos gatos en casa.", A1),
        new("They went to the beach yesterday.", "Fueron a la playa ayer.", A2),
        new("Did you see the movie last night?", "¿Viste la película anoche?", A2),
        new("I'm going to visit my grandma tomorrow.", "Voy a visitar a mi abuela mañana.", A2),
        new("He is taller than his brother.", "Él es más alto que su hermano.", A2),
        new("I have never been to London.", "Nunca he estado en Londres.", B1),
        new("If it rains, we will stay at home.", "Si llueve, nos quedaremos en casa.", B1),
        new("She has been working here since 2020.", "Ella ha trabajado aquí desde 2020.", B1),
        new("I wish I had more free time.", "Ojalá tuviera más tiempo libre.", B2),
        new("The book was written by a famous author.", "El libro fue escrito por un autor famoso.", B2),
        new("Had I known, I would have called you.", "De haberlo sabido, te habría llamado.", C1),
    ];

    public Task<IReadOnlyList<SentenceExercise>> GetByLevelAsync(CefrLevel? level, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SentenceExercise>>(
            level is null ? Sentences : Sentences.Where(s => s.Level == level).ToList());
}
