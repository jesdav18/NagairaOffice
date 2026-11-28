using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Controllers;

[ApiController]
public sealed class RouterController(IRouterAppService service) : ControllerBase
{
    [HttpPost("ejecutar")]
    public Task<ResultadoRouter> EjecutarAsync([FromBody] EjecutarRouterDto solicitud, CancellationToken cancellationToken)
    {
        return service.EjecutarAsync(solicitud, cancellationToken);
    }

    [HttpPost("sincronizar")]
    public Task<int> SincronizarAsync([FromBody] SincronizarModelosDto solicitud, CancellationToken cancellationToken)
    {
        return service.SincronizarAsync(solicitud, cancellationToken);
    }
}
