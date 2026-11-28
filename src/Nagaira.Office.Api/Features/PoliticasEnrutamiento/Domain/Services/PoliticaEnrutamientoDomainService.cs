using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Repositories;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Services;

public sealed class PoliticaEnrutamientoDomainService(
    IPoliticaEnrutamientoRepository repository,
    TimeProvider timeProvider)
    : RegistroDomainService<PoliticaEnrutamiento, Guid, PoliticaEnrutamientoDatos>(repository, timeProvider), IPoliticaEnrutamientoDomainService
{
    protected override PoliticaEnrutamiento CrearEntidad(PoliticaEnrutamientoDatos datos, DateTimeOffset fecha)
    {
        return PoliticaEnrutamiento.Crear(datos, fecha);
    }

    protected override Task ValidarRelacionesAsync(PoliticaEnrutamiento entidad, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
