using System.Collections.Immutable;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed record ComandoRecuperableAmbiental(Guid Id, long Orden, string? MotivoRechazo);
public sealed record PlanRecuperacionAmbiental(Guid NuevaGeneracion, bool RevalidarReservas, string? MotivoInvalidacionSesion,
    ImmutableArray<ComandoRecuperableAmbiental> Comandos);

public sealed class PlanificadorRecuperacionAmbiental
{
    public PlanRecuperacionAmbiental Preparar(CheckpointAmbientalDurable checkpoint,
        ContextoRecuperacionAmbiental contexto, IReadOnlyList<ComandoAmbiental> pendientes,
        DateTimeOffset ahora, ConfiguracionRuntimeAmbiental configuracion, int formatoSoportado)
    {
        configuracion.Validar();
        ReglasRegistro.Requerir(checkpoint.Marca.Formato == formatoSoportado, "El formato de checkpoint requiere una conversion antes de recuperar.");
        ReglasRegistro.Requerir(checkpoint.Identidad.OficinaId == contexto.OficinaId
            && checkpoint.Identidad.Id == contexto.SesionId, "El checkpoint no corresponde a la oficina y sesion recuperadas.");
        ReglasRegistro.Requerir(pendientes.All(c => c.Orden > 0)
            && pendientes.Select(c => c.Orden).Distinct().Count() == pendientes.Count,
            "Los comandos pendientes requieren un orden durable unico.");
        var invalidacion = checkpoint.FechaCierre.HasValue || contexto.SesionCerrada
            ? "SESION_CERRADA"
            : checkpoint.Identidad.RevisionId != contexto.RevisionId
                ? "REVISION_CAMBIADA"
                : checkpoint.Marca.VersionConfiguracion != contexto.VersionConfiguracion
                    ? "CONFIGURACION_CAMBIADA"
                    : null;
        var comandos = pendientes.OrderBy(c => c.Orden)
            .Select(c => new ComandoRecuperableAmbiental(c.Id, c.Orden, RecuperacionAmbiental.ValidarPendiente(c, contexto)))
            .ToImmutableArray();
        var revalidar = ahora < checkpoint.Marca.FechaPersistencia
            || ahora - checkpoint.Marca.FechaPersistencia >= TimeSpan.FromMilliseconds(configuracion.MaxAntiguedadCheckpointMilisegundos)
            || checkpoint.Reservas.Any(r => r.VenceEn <= ahora);
        return new(Guid.NewGuid(), revalidar, invalidacion, comandos);
    }
}
