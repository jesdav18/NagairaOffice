using System.Collections.Immutable;
using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed record ActualizacionAmbiental(EntornoAmbientalActual Entorno,
    ImmutableArray<ComandoAmbiental> Comandos);

public interface ILectorActualizacionAmbiental
{
    void ConfigurarConcurrencia(int limite);
    Task<ActualizacionAmbiental> LeerAsync(Guid oficina, CancellationToken ct);
}
