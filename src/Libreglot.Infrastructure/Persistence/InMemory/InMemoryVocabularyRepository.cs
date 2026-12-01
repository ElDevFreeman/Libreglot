using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using static Libreglot.Domain.Enums.CefrLevel;

namespace Libreglot.Infrastructure.Persistence.InMemory;

internal sealed class InMemoryVocabularyRepository : IVocabularyRepository
{
    private static readonly IReadOnlyList<VocabularyWord> Words =
    [
        new("apple", "manzana", "Food", A1),
        new("bread", "pan", "Food", A1),
        new("water", "agua", "Food", A1),
        new("kitchen", "cocina", "House", A1),
        new("window", "ventana", "House", A1),
        new("friend", "amigo", "People", A1),
        new("teacher", "maestro", "People", A1),
        new("airport", "aeropuerto", "Travel", A2),
        new("ticket", "boleto", "Travel", A2),
        new("luggage", "equipaje", "Travel", A2),
        new("weather", "clima", "Nature", A2),
        new("mountain", "montaña", "Nature", A2),
        new("knowledge", "conocimiento", "Abstract", B1),
        new("journey", "viaje / trayecto", "Travel", B1),
        new("challenge", "desafío", "Abstract", B1),
        new("schedule", "horario", "Work", B1),
        new("deadline", "fecha límite", "Work", B2),
        new("thorough", "minucioso", "Adjectives", B2),
    ];

    public Task<IReadOnlyList<VocabularyWord>> GetAllAsync(CancellationToken ct = default) => Task.FromResult(Words);
}
