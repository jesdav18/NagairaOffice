using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;

public sealed record ImportarOpenApi(string Documento);

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IntegracionesHerramientasController(DescubrimientoAppService service) : ControllerBase
{
    [HttpPost("{oficina:guid}/{conexion:guid}/descubrir")]
    public Task<IReadOnlyList<OperacionDescubierta>> Descubrir(Guid oficina, Guid conexion, CancellationToken ct)
    {
        return service.DescubrirAsync(oficina, conexion, ct);
    }

    [HttpPost("{oficina:guid}/{conexion:guid}/openapi")]
    public Task<IReadOnlyList<OperacionDescubierta>> Importar(Guid oficina, Guid conexion, ImportarOpenApi datos, CancellationToken ct)
    {
        return service.ImportarAsync(oficina, conexion, datos.Documento, ct);
    }
}
