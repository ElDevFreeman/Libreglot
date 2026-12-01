using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using static Libreglot.Domain.Enums.CefrLevel;

namespace Libreglot.Infrastructure.Persistence.InMemory;

internal sealed class InMemoryIrregularVerbRepository : IIrregularVerbRepository
{
    private static readonly IReadOnlyList<IrregularVerb> Verbs =
    [
        new("be", "was/were", "been", "ser / estar", A1),
        new("have", "had", "had", "tener / haber", A1),
        new("do", "did", "done", "hacer", A1),
        new("go", "went", "gone", "ir", A1),
        new("eat", "ate", "eaten", "comer", A1),
        new("drink", "drank", "drunk", "beber", A1),
        new("see", "saw", "seen", "ver", A1),
        new("come", "came", "come", "venir", A1),
        new("make", "made", "made", "hacer / fabricar", A1),
        new("get", "got", "got/gotten", "obtener / conseguir", A1),
        new("give", "gave", "given", "dar", A1),
        new("take", "took", "taken", "tomar / llevar", A1),
        new("write", "wrote", "written", "escribir", A2),
        new("speak", "spoke", "spoken", "hablar", A2),
        new("buy", "bought", "bought", "comprar", A2),
        new("think", "thought", "thought", "pensar", A2),
        new("bring", "brought", "brought", "traer", A2),
        new("teach", "taught", "taught", "enseñar", A2),
        new("catch", "caught", "caught", "atrapar", A2),
        new("swim", "swam", "swum", "nadar", A2),
        new("forget", "forgot", "forgotten", "olvidar", A2),
        new("choose", "chose", "chosen", "elegir", B1),
        new("break", "broke", "broken", "romper", B1),
        new("fly", "flew", "flown", "volar", B1),
        new("forgive", "forgave", "forgiven", "perdonar", B1),
        new("hide", "hid", "hidden", "esconder", B1),
        new("ride", "rode", "ridden", "montar", B1),
        new("shake", "shook", "shaken", "sacudir", B2),
        new("seek", "sought", "sought", "buscar", B2),
        new("tear", "tore", "torn", "rasgar", B2),
        new("weave", "wove", "woven", "tejer", C1),
        new("forsake", "forsook", "forsaken", "abandonar", C1),
    ];

    public Task<IReadOnlyList<IrregularVerb>> GetAllAsync(CancellationToken ct = default) => Task.FromResult(Verbs);
}
