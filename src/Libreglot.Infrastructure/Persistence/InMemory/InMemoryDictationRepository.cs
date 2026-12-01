using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using static Libreglot.Domain.Enums.CefrLevel;

namespace Libreglot.Infrastructure.Persistence.InMemory;

/// <summary>
/// Original, series-style dialogue lines (no copyrighted transcripts).
/// </summary>
internal sealed class InMemoryDictationRepository : IDictationRepository
{
    private static readonly IReadOnlyList<DictationPhrase> Phrases =
    [
        new("Can I get a large coffee, please?", "¿Me da un café grande, por favor?", "Ordering at a coffee shop", A1),
        new("Where have you been all day?", "¿Dónde has estado todo el día?", "A worried roommate", A1),
        new("I'm sorry, I didn't catch your name.", "Perdón, no escuché tu nombre.", "Meeting someone at a party", A1),
        new("We're going to be late again.", "Vamos a llegar tarde otra vez.", "Rushing out of the apartment", A1),
        new("Don't worry, I've got this.", "No te preocupes, yo me encargo.", "A friend offering help", A2),
        new("You should have told me earlier.", "Me lo deberías haber dicho antes.", "An argument between siblings", A2),
        new("I can't believe you did that!", "¡No puedo creer que hayas hecho eso!", "A surprised best friend", A2),
        new("Let's grab something to eat after work.", "Vamos a comer algo después del trabajo.", "Coworkers at the office", A2),
        new("If I were you, I'd take the job.", "Si yo fuera tú, aceptaría el trabajo.", "Giving career advice", B1),
        new("It's not what it looks like, I can explain.", "No es lo que parece, puedo explicarlo.", "A classic sitcom misunderstanding", B1),
        new("We need to talk about what happened last night.", "Tenemos que hablar de lo que pasó anoche.", "A serious conversation", B1),
        new("I've been meaning to call you for weeks.", "He querido llamarte desde hace semanas.", "Catching up with an old friend", B2),
        new("Had I known, I would never have agreed to it.", "De haberlo sabido, nunca habría aceptado.", "A courtroom drama", C1),
    ];

    public Task<IReadOnlyList<DictationPhrase>> GetByLevelAsync(CefrLevel? level, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DictationPhrase>>(
            level is null ? Phrases : Phrases.Where(p => p.Level == level).ToList());
}
