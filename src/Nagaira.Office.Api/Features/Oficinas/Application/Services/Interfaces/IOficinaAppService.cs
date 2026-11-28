using Nagaira.Office.Features.Oficinas.Application.Dtos;

namespace Nagaira.Office.Features.Oficinas.Application.Services.Interfaces;

public interface IOficinaAppService
{
    Task<OficinaDto> CrearAsync(GuardarOficinaDto solicitud, CancellationToken cancellationToken);

    Task<OficinaDto> ObtenerAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<OficinaDto>> ListarAsync(CancellationToken cancellationToken);

    Task<OficinaDto> ActualizarAsync(Guid id, GuardarOficinaDto solicitud, CancellationToken cancellationToken);

    Task DesactivarAsync(Guid id, CancellationToken cancellationToken);
}
