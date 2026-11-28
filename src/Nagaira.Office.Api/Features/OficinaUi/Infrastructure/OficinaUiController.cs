using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.OficinaUi.Application;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Infrastructure.Configuration;

namespace Nagaira.Office.Features.OficinaUi.Infrastructure;

[ApiController]
public sealed class OficinaUiController(IOficinaUiAppService service) : ControllerBase
{
    [HttpGet("configuracion")]
    public IActionResult Configuracion()
    {
        return Ok(service.ObtenerConfiguracion());
    }

    [HttpPost("proveedores")]
    public Task<ProveedorCredencialDto> RegistrarAsync([FromBody] RegistrarConexionDto solicitud, CancellationToken cancellationToken)
    {
        return service.RegistrarAsync(solicitud, cancellationToken);
    }
}
