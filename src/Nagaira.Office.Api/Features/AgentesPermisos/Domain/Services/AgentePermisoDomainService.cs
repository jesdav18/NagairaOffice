using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Repositories;
using Nagaira.Office.Features.AgentesPermisos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesPermisos.Domain.Services;

public sealed class AgentePermisoDomainService(
    IAgentePermisoRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider,
    IIntegridadRepository integridad)
    : RegistroDomainService<AgentePermiso, AgentePermisoClave, AgentePermisoDatos>(repository, timeProvider), IAgentePermisoDomainService
{
    protected override AgentePermiso CrearEntidad(AgentePermisoDatos datos, DateTimeOffset fecha)
    {
        return AgentePermiso.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(AgentePermiso entidad, CancellationToken cancellationToken)
    {
        var agente = await integridad.ObtenerAsync<Agente>(x => x.Id == entidad.AgenteId, cancellationToken)
            ?? throw new DomainValidationException("Agente no disponible.");
        entidad.AsignarOficina(agente.OficinaId);
        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId, "AgenteId", cancellationToken);
        await referencias.ExigirAsync<Permiso>(registro => registro.Id == entidad.PermisoId, "PermisoId", cancellationToken);
    }
}
