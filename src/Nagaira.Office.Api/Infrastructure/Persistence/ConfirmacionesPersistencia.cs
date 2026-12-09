using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Infrastructure.Persistence;

public sealed record ConfirmacionHerramienta(Guid OficinaId, Guid Token, ResultadoHerramienta? Resultado, string? Error)
{
    public DateTimeOffset Fecha { get; init; } = DateTimeOffset.UtcNow;
}
public sealed record ConfirmacionModelo(string Estado, string? Error, ConsumoRouter Consumo)
{
    public DateTimeOffset Fecha { get; init; } = DateTimeOffset.UtcNow;
}
