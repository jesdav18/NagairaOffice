using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Capacidades.Domain.Repositories;
using Nagaira.Office.Features.Capacidades.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Capacidades.Domain.Services;

public sealed class CapacidadDomainService(
    ICapacidadRepository repository,
    TimeProvider timeProvider)
    : RegistroDomainService<Capacidad, Guid, CapacidadDatos>(repository, timeProvider), ICapacidadDomainService
{
    protected override Capacidad CrearEntidad(CapacidadDatos datos, DateTimeOffset fecha)
    {
        return Capacidad.Crear(datos, fecha);
    }

    protected override Task ValidarRelacionesAsync(Capacidad entidad, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
