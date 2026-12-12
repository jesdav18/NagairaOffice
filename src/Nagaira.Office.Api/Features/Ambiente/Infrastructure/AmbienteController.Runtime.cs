using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed partial class AmbienteController
{
    [HttpGet("protocolo")]
    public object Protocolo()
    {
        return new { version = 2, activo = runtime.Habilitado };
    }

    [HttpGet("{oficina:guid}/contexto-runtime")]
    public Task<ContextoComandoAmbientalDto> ContextoRuntime(Guid oficina, CancellationToken ct)
    {
        return runtime.ContextoAsync(oficina, ct);
    }

    [HttpGet("{oficina:guid}/cuadros")]
    public Task<CuadrosAmbientalesDto> Cuadros(Guid oficina, Guid? generacion, long? secuencia, CancellationToken ct)
    {
        ReglasRegistro.Requerir(generacion.HasValue == secuencia.HasValue && (secuencia is null or >= 0), "El cursor requiere generacion y secuencia validas.");
        return runtime.CuadrosAsync(oficina, generacion.HasValue ? new(generacion.Value, secuencia!.Value) : null, ct);
    }

    [HttpPost("{oficina:guid}/comandos")]
    public async Task<IActionResult> EnviarComando(Guid oficina, EnviarComandoAmbientalDto datos, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuario))
        {
            throw new AccesoDenegadoException("Inicie sesion para enviar comandos ambientales.");
        }
        var comando = await runtime.EnviarAsync(oficina, usuario, datos, ct);
        return comando.Estado == "PENDIENTE" ? Accepted(comando) : Ok(comando);
    }

    [HttpGet("{oficina:guid}/comandos/{clave:guid}")]
    public Task<EstadoComandoAmbientalDto> ConsultarComando(Guid oficina, Guid clave, CancellationToken ct)
    {
        return runtime.ComandoAsync(oficina, clave, ct);
    }
}
