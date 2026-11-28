using Nagaira.Office.Features.Oficinas.Application.Dtos;
using Nagaira.Office.Features.Oficinas.Application.Interfaces;
using Nagaira.Office.Features.Oficinas.Application.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Features.Oficinas.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Oficinas.Application.Services;

public sealed class OficinaAppService(
    IOficinaDomainService domainService,
    IOficinaRepository repository,
    IOficinaMapper mapper) : IOficinaAppService
{
    public async Task<OficinaDto> CrearAsync(GuardarOficinaDto solicitud, CancellationToken cancellationToken)
    {
        var oficina = domainService.Crear(solicitud.Nombre, solicitud.Descripcion);
        await domainService.AsignarReferenciasAsync(oficina, solicitud.PoliticaEnrutamientoId,
            solicitud.AgenteOrquestadorId, cancellationToken);
        await repository.AgregarAsync(oficina, cancellationToken);
        await repository.GuardarCambiosAsync(cancellationToken);
        return mapper.Mapear(oficina);
    }

    public async Task<OficinaDto> ObtenerAsync(Guid id, CancellationToken cancellationToken)
    {
        var oficina = await domainService.ObtenerActivaAsync(id, cancellationToken);
        return mapper.Mapear(oficina);
    }

    public async Task<IReadOnlyList<OficinaDto>> ListarAsync(CancellationToken cancellationToken)
    {
        var oficinas = await repository.ListarActivasAsync(cancellationToken);
        return oficinas.Select(mapper.Mapear).ToArray();
    }

    public async Task<OficinaDto> ActualizarAsync(
        Guid id,
        GuardarOficinaDto solicitud,
        CancellationToken cancellationToken)
    {
        var oficina = await domainService.ObtenerActivaAsync(id, cancellationToken);
        domainService.Actualizar(oficina, solicitud.Nombre, solicitud.Descripcion);
        await domainService.AsignarReferenciasAsync(oficina, solicitud.PoliticaEnrutamientoId,
            solicitud.AgenteOrquestadorId, cancellationToken);
        await repository.GuardarCambiosAsync(cancellationToken);
        return mapper.Mapear(oficina);
    }

    public async Task DesactivarAsync(Guid id, CancellationToken cancellationToken)
    {
        var oficina = await domainService.ObtenerActivaAsync(id, cancellationToken);
        domainService.Desactivar(oficina);
        await repository.GuardarCambiosAsync(cancellationToken);
    }
}
