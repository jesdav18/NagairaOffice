using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;
using Nagaira.Office.Features.OficinasApariencias.Domain.Repositories;
using Nagaira.Office.Features.OficinasApariencias.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.OficinasApariencias.Domain.Services;

public sealed class OficinaAparienciaDomainService(
    IOficinaAparienciaRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<OficinaApariencia, Guid, OficinaAparienciaDatos>(repository, timeProvider), IOficinaAparienciaDomainService
{
    protected override OficinaApariencia CrearEntidad(OficinaAparienciaDatos datos, DateTimeOffset fecha)
    {
        return OficinaApariencia.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(OficinaApariencia entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
    }
}
