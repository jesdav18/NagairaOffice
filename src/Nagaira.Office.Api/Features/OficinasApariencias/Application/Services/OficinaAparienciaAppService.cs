using Nagaira.Office.Features.OficinasApariencias.Application.Dtos;
using Nagaira.Office.Features.OficinasApariencias.Application.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Application.Services.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;
using Nagaira.Office.Features.OficinasApariencias.Domain.Repositories;
using Nagaira.Office.Features.OficinasApariencias.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.OficinasApariencias.Application.Services;

public sealed class OficinaAparienciaAppService(IOficinaAparienciaDomainService domainService, IOficinaAparienciaRepository repository, IOficinaAparienciaMapper mapper) : IOficinaAparienciaAppService
{
    public Task<OficinaAparienciaDto> CrearAsync(GuardarOficinaAparienciaDto solicitud, CancellationToken ct) => throw SoloLectura();
    public Task<OficinaAparienciaDto> ActualizarAsync(Guid id, GuardarOficinaAparienciaDto solicitud, CancellationToken ct) => throw SoloLectura();
    public Task EliminarAsync(Guid id, CancellationToken ct) => throw SoloLectura();
    public async Task<OficinaAparienciaDto> ObtenerAsync(Guid id, CancellationToken ct) => mapper.MapearRespuesta(await domainService.ObtenerAsync(id, ct));
    public async Task<IReadOnlyList<OficinaAparienciaDto>> ListarAsync(CancellationToken ct) => (await repository.ListarAsync(ct)).Select(mapper.MapearRespuesta).ToArray();
    private static Nagaira.Office.Features.Shared.Domain.DomainConflictException SoloLectura() => new("La configuracion antigua se conserva en lectura. Use Apariencias en la oficina para guardar revisiones validadas.");
}
