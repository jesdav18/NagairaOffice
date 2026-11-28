using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Herramientas.Domain.Repositories;
using Nagaira.Office.Features.Herramientas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;

namespace Nagaira.Office.Features.Herramientas.Domain.Services;

public sealed class HerramientaDomainService(
    IHerramientaRepository repository,
    IntegridadReferencias referencias,
    IIntegridadRepository integridad,
    TimeProvider timeProvider)
    : RegistroDomainService<Herramienta, Guid, HerramientaDatos>(repository, timeProvider), IHerramientaDomainService
{
    protected override Herramienta CrearEntidad(HerramientaDatos datos, DateTimeOffset fecha)
    {
        return Herramienta.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Herramienta entidad, CancellationToken cancellationToken)
    {
        if (entidad.OficinaId is not null)
        {
            await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
            var tieneAsignacionesExternas = await integridad.ExisteAsync<AgenteHerramienta>(
                registro => registro.HerramientaId == entidad.Id && registro.OficinaId != entidad.OficinaId,
                cancellationToken, incluirInactivos: true);
            ReglasRegistro.Requerir(!tieneAsignacionesExternas,
                "La herramienta tiene asignaciones en otra oficina y no puede cambiar a ese ámbito.");
        }

    }
}
