using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Repositories;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesHerramientas.Domain.Services;

public sealed class AgenteHerramientaDomainService(
    IAgenteHerramientaRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<AgenteHerramienta, AgenteHerramientaClave, AgenteHerramientaDatos>(repository, timeProvider), IAgenteHerramientaDomainService
{
    protected override AgenteHerramienta CrearEntidad(AgenteHerramientaDatos datos, DateTimeOffset fecha)
    {
        return AgenteHerramienta.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(AgenteHerramienta entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId && registro.OficinaId == entidad.OficinaId, "AgenteId", cancellationToken);
        await referencias.ExigirAsync<Herramienta>(registro => registro.Id == entidad.HerramientaId && (registro.OficinaId == null || registro.OficinaId == entidad.OficinaId), "HerramientaId", cancellationToken);
    }
}
